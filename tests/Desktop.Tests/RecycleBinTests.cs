using FluentAssertions;

using TheKrystalShip.Desktop.Screen;

using Xunit;

namespace Desktop.Tests;

/// <summary>Files go to the recycle bin and never past it.</summary>
public sealed class RecycleBinTests
{
    [Theory]
    [InlineData("Shift+Delete")]
    [InlineData("shift + del")]
    [InlineData("Delete+Shift")]
    [InlineData("{Shift}+{Delete}")]
    public async Task ShiftDeleteIsNeverPressed(string keys)
    {
        using var bench = new Bench();
        bench.Desktop.Put("Documents", "explorer");
        var call = await bench.LookedAsync();
        var outcome = await bench.Hands.PressAsync(call, keys, null, default);
        outcome.IsError.Should().BeTrue();
        outcome.Content.Should().Contain("for good").And.Contain("recycle bin");
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task DeleteIsPressed()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Documents", "explorer");
        await bench.Hands.PressAsync(await bench.LookedAsync(), "Delete", null, default);
        bench.Desktop.Log.Should().Equal("delete down", "delete up");
    }

    [Fact]
    public async Task AQuestionToDeleteForGoodIsOnlyLeft()
    {
        using var bench = new Bench();
        var asks = bench.Desktop.Put("Delete File", "explorer");
        bench.Desktop.AskForGood.Add(asks.Id);
        bench.Desktop.Says[asks.Id] = [new ControlInfo("Yes", ControlKind.Button, new Area(110, 110, 50, 20))];
        var call = bench.Ask();
        (await bench.Hands.LookAsync(call, default)).Content.Should().Contain("delete for good").And.Contain("Press Escape");
        bench.Reads();

        (await bench.Hands.ClickAsync(call, "Yes", null, MouseButton.Left, 1, "Clicked.", null, default)).IsError.Should().BeTrue();
        (await bench.Hands.PressAsync(call, "Enter", null, default)).IsError.Should().BeTrue();
        (await bench.Hands.PressAsync(call, "Alt+Y", null, default)).IsError.Should().BeTrue();
        (await bench.Hands.TypeAsync(call, "y", null, null, null, default)).IsError.Should().BeTrue();
        (await bench.Hands.DragAsync(call, 100, 100, 200, 200, default)).IsError.Should().BeTrue();
        bench.Desktop.Log.Should().BeEmpty();

        await bench.Hands.PressAsync(call, "Escape", null, default);
        bench.Desktop.Log.Should().Equal("escape down", "escape up");
    }

    [Fact]
    public async Task WithTheBinSwitchedOffNothingIsDeleted()
    {
        using var bench = new Bench();
        var files = bench.Desktop.Put("Documents", "explorer");
        bench.Desktop.Unasked.UnionWith(["delete", "Delete"]);
        bench.Desktop.Says[files.Id] = [new ControlInfo("Delete", ControlKind.Button, new Area(110, 110, 50, 20)), new ControlInfo("Copy", ControlKind.Button, new Area(180, 110, 50, 20))];
        var call = await bench.LookedAsync();
        (await bench.Hands.PressAsync(call, "Delete", null, default)).Content.Should().Contain("switched off");
        (await bench.Hands.ClickAsync(call, "delete", null, MouseButton.Left, 1, "Clicked.", null, default)).Content.Should().Contain("switched off");
        bench.Desktop.Log.Should().BeEmpty();

        await bench.Hands.ClickAsync(call, "Copy", null, MouseButton.Left, 1, "Clicked.", null, default);
        bench.Desktop.Log.Should().Contain("click Left x1");
    }
}
