using Godot;
using OctoShoots.Core.Plane;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.Fx;

/// <summary>Uploads the simulation's pressure fronts for the camera's refraction pass.</summary>
public sealed class WaterSwells
{
    const int Max = WaterMotion.MaxRipples;
    public WaterMotion? Motion { get; set; }
    public Vector4[] Rings { get; } = new Vector4[Max];
    public Vector4[] Dirs { get; } = new Vector4[Max];
    public Vector4[] Shapes { get; } = new Vector4[Max * (WaterRipple.OutlineSamples / 4)];
    public float[] Bases { get; } = new float[Max];
    public int Count { get; private set; }

    /// <summary>Reach is in multiples of the standard 2.6 metre swell.</summary>
    public void AddRing(Vector2 at, float strength, float reach, float life = 0.7f, float snap = 2f, float startRadius = 0.25f, float[]? outline = null)
        => Motion?.AddRipple(new SVec(at.X, at.Y), strength, reach * 2.6f, life, snap, startRadius, outline);

    public void AddInward(Vector2 at, float strength, float reach, float life, bool spring = false)
        => Motion?.AddRipple(new SVec(at.X, at.Y), strength, reach * 2.6f, life, spring ? -8f : -2f);

    public void Sync()
    {
        Count = Motion?.Ripples.Count ?? 0;
        for (int i = 0; i < Count; i++)
        {
            var wave = Motion!.Ripples[i];
            Rings[i] = new Vector4(wave.Position.X, wave.Position.Y, wave.Progress, wave.Strength);
            Dirs[i] = new Vector4(wave.Heading.X, wave.Heading.Y, wave.Reach / 2.6f, wave.Snap);
            Bases[i] = wave.StartRadius;
            int groups = WaterRipple.OutlineSamples / 4;
            for (int j = 0; j < groups; j++)
            {
                int k = j * 4;
                Shapes[i * groups + j] = wave.Outline is { } shape ? new Vector4(shape[k], shape[k + 1], shape[k + 2], shape[k + 3])
                    : Vector4.One * wave.StartRadius;
            }
        }
    }

    public Vector2 PushAt(Vector2 at)
    {
        var flow = Motion?.FlowAt(new SVec(at.X, at.Y)) ?? SVec.Zero;
        return new Vector2(flow.X, flow.Y);
    }
}
