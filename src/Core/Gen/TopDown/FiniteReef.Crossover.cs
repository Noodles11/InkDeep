using System;
using System.Threading.Tasks;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>
/// The reef prototype (0.194.0, `--reef=crossover`): the rock is the crossover's own (ReefField's warped 3D noise, more of
/// it rock), and the seeded reef's plan is cut into it as before: each depth's passages, chambers, alcoves and shafts,
/// its pockets closed and its open water kept in view. Between depths there is no flat band of rock any more: a
/// passage carries up and down into a tunnel a step or two tall, and elsewhere the noise's own caverns and masses show.
/// </summary>
public sealed partial class FiniteReef
{
    /// <summary>On with `--reef=crossover` on the command line (after Godot's `--`, or in the editor's run arguments).
    /// shortcut: one switch for the whole process while it is a prototype; a run option if it stays.</summary>
    public static bool CrossoverRock { get; set; } = Array.IndexOf(Environment.GetCommandLineArgs(), "--reef=crossover") >= 0;

    /// <summary>The share of the noise that is rock at her planes and on the steps between (fewer there, so caverns
    /// open over and under her water), its slope scaled to about a cell per unit (the carving's units), and how much rock
    /// a passage gains per step away from its depth's plane.</summary>
    const double PlaneRock = 0.72, StepRock = 0.5;
    const float CrossoverScale = 20f, TunnelRise = 1.7f;

    float[]? _crossover;

    void MakeCrossoverRock()
    {
        long seed = _noiseSeed;
        // (A cutoff for each step of a band: the noise's spread differs from step to step, so one cutoff left the steps
        // between her planes almost all rock.)
        var cutoffs = new double[Steps];
        for (int phase = 0; phase < Steps; phase++)
        {
            var values = new float[4096];
            for (int i = 0; i < values.Length; i++)
                values[i] = (float)ReefField.Density((ReefField.Hash(i, 19, phase, seed) & 8191) - 4096,
                    (ReefField.Hash(i, 43, phase, seed) & 8191) - 4096, ((ReefField.Hash(i, 91, phase, seed) & 255) - 128) * Steps + phase, seed);
            Array.Sort(values);
            cutoffs[phase] = ReefField.Cutoff(values, phase == 0 ? PlaneRock : StepRock);
        }
        var rock = new float[_density.Length];
        Array.Fill(rock, Solid);
        Parallel.For(MinSampleDepth, MaxSampleDepth + 1, y =>
        {
            for (int z = MinCellZ; z <= MaxCellZ; z++)
            for (int x = MinCellX; x <= MaxCellX; x++)
            {
                int i = Index(x, z, y);
                if (!_inside[i]) continue;
                float d = (float)(ReefField.Density(x, z, y, seed) - cutoffs[y % Steps]) * CrossoverScale;
                // (The footprint's rim stays rock, so no cavern opens through the reef's outer wall.)
                rock[i] = _boundary[i] ? MathF.Max(d, 1f) : d;
            }
        });
        _crossover = rock;
    }

    /// <summary>The steps between depths: the noise's rock, with each plane's water carried into it as a tunnel.</summary>
    void BlendCrossover(float[] rock)
    {
        for (int y = MinSampleDepth + 1; y < MaxSampleDepth; y++)
        {
            if (y % Steps == 0) continue;
            int a = Math.Clamp(y / Steps, 1, Bands), b = Math.Min(a + 1, Bands);
            int offset = Index(MinCellX, MinCellZ, y), above = Index(MinCellX, MinCellZ, a * Steps), below = Index(MinCellX, MinCellZ, b * Steps);
            float up = TunnelRise * Math.Abs(y - a * Steps), down = TunnelRise * Math.Abs(b * Steps - y);
            // (Over the first depth and under the last the reef stays closed.)
            float end = y < Steps || y > Bands * Steps ? 0.95f : 0f;
            for (int i = 0; i < Plane; i++)
            {
                if (!_inside[offset + i]) continue;
                float tunnel = MathF.Min(_density[above + i] + up, _density[below + i] + down);
                _density[offset + i] = (CanCarve(offset + i) ? SdfMath.SMin(rock[offset + i], tunnel, 0.85f) : rock[offset + i]) + end;
            }
        }
    }
}
