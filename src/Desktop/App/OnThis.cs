namespace TheKrystalShip.Desktop.App;

/// <summary>What programs are called on the system this runs on, and where they are looked for.</summary>
internal static class OnThis
{
    public static bool Windows { get; } = OperatingSystem.IsWindows();

    /// <summary>The file of a program.</summary>
    public static string Program(string name) => Windows ? name + ".exe" : name;

    /// <summary>The variable by which the libraries beside a program of another folder are found.</summary>
    public static string Libraries => Windows ? "PATH" : "LD_LIBRARY_PATH";
}
