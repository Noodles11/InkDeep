using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>
/// (0.434.0) Each way down is a window on the depth below (canvas_funnel_window): the rock round her landing, and over it,
/// where her light falls, a picture chosen by the side she shines from. All of it is read from that depth
/// (FiniteReef.HintAt, RockBelow), off the main thread; the pictures are the game's own (tools/funnel-pictures.ps1).
/// </summary>
public partial class FunnelWindowView : Node3D
{
    /// <summary>Nearer the middle than this (m) it is her beam that tells the side; how fast the side turns and a window comes up (/s).</summary>
    const float Middle = 3.5f, Turn = 5f, Rise = 1.5f;
    /// <summary>How far outside its rim her beam still reaches into one (m).</summary>
    const float Beyond = 9f;

    sealed class Window
    {
        public SVec Shaft;
        public MeshInstance2D? Quad;
        public ShaderMaterial? Look;
        public Task<(DiveHint Hint, float[] Rock)>? Reading;
        public Vector2 Side = Vector2.Down;
        public float Shown, Into;
        public bool Finale;
    }

    readonly List<Window> _windows = new();
    (FiniteReef?, int) _of;

    /// <summary>A frame (<paramref name="origin"/>: the window's corner, sea metres).</summary>
    public void Sync(PlaneWorld world, OpenSea? sea, SVec origin, bool diving, float dt)
    {
        var reef = world.Map.FinalArena ? null : sea?.Finite;
        int band = sea?.Slice ?? 0;
        if (_of != (reef, band))
        {
            foreach (var old in _windows) if (IsInstanceValid(old.Quad)) old.Quad!.QueueFree();
            _windows.Clear();
            _of = (reef, band);
            if (reef is not null)
                foreach (var shaft in reef.DiveSites(band))
                    _windows.Add(new Window { Shaft = shaft, Reading = Task.Run(() => (reef.HintAt(band, shaft), reef.RockBelow(band, shaft))) });
        }
        var root = PaperActorCanvas.Root(this);
        foreach (var window in _windows)
        {
            if (window.Reading is { IsCompleted: true } read)
            {
                window.Reading = null;
                if (read.IsCompletedSuccessfully) (window.Look, window.Finale) = (LookOf(read.Result.Hint, read.Result.Rock, window.Shaft), read.Result.Hint.Finale);
                else GD.PushWarning(read.Exception?.GetBaseException().Message ?? "A funnel could not be read.");
            }
            if (window.Look is null || root is null) continue;
            if (!IsInstanceValid(window.Quad) || window.Quad!.GetParent() != root)
            {
                if (IsInstanceValid(window.Quad)) window.Quad!.QueueFree();
                root.AddChild(window.Quad = new MeshInstance2D { Mesh = PlanarEffects.Quad, ZIndex = PaperLayers.Order(1), Material = window.Look });
            }
            window.Quad.Visible = !diving;
            var at = window.Shaft - origin;
            window.Quad.Transform = new Transform2D(0f, new Vector2(at.X, at.Y)).ScaledLocal(Vector2.One * 2f * OpenSea.ShaftUseRadius);
            // The side she shines from: where she is, or over its middle whence her beam comes.
            var off = world.Player.Position - at;
            var side = SVec.Lerp(-world.Player.Aim, off / Mathf.Max(off.Length(), 0.01f), Mathf.SmoothStep(0.5f, Middle, off.Length()));
            window.Side = window.Side.Lerp(new Vector2(side.X, side.Y), 1f - Mathf.Exp(-Turn * dt));
            var way = window.Side.Normalized();
            float south = Mathf.Max(way.Y, 0f), east = Mathf.Max(way.X, 0f), north = Mathf.Max(-way.Y, 0f), west = Mathf.Max(-way.X, 0f);
            window.Look.SetShaderParameter(SN.Of("sides"), window.Finale ? new Vector4(0f, 0f, 1f, 0f) : new Vector4(south * south, east * east, north * north, west * west));
            window.Into = Mathf.Lerp(window.Into, Into(world, off), 1f - Mathf.Exp(-Turn * dt));
            window.Look.SetShaderParameter(SN.Of("into"), window.Into);
            window.Shown = Mathf.MoveToward(window.Shown, 1f, Rise * dt);
            window.Look.SetShaderParameter(SN.Of("shown"), window.Shown);
        }
    }

    /// <summary>How much of her beam goes down a funnel, she being `off` from its middle: all of it over it; from outside, what
    /// is aimed at it and nothing stops on the way.</summary>
    static float Into(PlaneWorld world, SVec off)
    {
        if (!world.BeamOn) return 0f;
        float away = off.Length() - OpenSea.ShaftUseRadius;
        if (away <= 0f) return 1f;
        var way = world.Player.Aim;
        float along = -SVec.Dot(off, way), aside = (off + way * along).Length();
        if (along <= 0f || away > Beyond || world.LineReach(world.Player.Position, way, Beyond, out _) < away) return 0f;
        return (1f - Mathf.SmoothStep(0.6f, 1.1f, aside / OpenSea.ShaftUseRadius)) * (1f - Mathf.SmoothStep(0.5f * Beyond, Beyond, away));
    }

    static ShaderMaterial LookOf(DiveHint hint, float[] rock, SVec shaft)
    {
        var look = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/canvas_funnel_window.gdshader") };
        var grey = rock.Select(d => (byte)Mathf.Clamp(Mathf.RoundToInt((0.5f + d / 32f) * 255f), 0, 255)).ToArray();
        look.SetShaderParameter("rock", ImageTexture.CreateFromImage(Image.CreateFromData(DiveHint.Side, DiveHint.Side, false, Image.Format.L8, grey)));
        static Texture2D Picture(string name) => GD.Load<Texture2D>($"res://assets/funnel/{name}.png");
        look.SetShaderParameter("shape", Picture($"{hint.BiomeId}-{(int)(Mathf.Abs(shaft.X * 0.618f + shaft.Y * 0.381f)) % 3}"));
        look.SetShaderParameter("threat", Picture(hint.NestNear ? "Nest" : "Murkling"));
        if (hint.Animal is { } animal) look.SetShaderParameter("animal", Picture($"{animal}"));
        if (hint.Rare is { } rare) look.SetShaderParameter("rare", Picture($"{rare.Place}{rare.Landmark}"));
        look.SetShaderParameter("has_animal", hint.Animal is not null);
        look.SetShaderParameter("has_rare", hint.Rare is not null);
        look.SetShaderParameter("throwers", hint.Throwers);
        look.SetShaderParameter("finale", hint.Finale);
        look.SetShaderParameter("danger", hint.Danger);
        look.SetShaderParameter("tint", ReefKinds.Colour(hint.Biome));
        return look;
    }
}
