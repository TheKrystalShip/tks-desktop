using System.Buffers.Binary;
using System.Text;

namespace TheKrystalShip.Desktop.App;

/// <summary>What a model's own file says of it.</summary>
public static class Gguf
{
    /// <summary>The architecture of a file that reads pictures for a model, and is none itself.</summary>
    public const string Pictures = "clip";

    private const uint Text = 8;

    /// <summary>The architecture a GGUF file names, which is the first thing it says; "" when it says something else first, null when it is no such file.</summary>
    public static string? Architecture(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            Span<byte> head = stackalloc byte[24];
            stream.ReadExactly(head);
            if (!head[..4].SequenceEqual("GGUF"u8))
                return null;
            if (Word(stream) != "general.architecture")
                return "";
            Span<byte> kind = stackalloc byte[4];
            stream.ReadExactly(kind);
            return BinaryPrimitives.ReadUInt32LittleEndian(kind) == Text ? Word(stream) ?? "" : "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? Word(Stream stream)
    {
        const int longest = 256;
        Span<byte> length = stackalloc byte[8];
        stream.ReadExactly(length);
        if (BinaryPrimitives.ReadUInt64LittleEndian(length) is var bytes && bytes > longest)
            return null;
        Span<byte> text = stackalloc byte[(int)bytes];
        stream.ReadExactly(text);
        return Encoding.UTF8.GetString(text);
    }
}
