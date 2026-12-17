using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Game.TopDown;

/// <summary>Native 2D shoreline tiles under the camera's final water frame and HUD.</summary>
public partial class PaperShoreline : CanvasLayer
{
    readonly Dictionary<(int X, int Z, int Band), MeshInstance2D> _tiles = new();
    static readonly StringName CutHeight = "cut_height", ViewEye = "paper_view_eye";
    static QuadMesh? _quad;
    Node2D _sea = null!;
    Shader _ink = null!;
    (int Slice, float Descent)? _cut;
    Vector3? _eye;

    public override void _Ready()
    {
        Layer = PaperActorCanvas.Requested ? -3 : -2; // The frame samples this layer. Screen-space UI starts above the frame.
        Visible = false;
        _ink = GD.Load<Shader>("res://assets/shaders/paper_shoreline.gdshader");
        _sea = new Node2D();
        AddChild(_sea);
    }

    public void AddTile((int X, int Z, int Band) key, Texture2D density)
    {
        RemoveTile(key);
        var material = new ShaderMaterial { Shader = _ink };
        material.SetShaderParameter("density_field", density);
        _quad ??= new QuadMesh { Size = Vector2.One * ReefField.Tile };
        var tile = new MeshInstance2D { Mesh = _quad, Material = material, Visible = false,
            Position = new Vector2((key.X + 0.5f) * ReefField.Tile, (key.Z + 0.5f) * ReefField.Tile) };
        _sea.AddChild(tile);
        _tiles.Add(key, tile);
        if (_cut is { } cut) Place(key.Band, tile, cut.Slice, cut.Descent);
    }

    public void RemoveTile((int X, int Z, int Band) key)
    {
        if (!_tiles.Remove(key, out var tile)) return;
        tile.Hide();
        tile.QueueFree();
    }

    internal void Frame(PaperCameraFrame camera, Vector2 origin, int slice, float descent)
    {
        Visible = true;
        if (Transform != camera.ScreenFromWorld) Transform = camera.ScreenFromWorld;
        if (_sea.Position != origin) _sea.Position = origin;
        if (_eye != camera.Eye)
        {
            _eye = camera.Eye;
            RenderingServer.GlobalShaderParameterSet(ViewEye, camera.Eye);
        }
        if (_cut == (slice, descent)) return;
        _cut = (slice, descent);
        foreach (var (key, tile) in _tiles) Place(key.Band, tile, slice, descent);
    }

    static void Place(int band, MeshInstance2D tile, int slice, float descent)
    {
        float height = descent - (band - slice) * ReefField.Band;
        tile.Visible = height >= 0f && height < ReefField.Band;
        if (tile.Visible) tile.SetInstanceShaderParameter(CutHeight, height);
    }
}
