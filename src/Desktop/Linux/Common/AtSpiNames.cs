using System.Runtime.Versioning;

using Tmds.DBus.Protocol;

using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>
/// What stands in a window, as its program tells those who cannot see it, over AT-SPI. It only reads: nothing is pressed or set through it. A program that
/// does not answer in time is taken to say nothing.
/// </summary>
/// <remarks>A program that was open before this began may stay silent until it is started again: many look once, as they start, whether anybody listens.</remarks>
[SupportedOSPlatform("linux")]
internal sealed class AtSpiNames : INames, IDisposable
{
    private const string Face = "org.a11y.atspi.Accessible", Root = "/org/a11y/atspi/accessible/root", Status = "org.a11y.Status";

    private static readonly TimeSpan AnswersWithin = TimeSpan.FromMilliseconds(1500);

    /// <summary>The most things that are read of one window.</summary>
    private const int Most = 4000;

    private readonly Bus _session;
    private readonly Task<Bus?> _bus;
    private volatile bool _switched;

    /// <summary>One thing by the program it is in and its place there.</summary>
    private readonly record struct Place(string Of, string Path);

    /// <summary>Where the places a program tells of are counted from: the desktop, or its window's own corner.</summary>
    private readonly record struct Counted(uint From, int X, int Y);

    public AtSpiNames(Bus session)
    {
        _session = session;
        _bus = Task.Run(BeginAsync);
    }

    // Has the programs speak, as a screen reader does, and finds the bus they speak on.
    private async Task<Bus?> BeginAsync()
    {
        try
        {
            var was = await _session.PropertyAsync("org.a11y.Bus", "/org/a11y/bus", Status, "IsEnabled").ConfigureAwait(false);
            if (!was.GetBool())
            {
                await SwitchAsync(true).ConfigureAwait(false);
                _switched = true;
            }

            var address = await _session.AskAsync("org.a11y.Bus", "/org/a11y/bus", "org.a11y.Bus", "GetAddress", static (m, _) => m.GetBodyReader().ReadString()).ConfigureAwait(false);
            return new Bus(address);
        }
        catch (Exception ex) when (ex is DBusExceptionBase or InvalidOperationException or IOException)
        {
            await Console.Error.WriteLineAsync($"No program says what stands in its window, so the assistant works from pictures: {ex.Message}").ConfigureAwait(false);
            return null;
        }
    }

    private Task SwitchAsync(bool on) =>
        _session.TellAsync("org.a11y.Bus", "/org/a11y/bus", "org.freedesktop.DBus.Properties", "Set", "ssv", (ref MessageWriter w) =>
        {
            w.WriteString(Status);
            w.WriteString("IsEnabled");
            w.WriteVariantBool(on);
        });

    // ---- the questions -------------------------------------------------------------------------

    public IReadOnlyList<ControlInfo> Controls(WindowInfo window) =>
        Within(async bus =>
        {
            var controls = new List<ControlInfo>();
            foreach (var part in await ReadAsync(bus, window, menus: true, values: true).ConfigureAwait(false))
                controls.AddRange(part.Controls(window.Sort == WindowSort.Folder));
            return (IReadOnlyList<ControlInfo>)controls;
        }, []);

    // Firefox has the words of a page as the text of what they stand in, which has no name.
    public IReadOnlyList<ControlInfo> Written(WindowInfo window) =>
        Within(async bus => (IReadOnlyList<ControlInfo>)[.. (await ReadAsync(bus, window, menus: false, values: false, words: true).ConfigureAwait(false)).SelectMany(p => p.Written())], []);

    public IReadOnlyList<ShapeInfo> Shapes(WindowInfo window) =>
        Within(async bus => (IReadOnlyList<ShapeInfo>)[.. (await ReadAsync(bus, window, menus: false, values: false).ConfigureAwait(false)).SelectMany(p => p.Shapes())], []);

    // AT-SPI knows no parts that scroll: a scroll bar tells of itself in a unit of its program's own. How far a wheel goes is seen in the picture.
    public IReadOnlyList<ScrollPart> Scrolling(WindowInfo window) => [];

    public string? Selected(WindowInfo window) =>
        Within(async bus =>
        {
            if (await FocusedAsync(bus, window).ConfigureAwait(false) is not { } at)
                return null;
            var text = at.Page ? await SelectedOfPageAsync(bus, at.Place).ConfigureAwait(false) : await SelectedInAsync(bus, at.Place).ConfigureAwait(false);
            return text?.Length > ClipboardHistory.MostText ? null : text;
        }, null);

    public bool CursorAtStart(WindowInfo window) =>
        Within(async bus => await FocusedAsync(bus, window).ConfigureAwait(false) is { } at
            && await Number(bus, at.Place, "CharacterCount").ConfigureAwait(false) > 0 && await Number(bus, at.Place, "CaretOffset").ConfigureAwait(false) == 0
            && await SelectedInAsync(bus, at.Place).ConfigureAwait(false) is { Length: 0 }, false);

    private T Within<T>(Func<Bus, Task<T>> ask, T otherwise)
    {
        var asked = Task.Run(async () => await _bus.ConfigureAwait(false) is { } bus ? await Bus.Or(ask(bus), otherwise).ConfigureAwait(false) : otherwise);
        return asked.Wait(AnswersWithin) ? asked.Result : otherwise;
    }

    // ---- finding the window --------------------------------------------------------------------

    private sealed record Found(Place Program, Place Window, IReadOnlyList<Place> Others, Counted Counted);

    // The program is known by its process, and its window by its title, or else by being the one in front.
    private static async Task<Found?> FindAsync(Bus bus, WindowInfo window)
    {
        if (window.Process == 0)
            return null;
        var programs = await ChildrenAsync(bus, new Place("org.a11y.atspi.Registry", Root)).ConfigureAwait(false);
        var processes = await Task.WhenAll(programs.Select(p => Bus.Or(bus.ProcessAsync(p.Of), 0u))).ConfigureAwait(false);
        for (var i = 0; i < programs.Count; i++)
        {
            if (processes[i] != window.Process)
                continue;
            var all = await ChildrenAsync(bus, programs[i]).ConfigureAwait(false);
            var tops = await Task.WhenAll(all.Select(t => OneAsync(bus, t, default))).ConfigureAwait(false);
            var at = Array.FindIndex(tops, t => t is not null && t.Name == window.Title);
            if (at < 0)
                at = Array.FindIndex(tops, t => t?.Is(States.Active) == true);
            if (at < 0 && tops.Count(t => t?.Is(States.Showing) == true) == 1)
                at = Array.FindIndex(tops, t => t?.Is(States.Showing) == true);
            if (at >= 0)
                return new Found(programs[i], all[at], [.. all.Where((_, k) => k != at && tops[k]?.Is(States.Showing) == true)], await CountedAsync(bus, programs[i], all[at], window).ConfigureAwait(false));
        }

        return null;
    }

    // GTK 4 says of everything that it stands in the corner of the desktop, and under Wayland no program knows where its window is.
    private static async Task<Counted> CountedAsync(Bus bus, Place program, Place window, WindowInfo it)
    {
        const uint desktop = 0, ownWindow = 1;
        const int near = 4;
        var version = Bus.Or(bus.PropertyAsync(program.Of, Root, "org.a11y.atspi.Application", "Version"), default);
        var toolkit = await Bus.Or(bus.PropertyAsync(program.Of, Root, "org.a11y.atspi.Application", "ToolkitName"), default).ConfigureAwait(false);
        var area = await AreaAsync(bus, window, new Counted(desktop, 0, 0)).ConfigureAwait(false);
        var fourth = toolkit.Type == VariantValueType.String && toolkit.GetString() == "GTK" && (await version.ConfigureAwait(false)) is { Type: VariantValueType.String } number && number.GetString().StartsWith('4');
        bool At(Area where) => Math.Abs(area.X - where.X) <= near && Math.Abs(area.Y - where.Y) <= near;
        return !fourth && !area.IsEmpty && (At(it.Bounds) || At(it.Inside)) ? new Counted(desktop, 0, 0) : new Counted(ownWindow, it.Inside.X, it.Inside.Y);
    }

    // ---- reading -------------------------------------------------------------------------------

    private static async Task<IReadOnlyList<Accessible>> ReadAsync(Bus bus, WindowInfo window, bool menus, bool values, bool words = false)
    {
        if (await FindAsync(bus, window).ConfigureAwait(false) is not { } found)
            return [];
        // A menu may be a window of its own, whose place its program knows only where it counts from the desktop.
        var from = menus && found.Counted.From == 0 ? [.. found.Others, found.Window] : (Place[])[found.Window];
        var read = await Task.WhenAll(from.Select(p => TreeAsync(bus, p, found.Counted, values, words))).ConfigureAwait(false);
        return [.. read.Where((t, i) => t is not null && (from[i] == found.Window || t.Role is Role.Window or Role.PopupMenu or Role.Menu)).Select(t => t!)];
    }

    // Goes down level by level, and asks all of a level at once. What does not show has nothing in it that does.
    private static async Task<Accessible?> TreeAsync(Bus bus, Place top, Counted counted, bool values, bool words)
    {
        if (await OneAsync(bus, top, counted).ConfigureAwait(false) is not { } root)
            return null;
        var level = new List<(Accessible Thing, Place Place)> { (root, top) };
        var (fields, texts) = (new List<(Accessible Thing, Place Place)>(), new List<(Accessible Thing, Place Place)>());
        for (var count = 1; level.Count > 0 && count < Most;)
        {
            var under = await Task.WhenAll(level.Select(t => ChildrenAsync(bus, t.Place))).ConfigureAwait(false);
            var next = under.SelectMany((places, i) => places.Select(p => (In: level[i].Thing, Place: p))).Take(Most - count).ToList();
            var things = await Task.WhenAll(next.Select(n => OneAsync(bus, n.Place, counted))).ConfigureAwait(false);
            level = [];
            for (var i = 0; i < next.Count; i++)
            {
                if (things[i] is not { } thing)
                    continue;
                next[i].In.Within.Add(thing);
                if (!thing.Is(States.Showing))
                    continue;
                level.Add((thing, next[i].Place));
                if (thing.Role is Role.Entry or Role.Text or Role.ComboBox or Role.SpinButton or Role.Slider or Role.DocumentText or Role.Paragraph or Role.Section && (thing.Role is not (Role.Paragraph or Role.Section) || thing.Is(States.Editable)))
                    fields.Add(level[^1]);
                if (words && thing.MayHoldWords)
                    texts.Add(level[^1]);
            }

            count += next.Count;
        }

        await Task.WhenAll(texts.Select(async t => t.Thing.Words = Plain(await TextAsync(bus, t.Place, 0, -1).ConfigureAwait(false))?.Trim() ?? "")).ConfigureAwait(false);
        if (values)
            await Task.WhenAll(fields.Select(async f =>
            {
                var label = f.Thing.Name.Length > 0 ? null : LabelAsync(bus, f.Place);
                f.Thing.Value = await HeldAsync(bus, f.Place, f.Thing.Role).ConfigureAwait(false);
                if (label is not null)
                    f.Thing.Name = await label.ConfigureAwait(false);
            })).ConfigureAwait(false);
        return root;
    }

    private static async Task<Accessible?> OneAsync(Bus bus, Place at, Counted counted)
    {
        var role = Bus.Or(bus.AskAsync(at.Of, at.Path, Face, "GetRole", static (m, _) => m.GetBodyReader().ReadUInt32()), 0u);
        var states = Bus.Or(bus.AskAsync(at.Of, at.Path, Face, "GetState", static (m, _) => m.GetBodyReader().ReadArrayOfUInt32()), []);
        var name = Bus.Or(bus.PropertyAsync(at.Of, at.Path, Face, "Name"), default);
        var area = AreaAsync(bus, at, counted);
        return await states.ConfigureAwait(false) is [var low, var high, ..]
            ? new Accessible((Role)await role.ConfigureAwait(false), (States)(low | (ulong)high << 32), await name.ConfigureAwait(false) is { Type: VariantValueType.String } said ? said.GetString() : "", await area.ConfigureAwait(false))
            : null;
    }

    private static Task<Area> AreaAsync(Bus bus, Place at, Counted counted) =>
        Bus.Or(bus.AskAsync(at.Of, at.Path, "org.a11y.atspi.Component", "GetExtents", (m, _) =>
        {
            var reader = m.GetBodyReader();
            reader.AlignStruct();
            var (x, y, width, height) = (reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            return width <= 0 || height <= 0 ? default : new Area(x + counted.X, y + counted.Y, width, height);
        }, "u", (ref MessageWriter w) => w.WriteUInt32(counted.From)), default);

    private static Task<List<Place>> ChildrenAsync(Bus bus, Place of) =>
        Bus.Or(bus.AskAsync(of.Of, of.Path, Face, "GetChildren", static (m, _) =>
        {
            var reader = m.GetBodyReader();
            var places = new List<Place>();
            var end = reader.ReadArrayStart(DBusType.Struct);
            while (reader.HasNext(end))
            {
                reader.AlignStruct();
                var place = new Place(reader.ReadString(), reader.ReadObjectPathAsString());
                if (!place.Path.EndsWith("/null", StringComparison.Ordinal))
                    places.Add(place);
            }

            return places;
        }), []);

    // The words of the label that stands for a thing; empty when none does.
    private static async Task<string> LabelAsync(Bus bus, Place at)
    {
        const uint labelledBy = 2;
        var label = await Bus.Or(bus.AskAsync(at.Of, at.Path, Face, "GetRelationSet", static (m, _) =>
        {
            var reader = m.GetBodyReader();
            Place? found = null;
            var end = reader.ReadArrayStart(DBusType.Struct);
            while (reader.HasNext(end))
            {
                reader.AlignStruct();
                var kind = reader.ReadUInt32();
                var targets = reader.ReadArrayStart(DBusType.Struct);
                while (reader.HasNext(targets))
                {
                    reader.AlignStruct();
                    var target = new Place(reader.ReadString(), reader.ReadObjectPathAsString());
                    if (kind == labelledBy)
                        found ??= target;
                }
            }

            return found;
        }), null).ConfigureAwait(false);
        return label is { } it && await Bus.Or(bus.PropertyAsync(it.Of, it.Path, Face, "Name"), default).ConfigureAwait(false) is { Type: VariantValueType.String } said ? said.GetString().TrimEnd(':', ' ') : "";
    }

    private static async Task<int> Number(Bus bus, Place at, string property) =>
        await Bus.Or(bus.PropertyAsync(at.Of, at.Path, "org.a11y.atspi.Text", property), default).ConfigureAwait(false) is { Type: VariantValueType.Int32 } number ? number.GetInt32() : -1;

    private static Task<string?> TextAsync(Bus bus, Place at, int from, int to) =>
        Bus.Or(bus.AskAsync<string?>(at.Of, at.Path, "org.a11y.atspi.Text", "GetText", static (m, _) => m.GetBodyReader().ReadString(), "ii", (ref MessageWriter w) =>
        {
            w.WriteInt32(from);
            w.WriteInt32(to);
        }), null);

    private static async Task<string?> HeldAsync(Bus bus, Place at, Role role)
    {
        if (role is Role.Slider or Role.SpinButton && await Bus.Or(bus.PropertyAsync(at.Of, at.Path, "org.a11y.atspi.Value", "CurrentValue"), default).ConfigureAwait(false) is { Type: VariantValueType.Double } number)
            return number.GetDouble().ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return Plain(await TextAsync(bus, at, 0, -1).ConfigureAwait(false));
    }

    // A picture or a button among the words stands as this mark.
    private static string? Plain(string? text) => text?.Replace("\uFFFC", "", StringComparison.Ordinal);

    private static async Task<string?> SelectedInAsync(Bus bus, Place at)
    {
        var (many, from, to) = await SelectionAsync(bus, at).ConfigureAwait(false);
        return many < 0 ? null : to <= from ? "" : to - from > ClipboardHistory.MostText ? null : Plain(await TextAsync(bus, at, from, to).ConfigureAwait(false));
    }

    // How many parts of a text are selected, -1 for what is no text, and where the first begins and ends.
    private static async Task<(int Many, int From, int To)> SelectionAsync(Bus bus, Place at)
    {
        var many = await Bus.Or(bus.AskAsync(at.Of, at.Path, "org.a11y.atspi.Text", "GetNSelections", static (m, _) => m.GetBodyReader().ReadInt32()), -1).ConfigureAwait(false);
        var (from, to) = many <= 0 ? default : await Bus.Or(bus.AskAsync(at.Of, at.Path, "org.a11y.atspi.Text", "GetSelection", static (m, _) =>
        {
            var reader = m.GetBodyReader();
            return (reader.ReadInt32(), reader.ReadInt32());
        }, "i", (ref MessageWriter w) => w.WriteInt32(0)), (0, 0)).ConfigureAwait(false);
        return (many, from, to);
    }

    // A page holds its text in pieces: where another thing stands among the words of one there is a mark, and the thing has the words of its own. What is
    // marked whole is taken whole, and a thing that is selected in part says which part.
    private static async Task<string?> SelectedOfPageAsync(Bus bus, Place at)
    {
        var (many, from, to) = await SelectionAsync(bus, at).ConfigureAwait(false);
        return many < 0 ? null : to <= from ? "" : (await JoinedAsync(bus, at, from, to).ConfigureAwait(false)).Trim('\n');
    }

    private static async Task<string> JoinedAsync(Bus bus, Place at, int from, int to)
    {
        const char mark = '\uFFFC';
        if (await TextAsync(bus, at, 0, -1).ConfigureAwait(false) is not { Length: > 0 } text)
            return "";
        // Places in a text are counted in whole characters, of which some take two here.
        var runes = text.EnumerateRunes().ToList();
        (from, to) = (Math.Clamp(from, 0, runes.Count), to < 0 ? runes.Count : Math.Clamp(to, 0, runes.Count));
        var within = runes.Exists(r => r.Value == mark) ? await ChildrenAsync(bus, at).ConfigureAwait(false) : [];
        var number = runes.Take(from).Count(r => r.Value == mark);
        var parts = new List<Task<string>>();
        foreach (var rune in runes[from..to])
            parts.Add(rune.Value != mark ? Task.FromResult(rune.ToString()) : number < within.Count ? PartAsync(within[number++]) : Task.FromResult(""));
        return string.Concat(await Task.WhenAll(parts).ConfigureAwait(false));

        async Task<string> PartAsync(Place part)
        {
            var role = (Role)await Bus.Or(bus.AskAsync(part.Of, part.Path, Face, "GetRole", static (m, _) => m.GetBodyReader().ReadUInt32()), 0u).ConfigureAwait(false);
            if (role == Role.Password)
                return "";
            var (many, first, last) = await SelectionAsync(bus, part).ConfigureAwait(false);
            var said = many < 0 ? "" : await JoinedAsync(bus, part, last > first ? first : 0, last > first ? last : -1).ConfigureAwait(false);
            return role is Role.Link or Role.Static or Role.Label or Role.Button or Role.Entry or Role.CheckBox || said.Length == 0 ? said : $"\n{said.Trim('\n')}\n";
        }
    }

    // What has the keyboard: the innermost thing that says so.
    private static async Task<(Place Place, bool Page)?> FocusedAsync(Bus bus, WindowInfo window)
    {
        if (await FindAsync(bus, window).ConfigureAwait(false) is not { } found)
            return null;
        (Place, bool)? at = null;
        var level = new List<Place> { found.Window };
        for (var count = 1; level.Count > 0 && count < Most;)
        {
            var places = (await Task.WhenAll(level.Select(p => ChildrenAsync(bus, p))).ConfigureAwait(false)).SelectMany(p => p).Take(Most - count).ToList();
            var things = await Task.WhenAll(places.Select(p => OneAsync(bus, p, default))).ConfigureAwait(false);
            for (var i = 0; i < places.Count; i++)
            {
                if (things[i]?.Is(States.Focused) != true)
                    continue;
                if (things[i]!.Role == Role.Password)
                    return null;
                at = (places[i], things[i]!.Role is Role.DocumentWeb or Role.DocumentFrame);
            }

            level = [.. places.Where((_, i) => things[i]?.Is(States.Showing) == true)];
            count += places.Count;
        }

        return at;
    }

    public void Dispose()
    {
        // As the person had it.
        if (_switched)
            Bus.Or(SwitchAsync(false).ContinueWith(_ => true, TaskScheduler.Default), false).Wait(TimeSpan.FromMilliseconds(500));
        if (_bus is { IsCompletedSuccessfully: true, Result: { } bus })
            bus.Dispose();
    }
}
