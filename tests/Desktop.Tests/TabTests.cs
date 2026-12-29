using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Tests;

/// <summary>That an address which is open in a tab is shown there, and that nothing is lost where it is not.</summary>
public class TabTests
{
    private const string Song = "open.spotify.com/collection/tracks";

    /// <summary>A browser that finds its tabs by address, as Firefox and Edge do, and shows the one that is chosen.</summary>
    private sealed class Browser
    {
        private readonly Bench _bench;
        private readonly WindowInfo _window;
        private readonly string[] _tabs;
        private readonly bool _edge;
        private string _typed = "", _shown;
        private bool _bar, _searched;

        public Browser(Bench bench, string program, params string[] tabs)
        {
            (_bench, _tabs, _shown, _edge) = (bench, tabs, tabs[0], program == "msedge");
            _window = bench.Desktop.Put("Some page", program);
            Say();
            bench.Desktop.OnInput = Hears;
        }

        public string Shown => _shown;

        /// <summary>Whether a tab that was left from its address bar has the keyboard there again.</summary>
        public bool KeepsKeyboard { get; init; }

        private string Asked => _typed.Replace("% ", "").Replace("@tabs", "");

        private void Hears(string what)
        {
            if (_bench.Desktop.Focused()?.Id != _window.Id) return;
            if (what == "l down") (_bar, _typed) = (true, "");
            else if (what.StartsWith("type ", StringComparison.Ordinal)) _typed += what[5..];
            else if (what == "escape down") (_bar, _typed) = (false, "");
            else if (what == "enter down")
            {
                if (_tabs.FirstOrDefault(t => t.Contains(Asked, StringComparison.Ordinal)) is { } tab) (_shown, _bench.Desktop.Shade) = (tab, 200);
                (_bar, _searched) = (false, true);
            }

            Say();
        }

        private void Say()
        {
            var found = !_bar || Asked.Length == 0 ? [] : _tabs.Where(t => t.Contains(Asked, StringComparison.Ordinal)).Select(t => _edge ? t : "A song - Switch to Tab").ToList();
            if (_edge && _bar && found.Count == 0) found = ["No results found"];
            _bench.Desktop.Says[_window.Id] =
            [
                new("Address", _edge ? ControlKind.Field : ControlKind.Choice, new Area(110, 105, 200, 16), Focused: _bar || (KeepsKeyboard && _searched), Value: _bar ? _typed : _shown),
                .. found.Select((name, i) => new ControlInfo(name, ControlKind.Item, new Area(110, 125 + i * 16, 200, 16))),
            ];
        }
    }

    [Theory]
    [InlineData("firefox")]
    [InlineData("msedge")]
    public async Task A_page_that_is_open_is_shown_in_its_tab(string program)
    {
        using var bench = new Bench();
        var browser = new Browser(bench, program, "news.example/today", Song);

        var outcome = await bench.Hands.OpenAddressAsync(await bench.LookedAsync(), "https://" + Song, default);

        browser.Shown.Should().Be(Song);
        outcome.Content.Should().Contain("open in a tab already");
        bench.Desktop.Log.Should().NotContain(l => l.StartsWith("address", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_tab_that_comes_back_with_the_keyboard_in_its_address_bar_is_there_all_the_same()
    {
        using var bench = new Bench();
        _ = new Browser(bench, "firefox", "news.example/today", Song) { KeepsKeyboard = true };

        var outcome = await bench.Hands.OpenAddressAsync(await bench.LookedAsync(), "https://" + Song, default);

        outcome.Content.Should().Contain("open in a tab already");
        bench.Desktop.Log.Should().NotContain(l => l.StartsWith("address", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("firefox")]
    [InlineData("msedge")]
    public async Task One_that_is_not_open_is_opened_and_no_key_goes_to_the_page_there(string program)
    {
        using var bench = new Bench();
        _ = new Browser(bench, program, "news.example/today", "mail.example/inbox");

        await bench.Hands.OpenAddressAsync(await bench.LookedAsync(), "https://" + Song, default);

        bench.Desktop.Log.Should().Contain($"address https://{Song}").And.NotContain("enter down");
    }

    [Fact]
    public async Task The_page_in_front_is_left_as_it_is()
    {
        using var bench = new Bench();
        _ = new Browser(bench, "firefox", Song);

        await bench.Hands.OpenAddressAsync(await bench.LookedAsync(), Song, default);

        bench.Desktop.Log.Should().BeEmpty();
    }

    [Theory]
    [InlineData("https://open.spotify.com/collection/tracks", "https://open.spotify.com/collection/tracks", true)]
    [InlineData("open.spotify.com/album/1", "https://open.spotify.com", true)]
    [InlineData("youtube.com/watch?v=1&t=20", "https://www.youtube.com/watch?v=1", true)]
    [InlineData("open.spotify.com/album/1", "https://open.spotify.com/collection/tracks", false)]
    [InlineData("example.community", "https://example.com", false)]
    [InlineData("youtube.com/watch?v=12", "https://www.youtube.com/watch?v=1", false)]
    [InlineData("", "https://example.com", false)]
    public void An_address_bar_shows_the_page_asked_for_or_another(string bar, string asked, bool same) =>
        TabSearch.Shows(bar, new Uri(asked)).Should().Be(same);
}
