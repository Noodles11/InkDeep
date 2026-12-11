using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.TopDown;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.Title;

public partial class TitleMain
{
    const float LetterContactScale = 0.30f;
    const float Intact = -100000f;
    readonly ReefBeamField _menuBeams = new(raySpacing: 0.055f, contactScale: LetterContactScale);
    readonly Dictionary<Button, TitleLettering> _lettering = new();
    SubViewport? _letterAtlas;
    CombatView _combat = null!;
    bool _shotQueued;
    float _shotArrived = -1f, _dissolveFront = Intact;
    float WakeLead => Reduced ? 0.12f : MurklingWake.Gap * (MurklingWake.RingCount - 1) + 0.12f;
    float WakeTime => _shotArrived < 0f ? -1f : _phaseTime - _shotArrived;

    void PrepareLettering()
    {
        var atlas = new SubViewport { TransparentBg = true, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        int width = 0, top = 0;
        foreach (var (button, _, _) in _items)
        {
            var word = new TitleLettering(button, atlas, top);
            _lettering.Add(button, word);
            width = Math.Max(width, word.AtlasRegion.Size.X);
            top = word.AtlasRegion.End.Y;
        }
        atlas.Size = new Vector2I(width, top);
        _letterAtlas = atlas;
        AddChild(atlas);
        RenderingServer.FramePostDraw += ReadLettering;
    }

    void ReadLettering()
    {
        RenderingServer.FramePostDraw -= ReadLettering;
        if (_letterAtlas is not { } atlas) return;
        _letterAtlas = null;
        using var mask = atlas.GetTexture()?.GetImage();
        atlas.QueueFree();
        if (mask is null || mask.IsEmpty()) return;
        mask.Convert(Image.Format.Rgba8);
        var shader = GD.Load<Shader>("res://assets/shaders/title_lettering.gdshader");
        foreach (var word in _lettering.Values)
        {
            word.ReadMask(mask, shader, Murk, MurkEdge);
            word.Material?.SetShaderParameter("contact_scale", LetterContactScale);
        }
    }

    Vector2 MenuTarget(Button button) => _lettering.TryGetValue(button, out var word) ? word.Target : button.GetGlobalRect().GetCenter();

    SVec? MenuShotContact(SVec from, SVec to)
        => _phase == Phase.Choosing && _shotArrived < 0f ? LetterContact(from, to) : null;

    SVec? LetterContact(SVec from, SVec to)
    {
        var cam = _camera.Camera;
        var a = cam.UnprojectPosition(new Vector3(from.X, LevelMap.SwimBand, from.Y));
        var b = cam.UnprojectPosition(new Vector3(to.X, LevelMap.SwimBand, to.Y));
        float nearest = float.PositiveInfinity;
        foreach (var (button, word) in _lettering)
        {
            float front = _chosen?.Button == button ? _dissolveFront : Intact;
            if (word.FirstHit(a, b, _strikeFrom, _strikeDir, front, out float fraction))
                nearest = Mathf.Min(nearest, fraction);
        }
        if (float.IsPositiveInfinity(nearest)) return null;
        var at = a.Lerp(b, nearest);
        var origin = cam.ProjectRayOrigin(at);
        var direction = cam.ProjectRayNormal(at);
        var hit = origin + direction * ((LevelMap.SwimBand - origin.Y) / direction.Y);
        return new SVec(hit.X, hit.Z);
    }

    float TraceMenuBeam(SVec from, SVec direction, float range, out bool hit)
    {
        var contact = LetterContact(from, from + direction * range);
        hit = contact.HasValue;
        return contact is { } at ? Math.Clamp(SVec.Dot(at - from, direction), 0f, range) : range;
    }

    bool JoinsMenuContact(SVec at)
    {
        var screen = _camera.Camera.UnprojectPosition(new Vector3(at.X, LevelMap.SwimBand, at.Y));
        foreach (var word in _lettering.Values)
            if (word.NearInk(screen)) return true;
        return false;
    }

    // Homogeneous plane coordinates keep the ink lighting registered to the beam with either camera projection.
    Vector3 MenuPlane(Vector2 screen)
    {
        var camera = _camera.Camera;
        var start = camera.ProjectRayOrigin(screen);
        if (camera.Projection == Camera3D.ProjectionType.Orthogonal)
        {
            var dir = camera.ProjectRayNormal(screen);
            var point = start + dir * ((LevelMap.SwimBand - start.Y) / dir.Y);
            return new Vector3(point.X, point.Z, 1f);
        }
        var ray = camera.ProjectPosition(screen, 1f) - start;
        float height = LevelMap.SwimBand - start.Y;
        return new Vector3(start.X * ray.Y + ray.X * height, start.Z * ray.Y + ray.Z * height, ray.Y);
    }

    void SyncMenuLight(PlaneWorld world)
    {
        var view = GetViewport().GetVisibleRect().Size;
        var origin = MenuPlane(Vector2.Zero);
        var x = (MenuPlane(new Vector2(view.X, 0f)) - origin) / view.X;
        var y = (MenuPlane(new Vector2(0f, view.Y)) - origin) / view.Y;
        foreach (var (button, word) in _lettering)
        {
            word.Layout();
            float wake = _phase == Phase.Choosing && _chosen?.Button == button ? WakeTime : -1f;
            word.Sync(origin, x, y, wake, MurklingWake.LinePixels * view.Y / 900f, Reduced);
        }
        if (_bell.Visible && (Dissolving || Lit() is not null))
            _menuBeams.Sync(world, trace: TraceMenuBeam, joinsContact: JoinsMenuContact);
        else _menuBeams.Hide();
    }

    void StepMenuShot(PlaneWorld world)
    {
        foreach (var e in world.Events)
        {
            if (e.Type == PlaneEventType.Shot) _bell.Spend(e.Size);
            else if (e.Type is PlaneEventType.ShotPopped or PlaneEventType.FastShotImpact)
            {
                _combat.EndShot(e, world.Player.Position);
                if (_phase == Phase.Choosing && _shotArrived < 0f) _shotArrived = _phaseTime;
            }
        }
    }

    void ReleaseMenuLight()
    {
        if (_letterAtlas is not null) RenderingServer.FramePostDraw -= ReadLettering;
        _menuBeams.Release();
    }
}
