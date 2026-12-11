using Godot;

namespace OctoShoots.Game.Title;

/// <summary>The sweep of light that pushes the other menu items off the screen.</summary>
public partial class MenuPushWave : Control
{
    Vector2 _waveFrom;
    float _wave = -1f;
    const float WaveSeconds = 0.6f, WaveReach = 1500f;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public void Wave(Vector2 from)
    {
        _waveFrom = from;
        _wave = 0f;
    }

    public override void _Process(double delta)
    {
        if (_wave < 0f) return;
        _wave += (float)delta / WaveSeconds;
        if (_wave > 1f) _wave = -1f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_wave < 0f) return;
        float k = _wave, r = WaveReach * (1f - (1f - k) * (1f - k));
        DrawArc(_waveFrom, r, 0f, Mathf.Tau, 96, new Color(1f, 0.95f, 0.85f, 0.45f * (1f - k)), 10f * (1f - k) + 2f, true);
        DrawArc(_waveFrom, r * 0.93f, 0f, Mathf.Tau, 96, new Color(1f, 0.95f, 0.85f, 0.18f * (1f - k)), 18f * (1f - k) + 2f, true);
    }
}
