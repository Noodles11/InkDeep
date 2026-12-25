using System;
using System.Globalization;
using System.Linq;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>
/// (0.434.0) Making the funnels' pictures (tools/funnel-pictures.ps1, FunnelWindowView): `--picture=name,metres` has a
/// capture saved as assets/funnel/name.png: a square so many metres wide round what `--at` names, without her and the
/// HUD, grey, its tones stretched to the full range. `--picture=list` prints which biomes and places each depth of the
/// seed holds, and quits. `--at=spot&lt;k&gt;`: the k-th open spot of the depth's main biome.
/// </summary>
public partial class TopDownMain
{
    const int PictureSide = 384;
    string? _picture, _pictured;
    float _pictureAcross;

    void TakePicture(string value)
    {
        var parts = value.Split(',');
        _picture = parts[0];
        _pictureAcross = parts.Length > 1 ? float.Parse(parts[1], CultureInfo.InvariantCulture) : 18f;
    }

    /// <summary>Each depth: its main biome where most of its water lies, its landmarks and whether a crab is there.</summary>
    static void ListPictures(FiniteReef reef)
    {
        for (int band = 1; band < Crossover.FinalDepth; band++)
            GD.Print($"PICTURES {band} {reef.BiomeBlendAt(Spot(reef, band, 0), band).Dominant.Id} "
                + $"{string.Join('+', reef.BiomeLandmarks(band).Select(l => l.Definition.Kind))} {(reef.Places(band).Any(p => p.Kind == PoiKind.CrabDeal) ? "crab" : "-")}");
    }

    /// <summary>The k-th open spot of a depth's main biome (sea metres): each as far as may be from the ones before it.</summary>
    static SVec Spot(FiniteReef reef, int band, int k)
    {
        var rock = reef.Contour(band);
        var open = Enumerable.Range(0, 70 * 54).Select(i => new SVec((i % 70 - 35) * 4f, (i / 70 - 27) * 4f))
            .Where(p => rock.At(p, opened: false) < -1.2f && reef.Places(band).All(q => SVec.Distance(p, q.At) > 14f)).ToList();
        string main = open.GroupBy(p => reef.BiomeBlendAt(p, band).Dominant.Id).MaxBy(g => g.Count())!.Key;
        open.RemoveAll(p => reef.BiomeBlendAt(p, band) is var blend && (blend.Dominant.Id != main || blend.SecondWeight is > 0.2f and < 0.8f));
        var middle = open.Aggregate(SVec.Zero, (sum, p) => sum + p) / open.Count;
        var picked = new System.Collections.Generic.List<SVec> { open.MinBy(p => SVec.Distance(p, middle)) };
        while (picked.Count <= k) picked.Add(open.MaxBy(p => picked.Min(q => SVec.Distance(p, q)) - 0.3f * SVec.Distance(p, middle)));
        return picked[k];
    }

    SVec? PictureSpot(string where)
    {
        if (Sea is not { Finite: { } reef } sea) return null;
        var at = Spot(reef, sea.Slice, int.Parse(where["spot".Length..], CultureInfo.InvariantCulture));
        if (WindowFor(at) is var corner && corner != _seaW) ShiftSea(corner - _seaW);
        return at - _seaW;
    }

    /// <summary>What she is held aiming at (sea metres; --at=side…).</summary>
    SVec? _dbgLook;

    SVec? FunnelSide(int funnel, char from)
    {
        if (Sea is not { Finite: not null } sea || funnel >= sea.DiveSites.Count) return null;
        var middle = sea.DiveSites[funnel];
        if (WindowFor(middle) is var corner && corner != _seaW) ShiftSea(corner - _seaW);
        _dbgLook = middle;
        return middle - _seaW + 7f * (from switch { 'n' => -SVec.UnitY, 's' => SVec.UnitY, 'e' => SVec.UnitX, _ => -SVec.UnitX });
    }

    /// <summary>What the picture is of: the nearest of what `--at` names, or where she is.</summary>
    SVec PictureOf()
    {
        var her = _world.Player.Position;
        System.Collections.Generic.IEnumerable<SVec> PlacesOf(PoiKind kind) => Sea is { Finite: { } reef } sea ? reef.Places(sea.Slice).Where(p => p.Kind == kind).Select(p => p.At - _seaW) : [];
        SVec Nearest(System.Collections.Generic.IEnumerable<SVec> of) => of.OrderBy(p => SVec.Distance(p, her)).DefaultIfEmpty(her).First();
        return _pictured switch
        {
            { } at when at.StartsWith("fauna") => Nearest(_world.Fauna.Select(f => f.Position)),
            { } at when at.StartsWith("biome-site") => Nearest(_world.BiomeLandmarks.Select(l => l.Position)),
            "reef-crab" => Nearest(PlacesOf(PoiKind.CrabDeal)),
            "reef-nest" => Nearest(PlacesOf(PoiKind.Nest)),
            _ when _dbgMurks => Nearest(_dbgRow.Where(m => m.M.Alive).Select(m => m.M.Position)),
            _ => her,
        };
    }

    void SavePicture(string path)
    {
        var camera = _camera.Camera;
        var shot = GetViewport().GetTexture().GetImage();
        var of = PictureOf();
        var at = camera.UnprojectPosition(new Vector3(of.X, LevelMap.SwimBand, of.Y));
        int side = Math.Min(Mathf.RoundToInt(_pictureAcross / camera.Size * shot.GetHeight()), Math.Min(shot.GetWidth(), shot.GetHeight()));
        int left = Mathf.Clamp(Mathf.RoundToInt(at.X) - side / 2, 0, shot.GetWidth() - side), top = Mathf.Clamp(Mathf.RoundToInt(at.Y) - side / 2, 0, shot.GetHeight() - side);
        shot = shot.GetRegion(new Rect2I(left, top, side, side));
        // (By way of a smaller one: a close-up's dots run together, or they would be as large as what it shows.)
        int smooth = Math.Min(PictureSide, side / 2);
        shot.Resize(smooth, smooth, Image.Interpolation.Trilinear);
        shot.Resize(PictureSide, PictureSide, Image.Interpolation.Cubic);
        shot.Convert(Image.Format.L8);
        var grey = shot.GetData();
        var tones = grey.Order().ToArray();
        float dark = tones[tones.Length / 20], light = Math.Max(tones[tones.Length * 199 / 200], dark + 24f);
        for (int i = 0; i < grey.Length; i++) grey[i] = (byte)Math.Clamp((grey[i] - dark) / (light - dark) * 255f, 0f, 255f);
        Image.CreateFromData(PictureSide, PictureSide, false, Image.Format.L8, grey).SavePng(path);
    }

    ImageTexture? _allLit;

    /// <summary>Without her, her beam as drawn and the HUD, and all of it in her light.</summary>
    void ClearPicture()
    {
        if (_allLit is null)
        {
            var white = Image.CreateEmpty(2, 2, false, Image.Format.Rgbaf);
            white.Fill(Colors.White);
            _allLit = ImageTexture.CreateFromImage(white);
        }
        RenderingServer.GlobalShaderParameterSet("light_map", _allLit);
        RenderingServer.GlobalShaderParameterSet("reef_beam_count", 0);
        foreach (var layer in GetChildren().OfType<CanvasLayer>()) if (layer.Layer >= 2) layer.Visible = false;
        _bell.Visible = _holes.Visible = _beam.Visible = false;
        // (A mantis shrimp stays out of its burrow.)
        foreach (var animal in _world.Fauna) if (animal.Kind == Core.Plane.FaunaKind.MantisShrimp) animal.Out = 1f;
    }
}
