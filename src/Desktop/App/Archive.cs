using System.Formats.Tar;
using System.IO.Compression;

namespace TheKrystalShip.Desktop.App;

/// <summary>Unpacks a <c>.zip</c>, a <c>.tgz</c> or a <c>.tar.gz</c>, or the part of it that is wanted.</summary>
public static class Archive
{
    /// <param name="from">The archive.</param>
    /// <param name="file">What is taken of it, and where to.</param>
    /// <exception cref="InvalidDataException">It names a place outside the folder, or has nothing of what is wanted.</exception>
    public static void Unpack(string from, RemoteFile file, string folder)
    {
        Directory.CreateDirectory(folder);
        var any = false;
        if (Path.GetExtension(from) is ".tgz" or ".gz")
        {
            using var tar = new TarReader(new GZipStream(File.OpenRead(from), CompressionMode.Decompress));
            while (tar.GetNextEntry() is { } entry)
            {
                // A library's short name is a link to the file beside it. Any other link is left out.
                var link = entry.EntryType == TarEntryType.SymbolicLink && entry.LinkName is { Length: > 0 } name && Path.GetFileName(name) == name && name != "..";
                if (!link && entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) || Wanted(entry.Name) is not { } to)
                    continue;
                if (link)
                {
                    if (!OperatingSystem.IsWindows())
                        File.CreateSymbolicLink(to, entry.LinkName);
                    continue;
                }

                using var written = File.Create(to);
                entry.DataStream?.CopyTo(written);
                if (!OperatingSystem.IsWindows() && (entry.Mode & UnixFileMode.UserExecute) != 0)
                    File.SetUnixFileMode(written.SafeFileHandle, File.GetUnixFileMode(written.SafeFileHandle) | UnixFileMode.UserExecute);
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
