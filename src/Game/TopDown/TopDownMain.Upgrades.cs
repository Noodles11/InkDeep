using System;
using System.Collections.Generic;
using Godot;
using InkDeep.Core.Plane;
using InkDeep.Core.Saves;
using InkDeep.Game.Settings;

namespace InkDeep.Game.TopDown;

/// <summary>Her upgrades at the springs (0.282.0, docs/GAME.md §8 "The lumen bank"): each time the lumens she has banked
/// reach the next threshold while she banks, the upgrade popup offers three stats; the one she picks is raised at once,
/// for good on her jelly and on the run under way, and the threshold's lumens are spent.</summary>
public partial class TopDownMain
{
    /// <summary>Lumens spent on upgrades on a run without a jelly (a jelly's come off her bank), and the stat raised last there.</summary>
    float _looseSpent;
    /// <summary>Verification (--dbg-banked=N): this many lumens more in her bank.</summary>
    float _dbgBanked;
    string? _looseLast;
    /// <summary>Her light's mix of lumen colours (0.296.0): her jelly's, kept for good; a run without one keeps its own.</summary>
    LightMix _looseMix = new();
    LightMix Mix => _jelly?.Mix ?? _looseMix;
    /// <summary>The beam and shot tint last set from the mix (a tint picked in the F1 menu is left alone).</summary>
    Color _mixTint = InkDeep.Game.Fx.HerColor.DefaultWeaponTint;
    int _dbgUpgrade;
    bool _dbgUpgradeShown;
    float _dbgUpgradeAge;

    /// <summary>Her banked lumens toward her next upgrade: her jelly's bank and what this dive has banked since it was saved.</summary>
    float BankProgress => (_jelly?.Lumens ?? 0f) - _looseSpent + _run.Banked - _bankSaved + _dbgBanked;

    static bool AllTop(IReadOnlyDictionary<string, int> levels) => WellTuning.Taken(levels) >= WellTuning.Stats.Length * WellTuning.MostLevel;

    /// <summary>A frame: the spring's circle of light, and the popup once her banking has made it whole (0.318.0: or while she
    /// is in a spring with it reached, so a threshold passed on a step she stopped banking is never missed; 0.420.0: the
    /// whole circle is seen a moment first).</summary>
    void CheckUpgrade()
    {
        var levels = _run.Levels;
        if (_dbgUpgrade > 0 && _levelTime > 1.5f && !_upgrade.IsOpen && !_dbgUpgradeShown)
        {
            _dbgUpgradeShown = true;
            _upgrade.Open(WellTuning.Offer(levels, null, new Random(3)), levels, OnScreen(_world.Player.Position));
        }
        if (_upgrade.IsOpen && _dbgUpgrade == 2 && (_dbgUpgradeAge += (float)GetProcessDeltaTime()) > 1.5f) _upgrade.PickFocused();
        float need = WellTuning.Threshold(WellTuning.Taken(levels));
        bool top = AllTop(levels);
        _springs.Upgrades = WellTuning.Taken(levels);
        _springs.Covered = _upgrade.IsOpen;
        _springs.Progress = top ? -1f : Mathf.Clamp(BankProgress / need, 0f, 1f);
        if (top || !(_world.Banking || AtWell) || BankProgress + 1e-4f < need || !_springs.Whole || _upgrade.IsOpen || _pause.IsOpen || _growth.IsOpen) return;
        var offer = WellTuning.Offer(levels, _jelly?.LastUpgrade ?? _looseLast, new Random(unchecked((int)Time.GetTicksUsec())));
        _upgrade.Open(offer, levels, OnScreen(_world.Player.Position));
        _sfx.PlayPitched("synergy", 0.9f, -6f);
    }

    /// <summary>She chose: the stat a level up at once, the threshold's lumens spent.</summary>
    void Upgrade(string id)
    {
        float need = WellTuning.Threshold(WellTuning.Taken(_run.Levels));
        _run.Levels[id] = _run.Levels.GetValueOrDefault(id) + 1;
        _run.Refresh();
        if (_jelly is { } jelly)
        {
            jelly.Lumens -= need;
            jelly.Levels[id] = jelly.Levels.GetValueOrDefault(id) + 1;
            jelly.LastUpgrade = id;
            if (_jellySaved && !_debugRun) GameSave.Write();
        }
        else
        {
            _looseSpent += need;
            _looseLast = id;
        }
        _sfx.PlayPitched("synergy", 1.25f, -3f);
        _fireBlocked = true;
    }
}
