using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>An MP4 written by Windows itself (Media Foundation's sink writer, H.264), on the graphics card where that can.</summary>
/// <remarks>The interfaces are called by their place in the table, as <c>mfobjects.h</c> and <c>mfreadwrite.h</c> lay them out.</remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class VideoFile : IClipWriter
{
    private const uint Version = 0x00020070;

    private static readonly Guid
        MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
        BitRate = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), Interlace = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"),
        FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d"), FrameRate = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"),
        PixelShape = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), Stride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),
        OnTheCard = new("a634a91c-822b-41b9-a494-4de4643612b0"),
        Video = new("73646976-0000-0010-8000-00aa00389b71"), H264 = new("34363248-0000-0010-8000-00aa00389b71"), Colours = new("3231564e-0000-0010-8000-00aa00389b71"), // NV12
        Matrix = new("3e23d450-2c75-4d25-a00e-b91670d12327"), Primaries = new("dbfbe4d7-0740-4ee0-8192-850ab0e21935"),
        Transfer = new("5fb0fce9-be5c-4935-a811-ec838f8eed93"), Range = new("c21b8ee5-b956-4071-8daf-325edf5cab11");

    private readonly int _width, _height;
    private nint _writer;
    private uint _stream;
    // The picture that waits for the next one, which says how long it shows.
    private (nint Sample, long At)? _waiting;

    [LibraryImport("mfplat")] private static partial int MFStartup(uint version, uint flags);
    [LibraryImport("mfplat")] private static partial int MFShutdown();
    [LibraryImport("mfplat")] private static partial int MFCreateMediaType(out nint type);
    [LibraryImport("mfplat")] private static partial int MFCreateAttributes(out nint attributes, uint size);
    [LibraryImport("mfplat")] private static partial int MFCreateMemoryBuffer(uint size, out nint buffer);
    [LibraryImport("mfplat")] private static partial int MFCreateSample(out nint sample);
    [LibraryImport("mfreadwrite", StringMarshalling = StringMarshalling.Utf16)] private static partial int MFCreateSinkWriterFromURL(string path, nint stream, nint attributes, out nint writer);

    public VideoFile(string path, int width, int height, int perSecond)
    {
        (_width, _height) = (width, height);
        try
        {
            Check(MFStartup(Version, 0));
        }
        catch (DllNotFoundException)
        {
            throw new PlatformNotSupportedException("This Windows came without its media parts, which write a video: they are the Media Feature Pack, under Optional features.");
        }

        nint attributes = 0, output = 0, input = 0;
        try
        {
            Check(MFCreateAttributes(out attributes, 1));
            Set(attributes, OnTheCard, 1u);
            Check(MFCreateSinkWriterFromURL(path, 0, attributes, out _writer));
            output = Type(H264, perSecond);
            // A tenth of a bit for each pixel shown: enough for text that moves, and small enough for a chat.
            Set(output, BitRate, (uint)Math.Clamp((long)width * height * perSecond / 10, 1_000_000, 8_000_000));
            uint stream;
            Check(((delegate* unmanaged<nint, nint, uint*, int>)Call(_writer, 3))(_writer, output, &stream)); // AddStream
            _stream = stream;
            input = Type(Colours, perSecond);
            Set(input, Stride, (uint)width);
            Check(((delegate* unmanaged<nint, uint, nint, nint, int>)Call(_writer, 4))(_writer, _stream, input, 0)); // SetInputMediaType
            Check(((delegate* unmanaged<nint, int>)Call(_writer, 5))(_writer)); // BeginWriting
        }
        catch (COMException ex)
        {
            Dispose();
            throw new PlatformNotSupportedException($"Windows did not begin the video ({ex.HResult:x8}).");
        }
        finally
        {
            Release(input);
            Release(output);
            Release(attributes);
        }

        nint Type(Guid subtype, int rate)
        {
            const uint whole = 2;
            Check(MFCreateMediaType(out var type));
            Set(type, MajorType, Video);
            Set(type, Subtype, subtype);
            Set(type, Interlace, whole);
            Set(type, FrameSize, (ulong)width << 32 | (uint)height);
            Set(type, FrameRate, (ulong)rate << 32 | 1);
            Set(type, PixelShape, 1UL << 32 | 1);
            // As Nv12 makes the colours, from 16 to 235.
            Set(type, Matrix, Nv12.High(height) ? 1u : 2u);
            Set(type, Primaries, 2u);
            Set(type, Transfer, 5u);
            Set(type, Range, 2u);
            return type;
        }
    }

    public void Add(Frame frame, TimeSpan at)
    {
        Write(at.Ticks);
        var size = (uint)Nv12.Size(_width, _height);
        Check(MFCreateMemoryBuffer(size, out var buffer));
        nint sample = 0;
        try
        {
            byte* bytes;
            Check(((delegate* unmanaged<nint, byte**, uint*, uint*, int>)Call(buffer, 3))(buffer, &bytes, null, null)); // Lock
            Nv12.Write(frame, bytes);
            ((delegate* unmanaged<nint, int>)Call(buffer, 4))(buffer); // Unlock
            Check(((delegate* unmanaged<nint, uint, int>)Call(buffer, 6))(buffer, size)); // SetCurrentLength
            Check(MFCreateSample(out sample));
            Check(((delegate* unmanaged<nint, nint, int>)Call(sample, 42))(sample, buffer)); // AddBuffer
            Check(((delegate* unmanaged<nint, long, int>)Call(sample, 36))(sample, at.Ticks)); // SetSampleTime
            _waiting = (sample, at.Ticks);
        }
        catch
        {
            Release(sample);
            throw;
        }
        finally
        {
            Release(buffer);
        }
    }

    // Media Foundation counts in the same hundred nanoseconds.
    private void Write(long until)
    {
        if (_waiting is not var (sample, at))
            return;
        _waiting = null;
        try
        {
            Check(((delegate* unmanaged<nint, long, int>)Call(sample, 38))(sample, Math.Max(1, until - at))); // SetSampleDuration
            Check(((delegate* unmanaged<nint, uint, nint, int>)Call(_writer, 6))(_writer, _stream, sample)); // WriteSample
        }
        finally
        {
            Release(sample);
        }
    }

    public void Finish(TimeSpan length)
    {
        Write(length.Ticks);
        Check(((delegate* unmanaged<nint, int>)Call(_writer, 11))(_writer)); // Finalize
        Release(_writer);
        _writer = 0;
    }

    public void Dispose()
    {
        if (_ended)
            return;
        _ended = true;
        if (_waiting is var (sample, _))
            Release(sample);
        Release(_writer);
        MFShutdown();
    }

    private bool _ended;

    private static void Set(nint attributes, in Guid key, uint value)
    {
        fixed (Guid* it = &key)
            Check(((delegate* unmanaged<nint, Guid*, uint, int>)Call(attributes, 21))(attributes, it, value)); // SetUINT32
    }

    private static void Set(nint attributes, in Guid key, ulong value)
    {
        fixed (Guid* it = &key)
            Check(((delegate* unmanaged<nint, Guid*, ulong, int>)Call(attributes, 22))(attributes, it, value)); // SetUINT64
    }

    private static void Set(nint attributes, in Guid key, in Guid value)
    {
        fixed (Guid* it = &key, to = &value)
            Check(((delegate* unmanaged<nint, Guid*, Guid*, int>)Call(attributes, 24))(attributes, it, to)); // SetGUID
    }

    private static nint Call(nint it, int place) => (*(nint**)it)[place];

    private static void Release(nint it)
    {
        if (it != 0)
            Marshal.Release(it);
    }

    private static void Check(int answer) => Marshal.ThrowExceptionForHR(answer, -1);
}
