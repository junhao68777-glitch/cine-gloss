using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class GamepadCursorTests : IDisposable
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(16);
    private static readonly WordRef First = new(0, 0);
    private static readonly WordRef Second = new(0, 1);
    private static readonly CursorTarget[] Targets = [new(First, new(100, 400, 140, 420)), new(Second, new(150, 400, 200, 420))];
    private readonly MemorySettings settings = new();
    private readonly PlayerLookup lookup;
    private readonly GamepadCursor cursor;
    private TimeSpan now;

    public GamepadCursorTests()
    {
        lookup = new PlayerLookup(new StoreLexicon(LexiconFixture.Create()), settings, new FakePlaybackEngine(), new ManualTimerFactory());
        lookup.OnLinesChanged([SubtitleLinePresenter.Present(new Cue(0, TimeSpan.Zero, TimeSpan.FromSeconds(1), "word throne", null),
            SubtitleDisplayMode.Original, null, false)]);
        cursor = new GamepadCursor(lookup, settings, () => now);
        cursor.SetArea(800, 600);
        cursor.SetTargets(Targets, new(100, 400, 200, 420));
    }

    [Fact]
    public void Appears_at_primary_line_center_on_first_push()
    {
        cursor.SetTargets([], new(100, 400, 200, 420));
        cursor.Update(.5, 0, Frame);
        Assert.True(cursor.IsVisible);
        Assert.Equal((150.0, 410.0), (cursor.X, cursor.Y));
        Assert.Null(cursor.PointedWord);
    }

    [Fact]
    public void Without_primary_line_appears_at_80_percent_height()
    {
        cursor.SetTargets([], null);
        cursor.Update(.5, 0, Frame);
        Assert.Equal((400.0, 480.0), (cursor.X, cursor.Y));
    }

    [Fact]
    public void Remembers_position_after_hide()
    {
        cursor.SetTargets([], null);
        cursor.Update(.5, 0, Frame);
        cursor.Update(1, 0, Frame);
        var position = (cursor.X, cursor.Y);
        cursor.Hide();
        cursor.Update(1, 0, Frame);
        Assert.True(cursor.IsVisible);
        Assert.Equal(position, (cursor.X, cursor.Y));
    }

    [Fact]
    public void Hides_after_3s_without_movement()
    {
        cursor.SetTargets([], null);
        cursor.Update(.5, 0, Frame);
        now = TimeSpan.FromSeconds(2.9);
        cursor.Update(0, 0, Frame);
        Assert.True(cursor.IsVisible);
        now = TimeSpan.FromSeconds(3);
        cursor.Update(0, 0, Frame);
        Assert.False(cursor.IsVisible);
        Assert.Null(cursor.PointedWord);
    }

    [Fact]
    public void Does_not_hide_while_card_open()
    {
        cursor.JumpToFirstWord();
        Assert.NotNull(lookup.Card);
        now = TimeSpan.FromSeconds(10);
        cursor.Update(0, 0, Frame);
        Assert.True(cursor.IsVisible);
    }

    [Fact]
    public void Pointing_at_word_opens_card_immediately()
    {
        cursor.Update(.5, 0, Frame);
        Assert.Equal((150.0, 410.0), (cursor.X, cursor.Y));
        Assert.Equal(Second, cursor.PointedWord);
        Assert.True(lookup.IsCardFor(Second));
    }

    [Fact]
    public void Moving_to_another_word_switches_card_and_leaving_closes_it()
    {
        cursor.JumpToFirstWord();
        Assert.True(lookup.IsCardFor(First));
        cursor.Update(1, 0, TimeSpan.FromMilliseconds(40));
        Assert.Equal(Second, cursor.PointedWord);
        Assert.True(lookup.IsCardFor(Second));
        cursor.Update(1, 0, TimeSpan.FromMilliseconds(50));
        cursor.Update(1, 0, TimeSpan.FromMilliseconds(50));
        Assert.Null(cursor.PointedWord);
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void Closing_card_keeps_it_closed_until_another_word()
    {
        cursor.JumpToFirstWord();
        Assert.True(lookup.CloseCard());
        cursor.Update(.5, 0, Frame);
        Assert.Equal(First, cursor.PointedWord);
        Assert.Null(lookup.Card);
        cursor.Update(1, 0, TimeSpan.FromMilliseconds(40));
        Assert.True(lookup.IsCardFor(Second));
    }

    [Fact]
    public void Hiding_closes_owned_card()
    {
        cursor.JumpToFirstWord();
        Assert.NotNull(lookup.Card);
        cursor.Hide();
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void Jump_to_first_word_points_at_first_target()
    {
        cursor.JumpToFirstWord();
        Assert.True(cursor.IsVisible);
        Assert.Equal(First, cursor.PointedWord);
        Assert.Equal((120.0, 410.0), (cursor.X, cursor.Y));
    }

    [Fact]
    public void Targets_update_keeps_pointed_word_when_still_present()
    {
        cursor.JumpToFirstWord();
        cursor.SetTargets([new(First, new(100, 360, 140, 380))], null);
        Assert.Equal(First, cursor.PointedWord);
        Assert.Equal(370, cursor.Y);
        cursor.Update(.5, 0, Frame);
        Assert.Equal(First, cursor.PointedWord);
    }

    [Fact]
    public void Targets_without_pointed_word_clear_it()
    {
        cursor.JumpToFirstWord();
        cursor.SetTargets([Targets[1]], null);
        Assert.Null(cursor.PointedWord);
    }

    [Fact]
    public void Near_but_outside_area_points_at_nothing()
    {
        cursor.SetTargets(Targets, new(100, 430, 140, 430));
        cursor.Update(.5, 0, Frame);
        Assert.Equal((120.0, 430.0), (cursor.X, cursor.Y));
        Assert.Null(cursor.PointedWord);
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void Unavailable_lookup_never_shows_cursor()
    {
        using var unavailable = new PlayerLookup(null, settings, new FakePlaybackEngine(), new ManualTimerFactory());
        var alternative = new GamepadCursor(unavailable, settings, () => now);
        alternative.SetArea(800, 600);
        alternative.SetTargets(Targets, null);
        alternative.JumpToFirstWord();
        alternative.Update(1, 0, Frame);
        Assert.False(alternative.IsVisible);
    }

    [Fact]
    public void Uses_speed_setting()
    {
        settings.Update(s => s with { Gamepad = new() { CursorSpeed = GamepadCursorSpeed.Slow } });
        cursor.SetTargets([], null);
        cursor.Update(1, 0, Frame);
        cursor.Update(1, 0, Frame);
        Assert.Equal(409.6, cursor.X, 6);
    }

    public void Dispose() => lookup.Dispose();
}
