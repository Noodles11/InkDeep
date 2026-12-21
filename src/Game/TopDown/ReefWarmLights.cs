using System;
using Godot;
using OctoShoots.Core.Plane;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// (0.349.0) The lights that warm the reef's colour (paper_water_paint's reef_paint_lit): her glow and the lumens' near
/// her, on every level (the point lights' mask, ReefDarkness, is only kept under a roof). Each a texel of
/// reef_warm_lights: x, z, reach (m), strength; with her beam they give the rock its warm palette and full colour, the
/// rest of the reef keeping the cool sea greens. (0.361.0) A lumen's light is plain (strength listed negative): it
/// brightens the reef round it (reef_plain_lit) and leaves its palette as it is.
/// </summary>
static class ReefWarmLights
{
    const int Most = 64;
    /// <summary>A lumen's warmth's reach (m: about its halo's), and how far from her lumens are listed (the view).</summary>
    const float LumenReach = 2.6f, Near = 30f;
    static readonly StringName LightsName = "reef_warm_lights", CountName = "reef_warm_count";
    static readonly float[] Data = new float[Most * 4];
    static readonly byte[] Bytes = new byte[Most * 4 * sizeof(float)];
    static Image? _image;
    static ImageTexture? _texture;

    public static void Sync(PlaneWorld world)
    {
        int n = 0;
        void Add(SVec at, float reach, float strength)
        {
            if (n >= Most) return;
            Data[n * 4] = at.X;
            Data[n * 4 + 1] = at.Y;
            Data[n * 4 + 2] = reach;
            Data[n * 4 + 3] = strength;
            n++;
        }
        var her = world.Player.Position;
        if (world.Aura.Shining) Add(world.Aura.Position, world.Aura.Range, 1f);
        foreach (var s in world.Specks)
            if (!s.Gone && SVec.DistanceSquared(s.Position, her) < Near * Near) Add(s.Position, LumenReach, -1f);
        Buffer.BlockCopy(Data, 0, Bytes, 0, Bytes.Length);
        if (_image is null || _texture is null)
        {
            _image = Image.CreateFromData(Most, 1, false, Image.Format.Rgbaf, Bytes);
            _texture = ImageTexture.CreateFromImage(_image);
            RenderingServer.GlobalShaderParameterSet(LightsName, _texture);
        }
        else
        {
            _image.SetData(Most, 1, false, Image.Format.Rgbaf, Bytes);
            _texture.Update(_image);
        }
        RenderingServer.GlobalShaderParameterSet(CountName, n);
    }
}
