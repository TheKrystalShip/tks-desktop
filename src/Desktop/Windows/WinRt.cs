using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// Calls Windows' own objects as its description of them (<c>.winmd</c>) lays their interfaces out: the first method of each is at place 6.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class WinRt
{
    // What answers is often another program, and one that hangs is left out.
    private static readonly TimeSpan AnswersWithin = TimeSpan.FromMilliseconds(400);

    /// <summary>The static part of a class, by one of its interfaces; 0 where Windows has none.</summary>
    public static nint Factory(string of, Guid face)
    {
        nint name, factory;
        fixed (char* text = of)
            if (WindowsCreateString(text, (uint)of.Length, &name) != 0)
                return 0;
        var made = RoGetActivationFactory(name, &face, &factory);
        WindowsDeleteString(name);
        return made == 0 ? factory : 0;
    }

    /// <summary>What a method answers that gives another object, to be released; 0 for none.</summary>
    public static nint Get(nint it, int place)
    {
        nint other = 0;
        return ((delegate* unmanaged<nint, nint*, int>)Call(it, place))(it, &other) == 0 ? other : 0;
    }

    /// <summary>The same of a method that is given a text.</summary>
    public static nint Get(nint it, int place, string with)
    {
        nint text, other = 0;
        fixed (char* chars = with)
            if (WindowsCreateString(chars, (uint)with.Length, &text) != 0)
                return 0;
        var got = ((delegate* unmanaged<nint, nint, nint*, int>)Call(it, place))(it, text, &other);
        WindowsDeleteString(text);
        return got == 0 ? other : 0;
    }

    /// <summary>Goes through a list that is only read, and releases each thing of it after.</summary>
    public static void Through(nint list, Action<nint> with)
    {
        uint count = 0;
        ((delegate* unmanaged<nint, uint*, int>)Call(list, 7))(list, &count); // get_Size
        for (var i = 0u; i < count; i++)
        {
            nint one;
            if (((delegate* unmanaged<nint, uint, nint*, int>)Call(list, 6))(list, i, &one) != 0 || one == 0) // GetAt
                continue;
            try
            {
                with(one);
            }
            finally
            {
                Release(one);
            }
        }
    }

    /// <summary>Calls what answers later, and waits for it. What answers yes or no gives 1 or 0, and everything else a thing to be released.</summary>
    /// <param name="with">The number it is called with, where it takes one.</param>
    public static nint Answer(nint it, int place, bool yesOrNo = false, int? with = null)
    {
        const int started = 0, completed = 1;
        var asked = new Guid("00000036-0000-0000-c000-000000000046"); // IAsyncInfo
        nint operation, info, answer = 0;
        var asks = with is { } argument
            ? ((delegate* unmanaged<nint, int, nint*, int>)Call(it, place))(it, argument, &operation)
            : ((delegate* unmanaged<nint, nint*, int>)Call(it, place))(it, &operation);
        if (asks != 0 || operation == 0)
            return 0;
        if (((delegate* unmanaged<nint, Guid*, nint*, int>)Call(operation, 0))(operation, &asked, &info) == 0)
        {
            var state = started;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (((delegate* unmanaged<nint, int*, int>)Call(info, 7))(info, &state) == 0 && state == started && watch.Elapsed < AnswersWithin) // get_Status
                Thread.Sleep(1);
            if (state == completed)
            {
                if (yesOrNo)
                {
                    byte yes = 0;
                    answer = ((delegate* unmanaged<nint, byte*, int>)Call(operation, 8))(operation, &yes) == 0 && yes != 0 ? 1 : 0; // GetResults
                }
                else if (((delegate* unmanaged<nint, nint*, int>)Call(operation, 8))(operation, &answer) != 0)
                {
                    answer = 0;
                }
            }
            else if (state == started)
            {
                ((delegate* unmanaged<nint, int>)Call(info, 9))(info); // Cancel
            }

            Release(info);
        }

        Release(operation);
        return answer;
    }

    /// <summary>The method at a place of the table of an object.</summary>
    public static nint Call(nint it, int place) => (*(nint**)it)[place];

    /// <summary>What a method answers that gives a text.</summary>
    public static string Text(nint it, int place)
    {
        nint text = 0;
        if (((delegate* unmanaged<nint, nint*, int>)Call(it, place))(it, &text) != 0 || text == 0)
            return "";
        uint length;
        var read = new string(WindowsGetStringRawBuffer(text, &length), 0, (int)length);
        WindowsDeleteString(text);
        return read;
    }

    public static void Release(nint it)
    {
        if (it != 0)
            ((delegate* unmanaged<nint, uint>)Call(it, 2))(it);
    }

    [LibraryImport("ole32")] public static partial int CoIncrementMTAUsage(out nint cookie);
    [LibraryImport("combase")] private static partial int RoGetActivationFactory(nint name, Guid* face, nint* it);
    [LibraryImport("combase")] private static partial int WindowsCreateString(char* text, uint length, nint* made);
    [LibraryImport("combase")] private static partial int WindowsDeleteString(nint text);
    [LibraryImport("combase")] private static partial char* WindowsGetStringRawBuffer(nint text, uint* length);
}
