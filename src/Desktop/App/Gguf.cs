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

    /// <summary>
    /// The width of the vectors an embedding model answers with; 0 for a model that is none, and null when the file does not read. What says it stands
    /// before the words of the model, which are the bulk of what a file says of itself and are not gone through.
    /// </summary>
    public static int? Embeds(string file)
    {
        try
        {
            using var stream = new BufferedStream(File.OpenRead(file));
            Span<byte> head = stackalloc byte[24];
            stream.ReadExactly(head);
            if (!head[..4].SequenceEqual("GGUF"u8))
                return null;
            int width = 0, put = 0;
            var pools = false;
            for (var left = BinaryPrimitives.ReadUInt64LittleEndian(head[16..]); left > 0; left--)
            {
                var name = Word(stream);
                if (name is null || name.StartsWith("tokenizer.", StringComparison.Ordinal))
                    break;
                var value = Value(stream, Number(stream, 4));
                if (name.EndsWith(".embedding_length", StringComparison.Ordinal))
                    width = (int)value;
                else if (name.EndsWith(".embedding_length_out", StringComparison.Ordinal))
                    put = (int)value;
                else if (name.EndsWith(".pooling_type", StringComparison.Ordinal))
                    pools = value > 0;
            }

            return !pools ? 0 : put > 0 ? put : width;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    // A whole number, which is what is asked for here; of anything else it only gets past it.
    private static ulong Value(Stream stream, ulong kind)
    {
        const ulong list = 9;
        switch (kind)
        {
            case 0 or 1 or 7:
                return Number(stream, 1);
            case 2 or 3:
                return Number(stream, 2);
            case 4 or 5 or 6:
                return Number(stream, 4);
            case 10 or 11 or 12:
                return Number(stream, 8);
            case Text:
                for (var left = Number(stream, 8); left > 0; left--)
                    if (stream.ReadByte() < 0)
                        throw new EndOfStreamException();
                return 0;
            case list:
                var of = Number(stream, 4);
                for (var left = Number(stream, 8); left > 0; left--)
                    Value(stream, of);
                return 0;
            default:
                throw new InvalidDataException("A kind of value no GGUF file has");
        }
    }

    private static ulong Number(Stream stream, int bytes)
    {
        Span<byte> number = stackalloc byte[8];
        number.Clear();
        stream.ReadExactly(number[..bytes]);
        return BinaryPrimitives.ReadUInt64LittleEndian(number);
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
