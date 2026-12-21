using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>A bitmap in memory that Windows draws into and this program reads, four bytes a pixel from the top row down.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class Bitmap : IDisposable
{
    private readonly nint _bitmap;
    private readonly nint _before;
    private readonly byte* _bits;

    public Bitmap(int width, int height)
    {
        (Width, Height) = (width, height);
        Screen = Native.GetDC(0);
        Dc = Native.CreateCompatibleDC(Screen);
        var header = new Native.BitmapHeader { Bytes = (uint)sizeof(Native.BitmapHeader), Width = width, Height = -height, Planes = 1, Bits = 32 };
        _bitmap = Native.CreateDIBSection(Screen, header, 0, out _bits, 0, 0);
        if (_bitmap == 0)
        {
            Native.DeleteDC(Dc);
            Native.ReleaseDC(0, Screen);
            throw new Win32Exception($"Windows made no bitmap of {width}x{height}.");
        }

        _before = Native.SelectObject(Dc, _bitmap);
    }

    public int Width { get; }

    public int Height { get; }

    public nint Dc { get; }

    public nint Screen { get; }

    public Span<byte> Pixels => new(_bits, Width * Height * 4);

    /// <summary>Copies what the screen shows from <paramref name="x"/>, <paramref name="y"/> on.</summary>
    public void TakeScreen(int x, int y)
    {
        const uint sourceCopy = 0x00CC0020;
        if (Native.BitBlt(Dc, 0, 0, Width, Height, Screen, x, y, sourceCopy) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        Native.GdiFlush();
    }

    public void Dispose()
    {
        Native.SelectObject(Dc, _before);
        Native.DeleteObject(_bitmap);
        Native.DeleteDC(Dc);
        Native.ReleaseDC(0, Screen);
    }
}
