using System.Formats.Tar;
using System.IO.Compression;

namespace TheKrystalShip.Desktop.App;

/// <summary>Unpacks a <c>.zip</c> or a <c>.tgz</c>, or the part of it that is wanted.</summary>
public static class Archive
{
    /// <param name="from">The archive.</param>
    /// <param name="file">What is taken of it, and where to.</param>
    /// <exception cref="InvalidDataException">It names a place outside the folder, or has nothing of what is wanted.</exception>
    public static void Unpack(string from, RemoteFile file, string folder)
    {
        Directory.CreateDirectory(folder);
        var any = false;
        if (Path.GetExtension(from) == ".tgz")
        {
            using var tar = new TarReader(new GZipStream(File.OpenRead(from), CompressionMode.Decompress));
            while (tar.GetNextEntry() is { } entry)
            {
                if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) || Wanted(entry.Name) is not { } to)
                    continue;
                using var written = File.Create(to);
                entry.DataStream?.CopyTo(written);
            }
        }
        else
        {
            using var zip = ZipFile.OpenRead(from);
            foreach (var entry in zip.Entries)
                if (!entry.FullName.EndsWith('/') && Wanted(entry.FullName) is { } to)
                    entry.ExtractToFile(to);
        }

        if (!any)
            throw new InvalidDataException($"{file.Name} has not what is wanted of it.");

        // Where an entry goes; null for one that is not wanted.
        string? Wanted(string name)
        {
            var rest = file.Take is not { } take ? name : name == take ? "" : name.StartsWith(take + "/", StringComparison.Ordinal) ? name[(take.Length + 1)..] : null;
            if (rest is null)
                return null;
            var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            var to = Path.GetFullPath(Path.Combine(root, file.To ?? "", rest).TrimEnd('/', '\\'));
            if (!to.StartsWith(root, StringComparison.Ordinal))
                throw new InvalidDataException($"{file.Name} names a place outside its folder.");
            any = true;
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            return to;
        }
    }
}
