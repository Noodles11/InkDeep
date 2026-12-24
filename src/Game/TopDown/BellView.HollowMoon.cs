using Godot;
using InkDeep.Core.Bosses;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.TopDown.Bosses;

namespace InkDeep.Game.TopDown;

public partial class BellView
{
    public bool HollowMoon { get; init; }
    public float HollowMoonScale { get; init; } = 1f;
    Vector4 _moonGonads = Vector4.One;
    /// <summary>Freed, its ink runs off: how much of it is gone (0..1), and how long that takes (s).</summary>
    float _moonGone;
    const float MoonGoing = 3.2f;
    readonly BossSurfaces _moonSurface = new();
    int[] _moonRibbonIndices = System.Array.Empty<int>();

    public void SyncHollowMoon(PlaneBoss boss, HollowMoonState moon, float dt, Camera3D? camera, bool planar)
    {
        _moonSurface.SetPlanar(planar);
        if (_paperRibbons != planar)
        {
            _paperRibbons = planar;
            _strandMaterial.SetShaderParameter("paper_ribbon", planar);
            if (!planar) _strandMesh.CustomAabb = new Aabb();
        }
        _time += dt;
        bool summoning = boss.Act == BossAct.Telegraph && moon.Attack == HollowMoonAttack.Summon && !boss.Freed;
        float awake = boss.Stage == BossStage.Waiting ? 0f : boss.Stage == BossStage.Drop
            ? Mathf.SmoothStep(0f, HollowMoonBoss.WakeSeconds, boss.StageTime) : 1f;
        int remaining = boss.Freed ? 0 : 5 - boss.Phase;
        for (int i = 0; i < 4; i++)
            _moonGonads[i] = Mathf.MoveToward(_moonGonads[i], i < remaining ? 1f : 0f, dt * 2.2f);

        Position = new Vector3(boss.Position.X, LevelMap.SwimBand + 0.11f * Mathf.Sin(_time * 1.1f), boss.Position.Y);
        Scale = Vector3.One * HollowMoonScale;
        var velocity = new Vector3(moon.Velocity.X, 0f, moon.Velocity.Y);
        var lean = Vector3.Up.Cross(velocity);
        var tilt = lean.LengthSquared() > 0.001f ? new Basis(lean.Normalized(), Mathf.Min(lean.Length() * 0.11f, 0.42f)) : Basis.Identity;
        _body.Basis = _body.Basis.Slerp(tilt, 1f - Mathf.Exp(-4f * dt));
        float before = _pulse;
        _phase = Mathf.PosMod(_phase + dt * (0.32f + 0.08f * velocity.Length()), 1f);
        float contraction = Contraction(_phase) * 0.46f;
        if (summoning) contraction = Mathf.Max(contraction, 0.6f * Mathf.SmoothStep(0f, HollowMoonBoss.SummonSeconds, boss.ActTime));
        _pulse = Mathf.Lerp(_pulse, contraction, 1f - Mathf.Exp(-14f * dt));
        _bellMaterial.SetShaderParameter("pulse", _pulse);
        _bellMaterial.SetShaderParameter("waking", awake);
        _bellMaterial.SetShaderParameter("gonads", _moonGonads);
        _bellMaterial.SetShaderParameter("illuminated", moon.Illuminated);
        float warning = boss.Act == BossAct.Telegraph && !summoning ? Mathf.SmoothStep(0f, boss.TelegraphLength, boss.ActTime) : 0f;
        _bellMaterial.SetShaderParameter("warning", warning);
        _moonGone = boss.Freed ? Mathf.MoveToward(_moonGone, 1f, dt / MoonGoing) : 0f;
        _bellMaterial.SetShaderParameter("gone", _moonGone);
        _strandMaterial.SetShaderParameter("gone", _moonGone);
        _strandMaterial.SetShaderParameter("illuminated", moon.Illuminated);
        _strandMaterial.SetShaderParameter("summoning", summoning ? Mathf.SmoothStep(0f, 0.5f, boss.ActTime) : 0f);
        _strandMaterial.SetShaderParameter("charge_time", boss.ActTime);
        _calm = 0.72f;
        StepStrands(dt, dt > 0f ? (_pulse - before) / dt : 0f, false);
        if (camera is not null) DrawStrands(camera.GlobalPosition);
    }
}
