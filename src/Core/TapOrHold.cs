namespace InkDeep.Core;

/// <summary>A button with two uses: let go within <see cref="HoldAfter"/> it is a tap, kept down past it a hold.</summary>
public struct TapOrHold
{
    public const float HoldAfter = 0.25f;

    float _age;
    bool _down, _ours;

    /// <summary>It is being held (till it is let go, or taken away).</summary>
    public bool Held { get; private set; }

    /// <summary>Each frame: true on the one a tap ends. Not <paramref name="free"/> (the button does something else now),
    /// the press under way is dropped: it takes a new one.</summary>
    public bool Step(bool down, bool free, float dt)
    {
        if (!free) _ours = false;
        else if (down && !_down) (_ours, _age) = (true, 0f);
        else if (down) _age += dt;
        bool tapped = _ours && !down && _age < HoldAfter;
        _ours &= down;
        _down = down;
        Held = _ours && _age >= HoldAfter;
        return tapped;
    }
}
