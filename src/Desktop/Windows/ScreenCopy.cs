using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// What a monitor shows, as the graphics card has it (DXGI's desktop duplication): many times faster than copying it off the screen, and it says when nothing
/// has changed. A window that wants to be in no capture is not in it.
/// </summary>
/// <remarks>The interfaces are called by their place in the table, as <c>dxgi.h</c>, <c>dxgi1_2.h</c> and <c>d3d11.h</c> lay them out.</remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class ScreenCopy : IDisposable
{
    private static readonly Guid Factory = new("770aae78-f26f-4dba-a829-253c83d1b387"), Output1 = new("00cddea8-939b-4b83-a340-a685226666cc"),
        Texture = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    [StructLayout(LayoutKind.Sequential)]
    private struct OutputAbout
    {
        public fixed char Name[32];
        public Native.Rect Bounds;
        public int Attached, Rotation;
        public nint Monitor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FrameAbout
    {
        public long Presented, MouseUpdated;
        public uint Accumulated;
        public int Coalesced, Masked;
        public int PointerX, PointerY, PointerVisible;
        public uint Metadata, PointerShape;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TextureAbout
    {
        public uint Width, Height, Levels, Count, Format, Samples, Quality, Usage, Bind, Access, Other;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Mapped
    {
        public byte* Data;
        public uint Row, Depth;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Box
    {
        public uint Left, Top, Front, Right, Bottom, Back;
    }

    [LibraryImport("dxgi")] private static partial int CreateDXGIFactory1(in Guid id, out nint factory);
    [LibraryImport("d3d11")] private static partial int D3D11CreateDevice(nint adapter, int driver, nint software, uint flags, nint levels, uint count, uint version, out nint device, nint level, out nint context);

    private readonly Area _monitor;
    private nint _device, _context, _duplication, _staging;
    private (int Width, int Height) _size;
    private bool _any;

    private ScreenCopy(Area monitor) => _monitor = monitor;

    /// <summary>For the monitor an area stands on; null where Windows has none to give, as for a monitor that is turned or a session seen from elsewhere.</summary>
    public static ScreenCopy? Of(Area area)
    {
        if (CreateDXGIFactory1(Factory, out var factory) < 0)
            return null;
        nint adapter = 0, output = 0;
        try
        {
            for (uint a = 0; ((delegate* unmanaged<nint, uint, nint*, int>)Slot(factory, 12))(factory, a, &adapter) >= 0; a++) // EnumAdapters1
            {
                for (uint o = 0; ((delegate* unmanaged<nint, uint, nint*, int>)Slot(adapter, 7))(adapter, o, &output) >= 0; o++) // EnumOutputs
                {
                    OutputAbout about;
                    var known = ((delegate* unmanaged<nint, OutputAbout*, int>)Slot(output, 7))(output, &about) >= 0; // GetDesc
                    var bounds = new Area(about.Bounds.Left, about.Bounds.Top, about.Bounds.Right - about.Bounds.Left, about.Bounds.Bottom - about.Bounds.Top);
                    const int upright = 1;
                    if (known && about.Attached != 0 && bounds.Contains(area.X + area.Width / 2, area.Y + area.Height / 2))
                    {
                        var copy = new ScreenCopy(bounds);
                        if (about.Rotation <= upright && copy.Begin(adapter, output))
                            return copy;
                        copy.Dispose();
                        return null;
                    }

                    Release(ref output);
                }

                Release(ref adapter);
            }

            return null;
        }
        finally
        {
            Release(ref output);
            Release(ref adapter);
            Release(ref factory);
        }
    }

    private bool Begin(nint adapter, nint output)
    {
        const uint blueFirst = 0x20, version = 7;
        if (D3D11CreateDevice(adapter, 0, 0, blueFirst, 0, 0, version, out _device, 0, out _context) < 0)
            return false;
        nint one, duplication;
        fixed (Guid* id = &Output1)
            if (Marshal.QueryInterface(output, *id, out one) < 0)
                return false;
        var began = ((delegate* unmanaged<nint, nint, nint*, int>)Slot(one, 22))(one, _device, &duplication) >= 0; // DuplicateOutput
        Release(ref one);
        if (began)
            _duplication = duplication;
        return began;
    }

    /// <summary>
    /// Copies what an area of the monitor shows; true when it did, false when nothing changed since the last time, and null when Windows gives no more, as after a
    /// change of the monitor's size.
    /// </summary>
    public bool? Take(Area area, byte[] to)
    {
        const int timedOut = unchecked((int)0x887A0027);
        const uint first = 500;
        FrameAbout about;
        nint resource = 0;
        var came = ((delegate* unmanaged<nint, uint, FrameAbout*, nint*, int>)Slot(_duplication, 8))(_duplication, _any ? 0 : first, &about, &resource); // AcquireNextFrame
        if (came == timedOut && _any)
            return false;
        if (came < 0)
            return null;
        try
        {
            // The pointer alone moved.
            if (_any && about.Presented == 0)
                return false;
            nint texture;
            if (Marshal.QueryInterface(resource, Texture, out texture) < 0)
                return null;
            try
            {
                if (!Read(texture, area, to))
                    return null;
            }
            finally
            {
                Release(ref texture);
            }

            _any = true;
            return true;
        }
        finally
        {
            Release(ref resource);
            ((delegate* unmanaged<nint, int>)Slot(_duplication, 14))(_duplication); // ReleaseFrame
        }
    }

    private bool Read(nint texture, Area area, byte[] to)
    {
        if (_size != (area.Width, area.Height))
        {
            const uint blueGreenRedAlpha = 87, staging = 3, read = 0x20000;
            Release(ref _staging);
            var about = new TextureAbout { Width = (uint)area.Width, Height = (uint)area.Height, Levels = 1, Count = 1, Format = blueGreenRedAlpha, Samples = 1, Usage = staging, Access = read };
            nint made;
            if (((delegate* unmanaged<nint, TextureAbout*, nint, nint*, int>)Slot(_device, 5))(_device, &about, 0, &made) < 0) // CreateTexture2D
                return false;
            (_staging, _size) = (made, (area.Width, area.Height));
        }

        // What stands out over the monitor's edge is not there.
        var seen = area.Within(_monitor);
        if (seen.IsEmpty)
            return true;
        var box = new Box
        {
            Left = (uint)(seen.X - _monitor.X), Top = (uint)(seen.Y - _monitor.Y), Right = (uint)(seen.Right - _monitor.X), Bottom = (uint)(seen.Bottom - _monitor.Y), Back = 1,
        };
        ((delegate* unmanaged<nint, nint, uint, uint, uint, uint, nint, uint, Box*, void>)Slot(_context, 46))( // CopySubresourceRegion
            _context, _staging, 0, (uint)(seen.X - area.X), (uint)(seen.Y - area.Y), 0, texture, 0, &box);
        Mapped mapped;
        const int reads = 1;
        if (((delegate* unmanaged<nint, nint, uint, int, uint, Mapped*, int>)Slot(_context, 14))(_context, _staging, 0, reads, 0, &mapped) < 0) // Map
            return false;
        for (var y = 0; y < area.Height; y++)
            new ReadOnlySpan<byte>(mapped.Data + (long)y * mapped.Row, area.Width * 4).CopyTo(to.AsSpan(y * area.Width * 4));
        ((delegate* unmanaged<nint, nint, uint, void>)Slot(_context, 15))(_context, _staging, 0); // Unmap
        return true;
    }

    private static void* Slot(nint made, int place) => (*(void***)made)[place];

    private static void Release(ref nint it)
    {
        if (it != 0)
            Marshal.Release(it);
        it = 0;
    }

    public void Dispose()
    {
        Release(ref _staging);
        Release(ref _duplication);
        Release(ref _context);
        Release(ref _device);
    }
}
