using Godot;
using InkDeep.Core;
using InkDeep.Game.Controls;

namespace InkDeep.Game.TopDown;

public partial class TopDownMain
{
    /// <summary>How long her active pearl takes to grow into its close look, and back (s).</summary>
    const float PearlLookTime = 0.45f;
    TapOrHold _pearlButton;
    /// <summary>The close look at her active pearl: 0 on the HUD's bar → 1 in full, the sea held still (Paused).</summary>
    float _pearlLook;
    /// <summary>The button was tapped: the pearl is used on the next step.</summary>
    bool _pearlTapped;

    /// <summary>The look, eased at both ends.</summary>
    float PearlLookEased => _pearlLook * _pearlLook * _pearlLook * (_pearlLook * (_pearlLook * 6f - 15f) + 10f);

    /// <summary>The active pearl's button (0.409.0): tapped, it uses the pearl; held, it shows what the pearl does till it
    /// is let go, using nothing. (At a spring the button banks or opens the drawer instead, ReadInput.)</summary>
    void StepPearlLook(float dt)
    {
        bool free = _world.Run.Active is not null && !AtWell && !_world.CanGrow && !_world.Defeated && !_readingChart
            && !_pause.IsOpen && !_growth.IsOpen && !_upgrade.IsOpen && !_debug.Visible && !_seedField.HasFocus() && !_runEndSplash
            && !_diving && !_landing && !_dying && !_riding && !_arriving && _transition == Transition.None;
        if (_pearlButton.Step(Input.IsActionPressed(InputSetup.Active), free, dt)) _pearlTapped = true;
        else if (!free) _pearlTapped = false;
        _pearlLook = Mathf.MoveToward(_pearlLook, _pearlButton.Held ? 1f : 0f, dt / PearlLookTime);
        _hud.PearlLook = PearlLookEased;
    }
}
