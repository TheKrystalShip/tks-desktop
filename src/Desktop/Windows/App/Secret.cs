using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>A secret of the person's in a file that Windows itself encrypts for them: another person of this computer, or the file on another one, has nothing of it.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class Secret : ISecrets
{
    private const uint NoWindow = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public uint Bytes; public byte* Data; }

    [LibraryImport("crypt32", SetLastError = true)] private static partial int CryptProtectData(in Blob data, nint name, nint entropy, nint reserved, nint prompt, uint flags, out Blob result);
    [LibraryImport("crypt32", SetLastError = true)] private static partial int CryptUnprotectData(in Blob data, nint name, nint entropy, nint reserved, nint prompt, uint flags, out Blob result);
    [LibraryImport("kernel32")] private static partial nint LocalFree(nint memory);

    public void Write(string file, string secret)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, Turn(Encoding.UTF8.GetBytes(secret), protect: true));
    }

    /// <summary>Null where there is none, or it cannot be read by this person any more.</summary>
    public string? Read(string file)
    {
        try
        {
            return File.Exists(file) ? Encoding.UTF8.GetString(Turn(File.ReadAllBytes(file), protect: false)) : null;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static byte[] Turn(byte[] data, bool protect)
    {
        fixed (byte* bytes = data)
        {
            var given = new Blob { Bytes = (uint)data.Length, Data = bytes };
            Blob turned;
            if ((protect ? CryptProtectData(given, 0, 0, 0, 0, NoWindow, out turned) : CryptUnprotectData(given, 0, 0, 0, 0, NoWindow, out turned)) == 0)
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            var result = new ReadOnlySpan<byte>(turned.Data, (int)turned.Bytes).ToArray();
            LocalFree((nint)turned.Data);
            return result;
        }
    }
}
