using Xunit;

namespace InkDeep.Core.Tests;

public class TapOrHoldTests
{
    const float Frame = 1f / 60f;

    /// <summary>The button kept down this many frames, then let go: how many taps it gave, and whether it was held.</summary>
    static (int Taps, bool Held) Press(ref TapOrHold button, int frames, bool free = true)
    {
        int taps = 0;
        bool held = false;
        for (int i = 0; i <= frames; i++)
        {
            if (button.Step(i < frames, free, Frame)) taps++;
            held |= button.Held;
        }
        return (taps, held);
    }

    [Fact]
    public void A_short_press_is_one_tap_and_a_long_one_only_a_hold()
    {
        var button = new TapOrHold();
        Assert.Equal((1, false), Press(ref button, 6));
        Assert.Equal((0, true), Press(ref button, 60));
        Assert.False(button.Held);
        Assert.Equal((1, false), Press(ref button, 1));
    }

    [Fact]
    public void A_press_begun_while_the_button_was_not_free_does_nothing()
    {
        var button = new TapOrHold();
        Assert.Equal((0, false), Press(ref button, 6, free: false));
        // Pressed at a spring, still down as she leaves it.
        button.Step(true, false, Frame);
        Assert.Equal((0, false), Press(ref button, 60));
    }

    [Fact]
    public void A_hold_ends_when_the_button_is_taken_away()
    {
        var button = new TapOrHold();
        for (int i = 0; i < 30; i++) button.Step(true, true, Frame);
        Assert.True(button.Held);
        Assert.False(button.Step(true, false, Frame));
        Assert.False(button.Held);
    }
}
