using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// What a window's programs say is in it, through Windows' UI Automation, called as <c>UIAutomationClient.h</c> lays its
/// interfaces out. It only reads: nothing is pressed or set through it. The programs answer the question themselves, so it is asked
/// on a thread of its own and one that does not answer in time is taken to say nothing.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class Automation : IDisposable
{
    private static readonly TimeSpan AnswersWithin = TimeSpan.FromMilliseconds(1500);

    private const int Name = 30005, Type = 30003, Bounds = 30001, Focus = 30008, Enabled = 30010, Password = 30019, OffScreen = 30022;
    private const int Value = 30045, ReadOnly = 30046, Focusable = 30009, Selected = 30079, Toggled = 30086, Invokes = 30031, HasValue = 30043, IsDialog = 30174, IsModal = 30077, PageState = 30102, Scrolls = 30058, ScrolledTo = 30055, ScrollShows = 30056, HasText = 30040;

    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _asked = new(0);
    private Question? _question;
    private bool _busy;
    private volatile bool _ended;
    private Thread? _thread;

    // Asks on the automation's own thread. It gives its answer itself, or none when it is not answered in time.
    private sealed record Question(Action<Asked> Ask);

    private readonly record struct Asked(nint Automation, nint Request, nint Condition, nint Dialogs, nint Dialog, nint Scrolling, nint Menus, nint Texts);

    /// <summary>
    /// What stands in the windows, in the order their programs give it; empty when nobody answers in time. The last is the window itself, and
    /// those before it are the menus and lists it has open, which stand where <paramref name="bounds"/> says.
    /// </summary>
    public IReadOnlyList<ControlInfo> Read(nint[] windows, Func<nint, Area> bounds) => Ask<ControlInfo>((with, found) =>
    {
        foreach (var window in windows)
            Read(with, window, window == windows[^1] ? null : bounds(window), found);
    });

    /// <summary>The pictures, tables and groups of a window; empty when nobody answers in time.</summary>
    public IReadOnlyList<ShapeInfo> Shapes(nint window) => Ask<ShapeInfo>((with, found) =>
    {
        nint root;
        if (((delegate* unmanaged<nint, nint, nint*, int>)Call(with.Automation, 6))(with.Automation, window, &root) != 0 || root == 0) // ElementFromHandle
            return;
        foreach (var element in Find(root, with.Condition, with.Request))
        {
            ShapeKind? kind = Number(element, Type) switch
            {
                50006 => ShapeKind.Picture,
                50028 or 50036 => ShapeKind.Table, // of rows that are worked with too
                50025 or 50026 => ShapeKind.Group, // and what has no type of its own
                _ => null,
            };
            if (kind is { } it && AreaOf(element) is { IsEmpty: false } area)
                found.Add(new ShapeInfo(it, area, Text(element, Name) ?? ""));
            Release(element);
        }

        Release(root);
    });

    /// <summary>The text that is selected in a window, empty when none is; null when its program does not say, or nobody answers in time.</summary>
    /// <param name="most">A longer one is not told.</param>
    public string? SelectedText(nint window, int most) => Ask<string>((with, found) =>
    {
        // A page has many parts that hold text. The selection is told by the one around them all, which comes among the first.
        const int looks = 40;
        nint at;
        if (((delegate* unmanaged<nint, nint*, int>)Call(with.Automation, 8))(with.Automation, &at) == 0 && at != 0) // GetFocusedElement
        {
            var there = SelectedIn(at, most);
            Release(at);
            if (there is not null)
                found.Add(there);
            if (there is { Length: > 0 })
                return;
        }

        nint root;
        if (with.Texts == 0 || with.Dialogs == 0 || ((delegate* unmanaged<nint, nint, nint*, int>)Call(with.Automation, 6))(with.Automation, window, &root) != 0 || root == 0) // ElementFromHandle
            return;
        var looked = 0;
        foreach (var element in Find(root, with.Texts, with.Dialogs))
        {
            if (looked++ < looks && found is not [.., { Length: > 0 }] && SelectedIn(element, most) is { } there)
                found.Add(there);
            Release(element);
        }

        Release(root);
    }) is [.., var last] ? last : null;

    /// <summary>Whether the cursor stands before the first word of a text that has words, with nothing selected; false when nobody says.</summary>
    public bool CursorAtStart() => Ask<bool>((with, found) =>
    {
        const int start = 0, end = 1;
        nint at, ranges, range, whole, words;
        if (((delegate* unmanaged<nint, nint*, int>)Call(with.Automation, 8))(with.Automation, &at) != 0 || at == 0) // GetFocusedElement
            return;
        var pattern = TextOf(at);
        Release(at);
        if (pattern == 0)
            return;
        if (((delegate* unmanaged<nint, nint*, int>)Call(pattern, 7))(pattern, &whole) == 0 && whole != 0) // get_DocumentRange
        {
            if (((delegate* unmanaged<nint, int, nint*, int>)Call(whole, 12))(whole, 1, &words) == 0 && words != 0) // GetText
            {
                var some = Marshal.PtrToStringBSTR(words).Length > 0;
                Marshal.FreeBSTR(words);
                if (some && ((delegate* unmanaged<nint, nint*, int>)Call(pattern, 5))(pattern, &ranges) == 0 && ranges != 0) // GetSelection
                {
                    if (((delegate* unmanaged<nint, int, nint*, int>)Call(ranges, 4))(ranges, 0, &range) == 0 && range != 0) // GetElement
                    {
                        int apart;
                        found.Add(((delegate* unmanaged<nint, int, nint, int, int*, int>)Call(range, 5))(range, end, whole, start, &apart) == 0 && apart == 0); // CompareEndpoints
                        Release(range);
                    }

                    Release(ranges);
                }
            }

            Release(whole);
        }

        Release(pattern);
    }) is [true, ..];

    // The text pattern of an element, to be released; none for a password's.
    private static nint TextOf(nint element)
    {
        const int textPattern = 10014;
        var face = new Guid("32eba289-3583-42c9-9c59-3b6d9a1e9b6a"); // IUIAutomationTextPattern
        int secret;
        nint pattern;
        return ((delegate* unmanaged<nint, int*, int>)Call(element, 35))(element, &secret) != 0 || secret != 0 // get_CurrentIsPassword
            || ((delegate* unmanaged<nint, int, Guid*, nint*, int>)Call(element, 14))(element, textPattern, &face, &pattern) != 0 ? 0 : pattern; // GetCurrentPatternAs
    }

    private static string? SelectedIn(nint element, int most)
    {
        nint ranges;
        var pattern = TextOf(element);
        if (pattern == 0)
            return null;
        var said = ((delegate* unmanaged<nint, nint*, int>)Call(pattern, 5))(pattern, &ranges) == 0 && ranges != 0; // GetSelection
        Release(pattern);
        if (!said)
            return null;
        var text = "";
        int count;
        ((delegate* unmanaged<nint, int*, int>)Call(ranges, 3))(ranges, &count); // get_Length
        for (var i = 0; i < count; i++)
        {
            nint range, words;
            if (((delegate* unmanaged<nint, int, nint*, int>)Call(ranges, 4))(ranges, i, &range) != 0 || range == 0) // GetElement
                continue;
            if (((delegate* unmanaged<nint, int, nint*, int>)Call(range, 12))(range, most + 1, &words) == 0 && words != 0) // GetText
            {
                text += Marshal.PtrToStringBSTR(words);
                Marshal.FreeBSTR(words);
            }

            Release(range);
        }

        Release(ranges);
        // A picture or a button among the words stands as this mark.
        return text.Length > most ? null : text.Replace("\uFFFC", "", StringComparison.Ordinal);
    }

    /// <summary>What scrolls up and down in the windows; empty when nobody answers in time.</summary>
    public IReadOnlyList<ScrollPart> Scrolling(nint[] windows) => Ask<ScrollPart>((with, found) =>
    {
        nint root;
        foreach (var window in with.Scrolling == 0 ? [] : windows)
        {
            if (((delegate* unmanaged<nint, nint, nint*, int>)Call(with.Automation, 6))(with.Automation, window, &root) != 0 || root == 0) // ElementFromHandle
                continue;
            foreach (var element in Find(root, with.Scrolling, with.Request))
            {
                if (AreaOf(element) is { IsEmpty: false } area && Percent(element, ScrollShows) is > 0 and <= 100 and var shows && Percent(element, ScrolledTo) is >= 0 and var at)
                    found.Add(new ScrollPart(Text(element, Name) ?? "", area, at, shows));
                Release(element);
            }

            Release(root);
        }
    });

    private IReadOnlyList<T> Ask<T>(Action<Asked, List<T>> read)
    {
        var answer = new TaskCompletionSource<IReadOnlyList<T>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var question = new Question(with =>
        {
            var found = new List<T>();
            if (with.Request != 0 && with.Condition != 0)
                read(with, found);
            lock (_gate)
                _busy = false;
            answer.TrySetResult(found);
        });
        lock (_gate)
        {
            // A program that hangs holds the last question; nothing waits behind it.
            if (_busy || _ended)
                return [];
            (_busy, _question) = (true, question);
            if (_thread is null)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "automation" };
                _thread.Start();
            }
        }

        _asked.Release();
        return answer.Task.Wait(AnswersWithin) ? answer.Task.Result : [];
    }

    private void Run()
    {
        CoInitializeEx(0, 0);
        nint automation = 0, request = 0, condition = 0, dialogs = 0, dialog = 0, scrolling = 0, menus = 0, texts = 0;
        try
        {
            automation = Create();
            if (automation != 0)
            {
                (request, condition) = Prepare(automation);
                (dialogs, dialog) = PrepareDialogs(automation, condition);
                scrolling = PrepareSeen(automation, condition, Scrolls, new Variant { Type = Variant.Bool, Data = 0xFFFF });
                menus = PrepareSeen(automation, condition, Type, new Variant { Type = Variant.Int, Data = MenuType });
                texts = PrepareSeen(automation, condition, HasText, new Variant { Type = Variant.Bool, Data = 0xFFFF });
            }

            while (true)
            {
                _asked.Wait();
                if (_ended)
                    return;
                _question!.Ask(new Asked(automation, request, condition, dialogs, dialog, scrolling, menus, texts));
            }
        }
        finally
        {
            Release(texts);
            Release(menus);
            Release(scrolling);
            Release(dialog);
            Release(dialogs);
            Release(condition);
            Release(request);
            Release(automation);
        }
    }

    // ---- the calls, by their place in each interface -------------------------------------------

    private static nint Call(nint it, int place) => (*(nint**)it)[place];

    private static nint Create()
    {
        var type = new Guid("e22ad333-b25f-460c-83d0-0581107395c9"); // CUIAutomation8
        var second = new Guid("34723aff-0c9d-49d0-9896-7ab52df8cd8a"); // IUIAutomation2
        nint it;
        if (CoCreateInstance(&type, 0, 1, &second, &it) != 0)
            return 0;
        ((delegate* unmanaged<nint, uint, int>)Call(it, 61))(it, 500); // put_ConnectionTimeout
        ((delegate* unmanaged<nint, uint, int>)Call(it, 63))(it, 1200); // put_TransactionTimeout
        return it;
    }

    // What is read of each control in the one question, and which are asked for: those a person sees.
    private static (nint Request, nint Condition) Prepare(nint automation)
    {
        nint request, seen, all, both;
        if (((delegate* unmanaged<nint, nint*, int>)Call(automation, 20))(automation, &request) != 0) // CreateCacheRequest
            return default;
        foreach (var property in (ReadOnlySpan<int>)[Name, Type, Bounds, Focus, Enabled, Password, OffScreen, Value, ReadOnly, Focusable, Selected, Toggled, Invokes, HasValue, IsDialog, IsModal, PageState, Scrolls, ScrolledTo, ScrollShows])
            ((delegate* unmanaged<nint, int, int>)Call(request, 3))(request, property); // AddProperty
        ((delegate* unmanaged<nint, int, int>)Call(request, 11))(request, 0); // put_AutomationElementMode: what was read, and no way back to the program
        var no = new Variant { Type = Variant.Bool };
        if (((delegate* unmanaged<nint, int, Variant, nint*, int>)Call(automation, 23))(automation, OffScreen, no, &seen) != 0 // CreatePropertyCondition
            || ((delegate* unmanaged<nint, nint*, int>)Call(automation, 18))(automation, &all) != 0 // get_ControlViewCondition
            || ((delegate* unmanaged<nint, nint, nint, nint*, int>)Call(automation, 25))(automation, seen, all, &both) != 0) // CreateAndCondition
            return default;
        Release(seen);
        Release(all);
        return (request, both);
    }

    // Asks for the dialogs of a window, with the way back to each: what stands in one is asked of it.
    private static (nint Request, nint Condition) PrepareDialogs(nint automation, nint seen)
    {
        nint request, dialog, modal, either, both;
        if (seen == 0 || ((delegate* unmanaged<nint, nint*, int>)Call(automation, 20))(automation, &request) != 0) // CreateCacheRequest
            return default;
        ((delegate* unmanaged<nint, int, int>)Call(request, 3))(request, Name); // AddProperty
        var yes = new Variant { Type = Variant.Bool, Data = 0xFFFF };
        if (((delegate* unmanaged<nint, int, Variant, nint*, int>)Call(automation, 23))(automation, IsDialog, yes, &dialog) != 0 // CreatePropertyCondition
            || ((delegate* unmanaged<nint, int, Variant, nint*, int>)Call(automation, 23))(automation, IsModal, yes, &modal) != 0
            || ((delegate* unmanaged<nint, nint, nint, nint*, int>)Call(automation, 28))(automation, dialog, modal, &either) != 0 // CreateOrCondition
            || ((delegate* unmanaged<nint, nint, nint, nint*, int>)Call(automation, 25))(automation, either, seen, &both) != 0) // CreateAndCondition
            return default;
        Release(dialog);
        Release(modal);
        Release(either);
        return (request, both);
    }

    // What a person sees that has a property at this value.
    private static nint PrepareSeen(nint automation, nint seen, int property, Variant value)
    {
        nint has, both;
        if (seen == 0 || ((delegate* unmanaged<nint, int, Variant, nint*, int>)Call(automation, 23))(automation, property, value, &has) != 0) // CreatePropertyCondition
            return 0;
        var made = ((delegate* unmanaged<nint, nint, nint, nint*, int>)Call(automation, 25))(automation, has, seen, &both); // CreateAndCondition
        Release(has);
        return made == 0 ? both : 0;
    }

    private const int MenuType = 50009;

    private static void Read(Asked with, nint window, Area? apart, List<ControlInfo> found)
    {
        var (automation, request, condition, dialogs, dialog) = (with.Automation, with.Request, with.Condition, with.Dialogs, with.Dialog);
        nint root;
        if (((delegate* unmanaged<nint, nint, nint*, int>)Call(automation, 6))(automation, window, &root) != 0 || root == 0) // ElementFromHandle
            return;
        var controls = new List<ControlInfo>();
        var asks = false;
        // The window of a menu may be the menu itself.
        int its;
        var menus = apart is not null && ((delegate* unmanaged<nint, int*, int>)Call(root, 21))(root, &its) == 0 && its == MenuType; // get_CurrentControlType
        foreach (var element in Find(root, condition, request))
        {
            menus |= Number(element, Type) == MenuType;
            asks |= Number(element, IsDialog) == 1 || Number(element, IsModal) == 1;
            if (Describe(element) is { } control)
                controls.Add(control);
            Release(element);
        }

        // The list does not say what stands in what. A thing in two dialogs, one around the other, is the outer one's.
        if (asks && dialog != 0)
        {
            var within = new Dictionary<(ControlKind, string, Area), string>();
            foreach (var element in Find(root, dialog, dialogs))
            {
                var name = Text(element, Name) ?? "";
                foreach (var part in Find(element, condition, request))
                {
                    if (Describe(part) is { } control)
                        within.TryAdd((control.Kind, control.Name, control.Area), name);
                    Release(part);
                }

                Release(element);
            }

            for (var i = 0; i < controls.Count; i++)
                if (within.TryGetValue((controls[i].Kind, controls[i].Name, controls[i].Area), out var name))
                    controls[i] = controls[i] with { Dialog = name };
        }

        if (menus && apart is { } whole)
        {
            for (var i = 0; i < controls.Count; i++)
                controls[i] = controls[i] with { Menu = new MenuInfo(whole, Apart: true) };
        }
        else if (menus && with.Menus != 0 && dialogs != 0)
        {
            var within = new Dictionary<(ControlKind, string, Area), MenuInfo>();
            foreach (var element in Find(root, with.Menus, dialogs))
            {
                Native.Rect rect;
                ((delegate* unmanaged<nint, Native.Rect*, int>)Call(element, 43))(element, &rect); // get_CurrentBoundingRectangle
                var menu = new MenuInfo(new Area(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top), Apart: false);
                foreach (var part in Find(element, condition, request))
                {
                    if (Describe(part) is { } control)
                        within.TryAdd((control.Kind, control.Name, control.Area), menu);
                    Release(part);
                }

                Release(element);
            }

            for (var i = 0; i < controls.Count; i++)
                if (within.TryGetValue((controls[i].Kind, controls[i].Name, controls[i].Area), out var menu))
                    controls[i] = controls[i] with { Menu = menu };
        }

        Release(root);
        found.AddRange(controls);
    }

    // What stands under an element, each to be released.
    private static List<nint> Find(nint under, nint condition, nint request)
    {
        const int descendants = 4;
        nint array;
        var found = new List<nint>();
        if (((delegate* unmanaged<nint, int, nint, nint, nint*, int>)Call(under, 8))(under, descendants, condition, request, &array) != 0 || array == 0) // FindAllBuildCache
            return found;
        int count;
        ((delegate* unmanaged<nint, int*, int>)Call(array, 3))(array, &count); // get_Length
        for (var i = 0; i < count; i++)
        {
            nint element;
            if (((delegate* unmanaged<nint, int, nint*, int>)Call(array, 4))(array, i, &element) == 0 && element != 0) // GetElement
                found.Add(element);
        }

        Release(array);
        return found;
    }

    private static ControlInfo? Describe(nint element)
    {
        const int document = 50030;
        var type = Number(element, Type);
        if (KindOf(type) is not { } kind)
            return null;
        // A field nobody can write in is text its program shows, and a document of the kind is a page.
        if (kind == ControlKind.Field && (type == document ? Number(element, ReadOnly) == 1 : Number(element, Focusable) != 1))
            kind = type == document ? ControlKind.Page : ControlKind.Text;
        var area = AreaOf(element);
        if (area.IsEmpty)
            return null;
        var secret = Number(element, Password) != 0;
        return new ControlInfo(
            Text(element, Name) ?? "", kind, area, Number(element, Enabled) != 0, Number(element, Focus) == 1, Number(element, Selected) == 1,
            kind is ControlKind.Check or ControlKind.Button && Number(element, Toggled) is var on and (0 or 1) && (kind == ControlKind.Check || on == 1) ? on == 1 : null,
            // What has no value to give answers with an empty one all the same.
            secret || kind is not (ControlKind.Field or ControlKind.Choice or ControlKind.Slider) || Number(element, HasValue) != 1 ? null : Text(element, Value),
            Number(element, Invokes) == 1,
            Busy: kind == ControlKind.Page && Text(element, PageState)?.Contains("busy=true", StringComparison.Ordinal) == true,
            GoesOn: kind == ControlKind.Page && Number(element, Scrolls) == 1 && Percent(element, ScrolledTo) is >= 0 and < AtTheEnd);
    }

    private static Area AreaOf(nint element)
    {
        Native.Rect rect;
        ((delegate* unmanaged<nint, Native.Rect*, int>)Call(element, 75))(element, &rect); // get_CachedBoundingRectangle
        return new Area(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    // By UI Automation's control types; what only holds others, or decorates, is none.
    private static ControlKind? KindOf(int type) => type switch
    {
        50000 or 50031 => ControlKind.Button, // split buttons too
        50002 => ControlKind.Check,
        50003 or 50016 => ControlKind.Choice, // combo boxes and spinners
        50004 or 50030 => ControlKind.Field, // and documents
        50005 => ControlKind.Link,
        50007 or 50024 or 50029 => ControlKind.Item, // of lists, trees and tables
        50011 => ControlKind.Menu,
        50013 => ControlKind.Radio,
        50015 => ControlKind.Slider,
        50019 => ControlKind.Tab,
        50020 => ControlKind.Text,
        _ => null,
    };

    private static int Number(nint element, int property)
    {
        var value = Get(element, property);
        var number = value.Type switch { Variant.Bool => (short)value.Data != 0 ? 1 : 0, Variant.Int => (int)value.Data, _ => -1 };
        VariantClear(&value);
        return number;
    }

    // A page that is scrolled to its end may stop a hair before it.
    private const double AtTheEnd = 99;

    private static double Percent(nint element, int property)
    {
        var value = Get(element, property);
        var number = value.Type == Variant.Real ? BitConverter.Int64BitsToDouble(value.Data) : -1;
        VariantClear(&value);
        return number;
    }

    private static string? Text(nint element, int property)
    {
        var value = Get(element, property);
        var text = value.Type == Variant.Text && value.Data != 0 ? Marshal.PtrToStringBSTR((nint)value.Data) : null;
        VariantClear(&value);
        return text;
    }

    private static Variant Get(nint element, int property)
    {
        Variant value = default;
        ((delegate* unmanaged<nint, int, Variant*, int>)Call(element, 12))(element, property, &value); // GetCachedPropertyValue
        return value;
    }

    private static void Release(nint it)
    {
        if (it != 0)
            ((delegate* unmanaged<nint, uint>)Call(it, 2))(it);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Variant
    {
        public const ushort Int = 3, Real = 5, Text = 8, Bool = 11;
        public ushort Type, A, B, C;
        public long Data, More;
    }

    [LibraryImport("ole32")] private static partial int CoInitializeEx(nint reserved, uint kind);
    [LibraryImport("ole32")] private static partial int CoCreateInstance(Guid* type, nint outer, uint context, Guid* face, nint* it);
    [LibraryImport("oleaut32")] private static partial int VariantClear(Variant* value);

    public void Dispose()
    {
        _ended = true;
        _asked.Release();
    }
}
