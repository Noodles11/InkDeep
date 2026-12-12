using System;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Her light's afterimage (the ink look, docs/proposals/CROSSOVER.md §12): where her beam and her bubble shots' light
/// have fallen, the reef keeps its colour a moment after the light has moved on (<see cref="Hold"/> seconds), then
/// fades back to the muted ash over <see cref="Fade"/>. A grid of <see cref="Cell"/>-metre cells over the level, each
/// the light it was last given and how long ago; sent to the post pass as a texture over the level (her_after,
/// her_after_rect: its corner and size in world xz), which takes the larger of it and her light now. What the light
/// fell on is drawn as the post pass draws it (her beam's fan to where it stops, cut by rock; a shot's light round it).
/// </summary>
public sealed class LightMemory
{
    /// <summary>A cell's side (metres); how long a lit cell holds its colour, and how long it then takes to fade.</summary>
    public const float Cell = 0.25f, Hold = 0.1f, Fade = 0.5f;

    int _n;
    float[] _peak = Array.Empty<float>(), _age = Array.Empty<float>();
    // What the charge stones lit for good keep shown, set once (0.266.0: kept afresh every frame, their cells cost ~2 ms).
    float[] _floor = Array.Empty<float>();
    byte[] _bytes = Array.Empty<byte>();
    // The cells still showing some light (lit, not yet faded out): only these age and are written each frame; every other
    // cell shows nothing and its byte is already 0 (0.235.0: the whole grid every frame cost ~15 ms).
    int[] _live = Array.Empty<int>();
    bool[] _isLive = Array.Empty<bool>();
    int _liveCount;
    Image? _image;
    ImageTexture? _texture;
    LevelMap? _map;
    ulong _lastUsec;
    readonly float[] _sight = new float[512];

    /// <summary>How much of her light a point still shows (0..1), now or from a moment ago.</summary>
    public float At(System.Numerics.Vector2 p)
    {
        if (_n == 0) return 0f;
        int x = (int)(p.X / Cell), y = (int)(p.Y / Cell);
        if (x < 0 || y < 0 || x >= _n || y >= _n) return 0f;
        return Shown(x + y * _n);
    }

    float Shown(int i) => MathF.Max(_peak[i] * (1f - Mathf.SmoothStep(Hold, Hold + Fade, _age[i])), _floor[i]);

    void Reset(LevelMap map)
    {
        _map = map;
        _n = (int)MathF.Ceiling(map.Size / Cell) + 1;
        _peak = new float[_n * _n];
        _floor = new float[_n * _n];
        _age = new float[_n * _n];
        Array.Fill(_age, Hold + Fade);
        _kept.Clear();
        _bytes = new byte[_n * _n];
        _live = new int[_n * _n];
        _isLive = new bool[_n * _n];
        _liveCount = 0;
        _image = Image.CreateFromData(_n, _n, false, Image.Format.R8, _bytes);
        _texture = ImageTexture.CreateFromImage(_image);
        RenderingServer.GlobalShaderParameterSet(OctoShoots.Game.Fx.SN.Of("her_after"), _texture);
        RenderingServer.GlobalShaderParameterSet(OctoShoots.Game.Fx.SN.Of("her_after_rect"), new Vector4(0f, 0f, _n * Cell, _n * Cell));
    }

    /// <summary>An open level's window moved on by <paramref name="by"/> (metres, whole cells of it): what her light lit keeps its place.</summary>
    public void Shift(System.Numerics.Vector2 by)
    {
        if (_n == 0) return;
        int dx = (int)MathF.Round(by.X / Cell), dy = (int)MathF.Round(by.Y / Cell);
        var peak = new float[_peak.Length];
        var floor = new float[_floor.Length];
        var age = new float[_age.Length];
        Array.Fill(age, Hold + Fade);
        for (int y = 0; y < _n; y++)
        for (int x = 0; x < _n; x++)
        {
            int sx = x + dx, sy = y + dy;
            if (sx < 0 || sy < 0 || sx >= _n || sy >= _n) continue;
            peak[y * _n + x] = _peak[sy * _n + sx];
            floor[y * _n + x] = _floor[sy * _n + sx];
            age[y * _n + x] = _age[sy * _n + sx];
        }
        _peak = peak;
        _floor = floor;
        _age = age;
        _kept.Clear();
        // (Rare: the live cells and every byte worked out afresh.)
        Array.Clear(_isLive);
        _liveCount = 0;
        for (int i = 0; i < _peak.Length; i++)
        {
            _bytes[i] = Byte(i);
            if (_age[i] < Hold + Fade && _peak[i] > 0f) Live(i);
        }
    }

    void Live(int i)
    {
        if (_isLive[i]) return;
        _isLive[i] = true;
        _live[_liveCount++] = i;
    }

    byte Byte(int i) => (byte)(Mathf.Clamp(Shown(i), 0f, 1f) * 255f);

    /// <summary>
    /// A frame: every cell ages; those her beam lights now, and those round her bubbles' lights (each a centre, a reach,
    /// a strength: CombatView.Lights), take their light; the texture is sent on.
    /// </summary>
    public void Step(PlaneWorld world, Vector4[] shotLights, int shotCount)
    {
        if (!ReferenceEquals(world.Map, _map)) Reset(world.Map);
        ulong now = Time.GetTicksUsec();
        float dt = _lastUsec == 0 ? 0f : Mathf.Min((now - _lastUsec) / 1e6f, 0.1f);
        _lastUsec = now;
        for (int k = 0; k < _liveCount; k++) _age[_live[k]] += dt;
        if (world.BeamOn)
        {
            // Her beam's light as the post pass draws it (reef_show.gdshaderinc's rs_beam): its fan along her aim to where
            // it stops, strongest down its middle and near her, cut off by the rock between.
            var from = world.Beam.Position;
            var aim = world.BeamAim;
            float reach = System.Numerics.Vector2.Distance(from, world.BeamEnd) + 1.5f;
            float half = MathF.Max(world.BeamSpread, world.Beam.HalfAngle);
            // How far sight reaches across the cone, a ray to each cell's width at its far edge (0.266.0: a line of sight
            // to every cell it lit cost ~3 ms a frame).
            float aimAngle = MathF.Atan2(aim.Y, aim.X), span = MathF.Min(half * 1.1f, MathF.PI);
            int rays = Math.Clamp((int)MathF.Ceiling(2f * span * reach / Cell) + 1, 2, _sight.Length);
            float step = 2f * span / (rays - 1);
            // (Only the cone's box is visited, not the whole circle round her.)
            System.Numerics.Vector2 lo = from, hi = from;
            for (int r = 0; r < rays; r++)
            {
                float a = aimAngle - span + step * r;
                var dir = new System.Numerics.Vector2(MathF.Cos(a), MathF.Sin(a));
                _sight[r] = world.SightReach(from, dir, reach);
                lo = System.Numerics.Vector2.Min(lo, from + dir * reach);
                hi = System.Numerics.Vector2.Max(hi, from + dir * reach);
            }
            Visit(from, reach, lo - new System.Numerics.Vector2(Cell), hi + new System.Numerics.Vector2(Cell), (p, i) =>
            {
                var to = p - from;
                float d = to.Length();
                if (d >= reach) return 0f;
                float angle = d < 1e-3f ? 0f : MathF.Acos(Math.Clamp(System.Numerics.Vector2.Dot(to / d, aim), -1f, 1f));
                float cone = (1f - Mathf.SmoothStep(half * 0.6f, half * 1.1f, angle)) * Mathf.SmoothStep(0.15f, 0.9f, d);
                if (cone <= 0f) return 0f;
                float fall = MathF.Pow(1f - d / reach, 0.9f) * (1f - Mathf.SmoothStep(reach * 0.55f, reach, d));
                // (Line of sight last, and only where the light would change the cell: it is the dear part.)
                float v = cone * fall;
                if (fall <= 0.02f || v <= 0.02f || v < Shown(i)) return 0f;
                float off = MathF.Atan2(to.Y, to.X) - aimAngle;
                off -= MathF.Tau * MathF.Round(off / MathF.Tau);
                int r = Math.Clamp((int)MathF.Round((off + span) / step), 0, rays - 1);
                return d <= _sight[r] ? v : 0f;
            });
        }
        for (int s = 0; s < shotCount; s++)
        {
            var l = shotLights[s];
            var at = new System.Numerics.Vector2(l.X, l.Y);
            float r = l.Z, k = Mathf.Clamp(l.W * ShotShown, 0f, 1f);
            Visit(at, r * ShotReach, (p, i) =>
            {
                float d2 = System.Numerics.Vector2.DistanceSquared(p, at);
                return k * Mathf.Exp(-d2 / (r * r * ShotSpread));
            });
        }
        // A charge stone lit for good keeps the reef round it shown, for good.
        foreach (var c in world.ChargeStones)
            if (c.Kept) Keep(world, c);
        // The live cells' bytes; one faded out this frame writes its last (0) and leaves the list.
        for (int k = 0; k < _liveCount;)
        {
            int i = _live[k];
            _bytes[i] = Byte(i);
            if (_age[i] >= Hold + Fade)
            {
                _isLive[i] = false;
                _live[k] = _live[--_liveCount];
            }
            else k++;
        }
        _image!.SetData(_n, _n, false, Image.Format.R8, _bytes);
        _texture!.Update(_image);
    }

    /// <summary>How much of a bubble's halo strength (CombatView.Lights' w) counts as showing the reef: the post pass's own.</summary>
    public const float ShotShown = 4f;
    /// <summary>
    /// How wide a bubble's light shows the reef (its halo's reach squared × this) and how far out it is kept; the post
    /// pass shows a shot's light now by the same numbers (topdown_post's shot_spread, shot_gain: CameraRig.SetShotLight),
    /// so all her light, beam and shots, is one light that lingers the same.
    /// </summary>
    public const float ShotSpread = 3f, ShotReach = 2.6f;

    /// <summary>How far round a charge stone lit for good the reef stays shown (metres).</summary>
    public const float KeptReach = ChargeStoneTuning.ShownReach + 1.5f;

    /// <summary>The kept charge stones whose cells are in the floor (worked out once: line of sight is dear).</summary>
    readonly System.Collections.Generic.HashSet<ChargeStone> _kept = new();

    void Keep(PlaneWorld world, ChargeStone c)
    {
        if (!_kept.Add(c)) return;
        Visit(c.Position, KeptReach, (p, i) =>
        {
            float v = 1f - Mathf.SmoothStep(KeptReach * 0.45f, KeptReach, System.Numerics.Vector2.Distance(p, c.Position));
            if (v > 0.02f && v > _floor[i] && world.LineOfSight(c.Position, p))
            {
                _floor[i] = v;
                _bytes[i] = Byte(i);
            }
            return 0f;
        });
    }

    /// <summary>Each cell within reach of a point gives its light; a cell lit more than it still shows takes it afresh.</summary>
    void Visit(System.Numerics.Vector2 c, float reach, Func<System.Numerics.Vector2, int, float> light) =>
        Visit(c, reach, c - new System.Numerics.Vector2(reach), c + new System.Numerics.Vector2(reach), light);

    void Visit(System.Numerics.Vector2 c, float reach, System.Numerics.Vector2 lo, System.Numerics.Vector2 hi, Func<System.Numerics.Vector2, int, float> light)
    {
        int x0 = Math.Max(0, (int)(lo.X / Cell)), x1 = Math.Min(_n - 1, (int)(hi.X / Cell));
        int y0 = Math.Max(0, (int)(lo.Y / Cell)), y1 = Math.Min(_n - 1, (int)(hi.Y / Cell));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            var p = new System.Numerics.Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);
            if (System.Numerics.Vector2.DistanceSquared(p, c) > reach * reach) continue;
            int i = x + y * _n;
            float v = light(p, i);
            if (v > 0.02f && v >= Shown(i))
            {
                _peak[i] = v;
                _age[i] = 0f;
                Live(i);
            }
        }
    }
}
