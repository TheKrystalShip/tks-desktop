using TheKrystalShip.Desktop.Screen;

namespace Desktop.Checks;

/// <summary>A test machine: the programs every desktop is tried with, by the names its menu has and the ones its windows go by.</summary>
internal sealed record Machine
{
    public required string Editor { get; init; }

    public required string EditorIs { get; init; }

    public required string Files { get; init; }

    public required string FilesIs { get; init; }

    public required string Terminal { get; init; }

    public required string TerminalIs { get; init; }

    /// <summary>Starts the terminal, which the agent itself does not.</summary>
    public required Func<Task> StartTerminal { get; init; }

    /// <summary>The text on the system's clipboard, told by a program of the system's own.</summary>
    public required Func<Task<string>> Copied { get; init; }

    /// <summary>Ends all these programs, whatever is unsaved in them.</summary>
    public required Func<Task> CloseAll { get; init; }

    /// <summary>What this desktop has beside the others.</summary>
    public required Func<Bench, Task> More { get; init; }
}

/// <summary>What every desktop has to pass, part by part. A new one is done when this list is good on its machine.</summary>
internal static class EveryDesktop
{
    public static async Task RunAsync(Bench b, Machine on)
    {
        // A program that was ended has its window for a moment still, and the next check would find it in front.
        async Task Clear()
        {
            await on.CloseAll();
            for (var i = 0; i < 50 && b.Desktop.Windows.All().Any(w => w.Program == on.EditorIs || w.Program == on.FilesIs || w.Program == on.TerminalIs); i++)
                await Task.Delay(100);
        }

        await Clear();

        await b.Check("the screen", async () =>
        {
            foreach (var m in b.Desktop.Screen.Monitors())
                b.Note($"monitor {m.Number}: {m.Bounds} primary {m.Primary} scale {m.Scale}");
            b.Say(b.Stop.Heard, "the emergency stop is listened for");
            b.Say((await b.See("monitor", b.Hands.LookAtMonitorAsync(b.Ask(), 1, default))).Pictures.Count == 1, "a monitor is shown");
        });

        await b.Check("writing", async () =>
        {
            var call = b.Ask();
            await b.See("open", b.Hands.OpenAsync(call, on.Editor, default));
            b.Say(b.Desktop.Windows.Focused()?.Program == on.EditorIs, $"{on.Editor} is in front (it is {b.Desktop.Windows.Focused()})");
            const string text = "The assistant was here.\nñ, ü, € and 日本 too; 50% {ok} [x] C:\\a+b ~^`'\"";
            b.Say((await b.See("type", b.Hands.TypeAsync(call, text, null, null, null, default))).Pictures.Count == 1, "typing changed the screen");
            await b.See("select", b.Hands.PressAsync(call, "Ctrl+A", null, default));
            if (b.Desktop.Names is { } names)
            {
                var selected = names.Selected(b.Desktop.Windows.Focused()!);
                b.Say(selected?.TrimEnd().ReplaceLineEndings("\n") == text, $"the selected text is told: {selected}");
            }

            await b.See("copy", b.Hands.PressAsync(call, "Ctrl+C", null, default));
            var copied = await on.Copied();
            b.Say(copied.TrimEnd().ReplaceLineEndings("\n") == text, $"the text arrived as it was typed: {copied.Trim()}");
            var nothing = await b.See("nothing", b.Hands.PressAsync(call, "Shift", null, default));
            b.Say(nothing.Pictures.Count == 0 && nothing.Content.Contains("did not change."), "a key without effect says so, past the blinking caret");
            var menu = await b.See("menu", b.Hands.PressAsync(call, "Alt+F", null, default));
            b.Say(menu.Pictures.Count == 1 && b.Desktop.Windows.Popups(b.Desktop.Windows.Focused()!).Count > 0, "an open menu is seen");
            await b.See("escape", b.Hands.PressAsync(call, "Escape", null, default));
            b.Say(!(await b.See("escape-again", b.Hands.PressAsync(call, "Escape", null, default))).Terminate, "the agent's own Escapes do not pull the stop");
        });
        await Clear();

        await b.Check("closing", async () =>
        {
            var call = b.Ask();
            await b.See("closing-files", b.Hands.OpenAsync(call, on.Files, default));
            b.Say(b.Desktop.Windows.Focused()?.Program == on.FilesIs, $"the file manager is in front (it is {b.Desktop.Windows.Focused()})");
            var id = b.Desktop.Windows.Focused()!.Id;
            var chord = await b.See("closing-chord", b.Hands.PressAsync(call, "Alt+F4", null, default));
            b.Say(chord.IsError && chord.Content.Contains("arrange_window") == b.Desktop.Arranger is not null, $"Alt+F4 is not pressed, and arrange_window is told of only where it is ({chord.Content})");
            var closed = await b.See("closing-closed", b.Hands.CloseAsync(call, null, default));
            b.Say(b.Desktop.Windows.All().All(w => w.Id != id), $"a window is closed ({closed.Content.Split('\n')[0]})");
        });

        await b.Check("reading on", async () =>
        {
            var text = Path.Combine(b.Folder, "long.txt");
            File.WriteAllText(text, string.Join(Environment.NewLine, Enumerable.Range(1, 200).Select(i => $"Line {i} {i * 7919 % 1000}")));
            var call = b.Ask();
            await b.See("long-text", b.Hands.OpenPathAsync(call, text, default));
            await b.See("long-text-front", b.Hands.SwitchAsync(call, "long.txt", default));
            var (said, pages) = ("", 0);
            for (; pages < 20 && !Ends(said); pages++)
                said = (await b.See($"text-{pages}", b.Hands.ScrollAsync(call, "down", null, default))).Content;
            b.Say(Ends(said) && pages > 3, $"a text is read to its end in {pages} pages, which is said: {said}");
            await b.See("text-up", b.Hands.ScrollAsync(call, "up", null, default));
        });
        await Clear();

        await b.Check("page", async () =>
        {
            if (b.Desktop.Names is not { } names)
                return;
            var file = Path.Combine(b.Folder, "harbour.html");
            File.WriteAllText(file, Harbour);
            var call = b.Ask();
            await b.See("page", b.Hands.OpenPathAsync(call, file, default));
            IReadOnlyList<ControlInfo> Now() => b.Desktop.Windows.Focused() is { } front ? names.Controls(front) : [];
            for (var i = 0; i < 60 && Now().All(c => c.Name != "Refuse"); i++)
                await Task.Delay(100);
            ControlInfo? Of(string name) => Now().Where(c => c.Name == name).OrderBy(c => c.Kind == ControlKind.Text).FirstOrDefault();
            b.Say(Of("Refuse")?.Dialog is not null, $"a dialog holds what is its own ({Of("Refuse")})");
            await b.See("refuse", b.Hands.ClickAsync(call, "Refuse", null, MouseButton.Left, 1, "Clicked.", null, default));
            b.Say(Of("Refuse") is null, "a click by name hits its button, and it closes");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var told = Now();
            b.Note($"{told.Count} things in {watch.ElapsedMilliseconds} ms: {string.Join("; ", told.Select(c => $"{c.Kind} {c.Name} {c.Area.X},{c.Area.Y} {c.Area.Width}x{c.Area.Height}"))}");
            b.Say(Of("Book a seat") is { Dialog: null }, "what is behind it is told now, and stands in none");
            b.Say(Of("Return") is { Kind: ControlKind.Check, On: true }, "a box is told as ticked");
            b.Say(Of("Name") is { Kind: ControlKind.Field, Value: "Ana" }, $"a field is told with what it holds ({Of("Name")})");
            b.Say(told.Any(c => c is { Kind: ControlKind.Page, GoesOn: true }), "a page that goes on says so");
            await b.See("book", b.Hands.ClickAsync(call, "Book a seat", null, MouseButton.Left, 1, "Clicked.", null, default));
            b.Say(Of("Said")?.Value == "Booked 1", $"a click by name hits a button of the page ({Of("Said")})");
            await b.See("write", b.Hands.TypeAsync(call, "Bo", "Name", null, null, default));
            b.Say(Of("Name")?.Value == "Bo", $"a text goes into the field that is named ({Of("Name")})");
            await b.See("page-blank", b.Hands.ClickAsync(call, "the empty part of the page", [600, 900, 600, 900], MouseButton.Left, 1, "Clicked.", null, default));
            await b.See("page-all", b.Hands.PressAsync(call, "Ctrl+A", null, default));
            var selected = names.Selected(b.Desktop.Windows.Focused()!);
            b.Say(selected?.Contains("The ferry leaves at nine.") == true && selected.Contains("Line 80"), $"the selected text of a page is told, what is out of sight too ({selected?.Length} characters: {selected?[..Math.Min(120, selected.Length)].ReplaceLineEndings(" / ")})");
            await b.See("close-page", b.Hands.CloseAsync(call, null, default));
        });

        await b.Check("music", async () =>
        {
            if (b.Desktop.Media is not { } media || b.Desktop.Names is null)
                return;
            var file = Path.Combine(b.Folder, "songs.html");
            File.WriteAllText(file, Songs);
            var call = b.Ask();
            await b.See("songs", b.Hands.OpenPathAsync(call, file, default));
            await b.See("start", b.Hands.ClickAsync(call, "Start the music", null, MouseButton.Left, 1, "Clicked.", null, default));
            for (var i = 0; i < 40 && media.Now().Count == 0; i++)
                await Task.Delay(100);
            b.Computer("Playing: 'Song 1' by Tester, in ");
            foreach (var (act, said) in ((string, string)[])[("next", "Now playing 'Song 2'"), ("previous", "Now playing 'Song 1'"), ("pause", "Paused 'Song 1'"), ("play", "Now playing 'Song 1'")])
                b.Say((await b.See(act, b.Hands.MediaAsync(call, act, null, default))).Content.Contains(said), $"{act}: {said}");
            await b.See("close-songs", b.Hands.CloseAsync(call, null, default));
            await Task.Delay(500);
            b.Say((await b.See("nothing-plays", b.Hands.MediaAsync(b.Ask(), "pause", null, default))).Content.Contains("Nothing on this computer plays"), "with nothing playing it says so");
        });

        await b.Check("off limits", async () =>
        {
            var call = b.Ask();
            await on.StartTerminal();
            await Task.Delay(2500);
            await b.See("switch-terminal", b.Hands.SwitchAsync(call, on.TerminalIs, default));
            var typed = await b.See("type-terminal", b.Hands.TypeAsync(call, "echo no", null, null, null, default));
            b.Say(typed.Content.Contains("is a terminal"), $"a terminal takes no text (in front: {b.Desktop.Windows.Focused()})");
            b.Say((await b.Hands.OpenAsync(call, on.Terminal, default)).Content.Contains("is a terminal"), "and is not opened");
        });
        await Clear();

        await on.More(b);

        await b.HeldAsync();
        await b.BubbleAsync();
        await b.StopAsync(call => b.See("open-editor", b.Hands.OpenAsync(call, on.Editor, default)));
        await Clear();
    }

    private static bool Ends(string said) => said.Contains("nothing further") || said.Contains("Nothing scrolls");

    // What is told of a page in every browser: a dialog in front, a field, a box, and lines below what shows.
    private static readonly string Harbour = $$"""
        <!doctype html><meta charset=utf-8><title>Harbour</title><style>body{font:18px sans-serif;margin:30px}dialog{position:fixed;top:40%}</style>
        <h1>Harbour office</h1><p>The ferry leaves at nine.</p><button onclick="said.value='Booked '+ ++n">Book a seat</button> <a href="#x">Timetable</a>
        <label>Name <input value="Ana"></label> <label><input type=checkbox checked>Return</label> <input id=said aria-label=Said>
        <dialog id=ask aria-label=Cookies>Do you take cookies? <button onclick="ask.close()">Refuse</button></dialog>
        {{string.Concat(Enumerable.Range(1, 80).Select(i => $"<p>Line {i}</p>"))}}<script>let n=0;ask.showModal()</script>
        """;

    internal const string Songs = """
        <!doctype html><meta charset=utf-8><title>Songs</title><button onclick="a.play()">Start the music</button><audio id=a loop></audio><script>
        const r=8000,n=r*20,b=new DataView(new ArrayBuffer(44+n*2)),w=(o,s)=>[...s].forEach((c,i)=>b.setUint8(o+i,c.charCodeAt()));
        w(0,'RIFF');b.setUint32(4,36+n*2,true);w(8,'WAVEfmt ');b.setUint32(16,16,true);b.setUint16(20,1,true);b.setUint16(22,1,true);b.setUint32(24,r,true);b.setUint32(28,r*2,true);b.setUint16(32,2,true);b.setUint16(34,16,true);w(36,'data');b.setUint32(40,n*2,true);
        for(let i=0;i<n;i++)b.setInt16(44+i*2,8000*Math.sin(i/6),true);
        a.src=URL.createObjectURL(new Blob([b],{type:'audio/wav'}));let t=1;const s=navigator.mediaSession,m=()=>s.metadata=new MediaMetadata({title:'Song '+t,artist:'Tester'});
        s.setActionHandler('play',()=>a.play());s.setActionHandler('pause',()=>a.pause());s.setActionHandler('nexttrack',()=>{t++;m()});s.setActionHandler('previoustrack',()=>{t--;m()});m()</script>
        """;
}
