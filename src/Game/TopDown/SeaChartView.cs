using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Game.Title;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

public partial class SeaChartView : Control
{
    static readonly Color Ink = new("0b1922"), Water = new("294957"), Rock = new("162a32"), Fog = new("10222d"),
        Line = new("537580"), Text = new("e2ece9"), Soft = new("a7c0c6"), Gold = new("ffd68c"), Cyan = new("8ee2d8"),
        Trail = new("ffdd55"), HostileDot = new("ff454f");

    public bool Expanded { get; init; }
    public SeaChart? Chart { get; set; }
    public ChartRoute? Route { get; set; }
    public IReadOnlyDictionary<ChartCell, byte>? BelowTerrain { get; set; }
    public SVec? Landing { get; set; }
    public SVec Player { get; set; }
    /// <summary>(0.374.0) Her mark white in a soft glow (the Tab map: she is found at once), the glow pulsing while Pulse
    /// (the map held open).</summary>
    public bool Beacon { get; set; }
    public bool Pulse { get; set; }
    public SVec Heading { get; set; }
    public IReadOnlyList<SVec> Hostiles { get; set; } = Array.Empty<SVec>();
    /// <summary>(0.427.0) The lumens she passed with no room for them (PlaneWorld.MarkedLumens): small gold dots.</summary>
    public IReadOnlyList<SVec> LeftLumens { get; set; } = Array.Empty<SVec>();
    public string HereTitle { get; set; } = "";
    public string BiomeTitle { get; set; } = "";
    public string BelowTitle { get; set; } = "";
    public string BelowNote { get; set; } = "";
    public string Alternate { get; set; } = "";
    public float? ForkBearing { get; set; }
    public bool Below { get; private set; }
    public event Action? Changed;

    SVec _pan;
    float _range = 118f;
    ChartMark? _selected;

    public override void _Ready()
    {
        Material = InkDeep.Game.Ui.DrawerStyle.Paper;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public void Open(SVec player)
    {
        Below = false;
        _pan = SVec.Zero;
        _range = 118f;
        _selected = Chart?.Pin;
        Player = player;
        QueueRedraw();
    }

    public float MiniRange { get; set; } = 64f;
    const float MiniTrail = 24f;
    /// <summary>Where the minimap's view is centred if not on her (MinimapView.Full: all she has charted).</summary>
    public SVec? Focus { get; set; }
    SVec Centre => Expanded ? Player + _pan : Focus ?? Player;
    Rect2 Panel => new(24, 16, Math.Max(1f, Size.X - 48), Math.Max(1f, Size.Y - 32));
    Rect2 Field => Expanded ? new Rect2(Panel.Position + new Vector2(16, 106), new Vector2(Math.Max(1f, Panel.Size.X - 32), Math.Max(1f, Panel.Size.Y - 174)))
        : new Rect2(Vector2.Zero, Size);
    float ScaleOnMap => Math.Min(Field.Size.X, Field.Size.Y) / (Expanded ? _range : MiniRange);
    Vector2 Screen(SVec at)
    {
        var off = (at - Centre) * ScaleOnMap;
        return Field.GetCenter() + new Vector2(off.X, off.Y);
    }

    SVec World(Vector2 point) => Centre + new SVec(point.X - Field.GetCenter().X, point.Y - Field.GetCenter().Y) / ScaleOnMap;

    Rect2 Tab(bool deeper) => new(Panel.Position + new Vector2(deeper ? 112f : 16f, 50f), new Vector2(88f, 29f));

    public void ShowBelow(bool below)
    {
        if (Below == below || below && BelowTitle.Length == 0) return;
        Below = below;
        Changed?.Invoke();
        QueueRedraw();
    }

    public bool Handle(InputEvent e)
    {
        if (!Expanded || !Visible || Chart is null) return false;
        if (e is InputEventMouseMotion motion && motion.ButtonMask.HasFlag(MouseButtonMask.Middle))
        {
            _pan -= new SVec(motion.Relative.X, motion.Relative.Y) / ScaleOnMap;
        }
        else if (e is InputEventMouseButton { Pressed: true } mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Left && Tab(false).HasPoint(mouse.Position)) ShowBelow(false);
            else if (mouse.ButtonIndex == MouseButton.Left && Tab(true).HasPoint(mouse.Position)) ShowBelow(true);
            else if (mouse.ButtonIndex == MouseButton.Right) TogglePin(null);
            else if (Field.HasPoint(mouse.Position) && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                var anchor = World(mouse.Position);
                _range = Math.Clamp(_range * (mouse.ButtonIndex == MouseButton.WheelUp ? 0.8f : 1.25f), 38f, 420f);
                _pan += anchor - World(mouse.Position);
            }
            else if (mouse.ButtonIndex == MouseButton.Left && !Below && Field.HasPoint(mouse.Position))
            {
                var nearest = Destinations().Select(m => (Mark: m, At: MarkAt(m)))
                    .Where(m => m.At is not null).OrderBy(m => m.At!.Value.DistanceSquaredTo(mouse.Position)).FirstOrDefault();
                if (nearest.At is { } at && at.DistanceTo(mouse.Position) <= 23f) TogglePin(nearest.Mark);
            }
            else return false;
        }
        else if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            switch (key.PhysicalKeycode)
            {
                case Key.Q: ShowBelow(!Below); break;
                case Key.Left when !Below: Select(-1); break;
                case Key.Right when !Below: Select(1); break;
                case Key.Enter when !Below: TogglePin(_selected); break;
                case Key.Backspace: TogglePin(null); break;
                default: return false;
            }
        }
        else if (e.IsActionPressed(Controls.InputSetup.MenuTabLeft)) ShowBelow(false);
        else if (e.IsActionPressed(Controls.InputSetup.MenuTabRight)) ShowBelow(true);
        else if (e.IsActionPressed(Controls.InputSetup.MenuLeft) && !Below) Select(-1);
        else if (e.IsActionPressed(Controls.InputSetup.MenuRight) && !Below) Select(1);
        else if (e.IsActionPressed(Controls.InputSetup.MenuAccept) && !Below) TogglePin(_selected);
        else if (e.IsActionPressed(Controls.InputSetup.MenuBack)) TogglePin(null);
        else return false;
        QueueRedraw();
        return true;
    }

    IEnumerable<ChartMark> Destinations() => Chart?.Marks.Where(m => !m.Complete && m.Place != ChartPlace.Arrival) ?? Enumerable.Empty<ChartMark>();

    void Select(int step)
    {
        var marks = Destinations().OrderBy(m => SVec.DistanceSquared(m.Point.Position, Player)).ToList();
        if (marks.Count == 0) { _selected = null; return; }
        int i = _selected is { } m ? marks.FindIndex(p => p.Point == m.Point && p.Place == m.Place) : -1;
        i = i < 0 ? (step > 0 ? 0 : marks.Count - 1) : (i + step + marks.Count) % marks.Count;
        _selected = marks[i];
        if (!Field.Grow(-22f).HasPoint(Screen(marks[i].Point.Position))) _pan = marks[i].Point.Position - Player;
    }

    void TogglePin(ChartMark? mark)
    {
        if (mark is { } m) _selected = m;
        if (Chart!.Pin is { } pin && mark is { } other && pin.Point == other.Point && pin.Place == other.Place) mark = null;
        Chart.PinTo(mark);
        Changed?.Invoke();
    }

    static string PlaceName(ChartPlace kind) => kind switch
    {
        ChartPlace.Arrival => "Arrival", ChartPlace.Spring => "Light spring", ChartPlace.GuardedPearl => "Guarded pearl", ChartPlace.Treasure => "Treasure clam",
        ChartPlace.Cache => "Shell cache", ChartPlace.Shop => "Shop", ChartPlace.Shrine => "Shrine", ChartPlace.Crab => "Crab Deal",
        ChartPlace.Arena => "Boss arena", ChartPlace.Dive => "Dive shaft", ChartPlace.SecretChamber => "Secret chamber", _ => "Light room",
    };

    static string PlaceName(ChartMark mark) => mark.Name ?? PlaceName(mark.Place);


    static Color Tint(ChartPlace kind) => kind is ChartPlace.GuardedPearl or ChartPlace.Arena ? new Color("f6aa9c")
        : kind is ChartPlace.Spring or ChartPlace.LightRoom or ChartPlace.Dive ? Cyan : Gold;

    public override void _Draw()
    {
        if (Chart is null || Size.X < 64f || Size.Y < 64f) return;
        var panel = Panel;
        var field = Field;
        if (Expanded)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.01f, 0.028f, 0.044f, 0.88f));
            DrawRect(panel, new Color(Ink, 0.98f));
            DrawRect(field, Fog);
            DrawWater(field, Below ? BelowTerrain : Chart.Soundings);
            if (ForkBearing is { } turn) DrawFork(field, turn);
        }
        if (Below)
        {
            if (Landing is { } at && field.HasPoint(Screen(at))) Diamond(Screen(at), 8f, Cyan);
        }
        else
        {
            DrawTracks(field);
            foreach (var left in LeftLumens)
            {
                var p = Screen(left);
                if (!field.Grow(-4f).HasPoint(p)) continue;
                DrawCircle(p, 3.4f, Ink, true, -1f, true);
                DrawCircle(p, 2.3f, Gold, true, -1f, true);
            }
            DrawMarks(field);
        }
        var you = Screen(Player);
        if (field.Grow(-9f).HasPoint(you))
        {
            var forward = Heading.LengthSquared() > 0.04f ? new Vector2(Heading.X, Heading.Y).Normalized() : Vector2.Up;
            var mark = Beacon ? Colors.White : Gold;
            if (Beacon)
            {
                float k = Pulse ? 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() * 0.001f * 5f) : 0.4f;
                for (int r = 3; r >= 0; r--)
                    DrawCircle(you, (8f + 5f * r) * (0.85f + 0.3f * k), new Color(1f, 1f, 1f, (0.1f + 0.06f * (3 - r)) * (0.5f + 0.5f * k)), true, -1f, true);
            }
            if (Below) DrawArc(you, 6f, 0f, Mathf.Tau, 16, mark, 1.5f, true);
            else DrawColoredPolygon(new[] { you + forward * 9f, you - forward * 5f + forward.Orthogonal() * 5f, you - forward * 3f, you - forward * 5f - forward.Orthogonal() * 5f }, mark);
        }
        if (!Expanded)
        {
            DrawHostiles(field);
            return;
        }
        Write(field.Position + new Vector2(8, 16), "N ↑", 12, Soft);
        DrawRect(field, Line, false, 1f);
        DrawHeader(panel);
    }

    void DrawHostiles(Rect2 field)
    {
        const float radius = 3.2f;
        var centre = field.GetCenter();
        float reach = field.Size.X * 0.5f;
        foreach (var hostile in Hostiles)
        {
            var p = Screen(hostile);
            if (p.DistanceSquaredTo(centre) >= reach * reach) continue;
            DrawCircle(p, radius + 1f, Ink, true, -1f, true);
            DrawCircle(p, radius, HostileDot, true, -1f, true);
        }
    }

    void DrawHeader(Rect2 panel)
    {
        float w = panel.Size.X - 32f;

        Write(panel.Position + new Vector2(16, 33), "Dive chart", 24, Text);
        foreach (bool deeper in new[] { false, true })
        {
            var tab = Tab(deeper);
            DrawRect(tab, Below == deeper ? Water : Fog);
            Write(tab.Position + new Vector2(12, 20), deeper ? "Below" : "Here", 15, deeper && BelowTitle.Length == 0 ? Line : Text);
        }
        Write(panel.Position + new Vector2(226, 70), Below ? BelowTitle : HereTitle, 16, Text, Math.Max(1, w - 208));
        var note = Below ? BelowNote : Chart!.Pin is { } pin ? PinText(pin) : _selected is { } selected ? PlaceName(selected) : "Select a landmark to pin it";
        if (Below && Alternate.Length != 0) note += $" · Across the boundary: {Alternate}";
        Write(panel.Position + new Vector2(16, 98), note, 13, Soft, w);
        Write(panel.End - new Vector2(panel.Size.X - 16, 43), "Gold arrow  You     Yellow dots  Your trail     Diamond  Landing or pin     + Spring     ! Guarded pearl", 13, Soft, w);
        var hints = Controls.InputSetup.UsingPad ? "LB / RB  Depth view    D-pad  Landmark    A  Pin    B  Clear"
            : "Q  Depth view    Click  Pin    Right click  Clear    Wheel  Zoom    Middle drag  Pan";
        Write(panel.End - new Vector2(panel.Size.X - 16, 19), hints, 13, Soft, w);
    }

    public string PinText(ChartMark mark)
    {
        float direct = SVec.Distance(Player, mark.Point.Position);
        return Route is { ReachesDestination: true } route ? $"{PlaceName(mark)} · {route.Distance:0} m by water"
            : $"{PlaceName(mark)} · {direct:0} m bearing";
    }

    void DrawWater(Rect2 field, IReadOnlyDictionary<ChartCell, byte>? soundings)
    {
        if (soundings is null) return;
        var lo = ChartCell.Of(World(field.Position));
        var hi = ChartCell.Of(World(field.End));
        float width = ScaleOnMap * SeaChart.Cell;
        for (int z = lo.Z; z <= hi.Z; z++)
        for (int x = lo.X; x <= hi.X; x++)
        {
            var cell = new ChartCell(x, z);
            if (!soundings.TryGetValue(cell, out byte mask)) continue;
            var rect = new Rect2(Screen(cell.Centre) - Vector2.One * (width * 0.5f), Vector2.One * (width + 0.45f)).Intersection(field);
            DrawRect(rect, (mask & SeaChart.Water) != 0 ? Water : Rock);
        }
    }

    void DrawFork(Rect2 field, float turn)
    {
        var line = new SVec(MathF.Cos(turn), MathF.Sin(turn));
        float extent = Centre.Length() + field.Size.Length() / ScaleOnMap + 1f;
        var start = Screen(-line * extent);
        var end = Screen(line * extent);
        var corner = new[] { field.Position, new Vector2(field.End.X, field.Position.Y), field.End, new Vector2(field.Position.X, field.End.Y) };
        var ends = new List<Vector2>();
        for (int i = 0; i < corner.Length; i++)
        {
            var cut = Geometry2D.SegmentIntersectsSegment(start, end, corner[i], corner[(i + 1) % corner.Length]);
            if (cut.VariantType == Variant.Type.Vector2) ends.Add(cut.AsVector2());
        }
        if (ends.Count > 1) DrawDashedLine(ends[0], ends[1], new Color(Cyan, 0.68f), 1.5f, 6f);
    }

    void DrawTracks(Rect2 field)
    {
        if (Route is { } route)
            for (int i = 1; i < route.Points.Count; i++)
            {
                var a = Screen(route.Points[i - 1]);
                var b = Screen(route.Points[i]);
                if (field.HasPoint(a) && field.HasPoint(b)) DrawLine(a, b, Cyan, Expanded ? 2.4f : 1.6f, true);
            }
        var trail = Chart!.Trail;
        var inset = field.Grow(-2f);
        int first = Math.Max(0, trail.Count - 2048);
        // (0.302.0) On the minimap only her last MiniTrail metres of trail, in dots half the size (the chart keeps it all).
        if (!Expanded && Focus is null)
        {
            float run = 0f;
            int i = trail.Count - 1;
            while (i > first && run < MiniTrail)
            {
                run += SVec.Distance(trail[i].Position, trail[i - 1].Position);
                i--;
            }
            first = Math.Max(first, i);
        }
        for (int i = first; i < trail.Count; i++)
        {
            var p = Screen(trail[i].Position);
            if (inset.HasPoint(p)) DrawCircle(p, Expanded ? 2f : 0.85f, Trail, true, -1f, true);
        }
    }

    void DrawMarks(Rect2 field)
    {
        foreach (var mark in Chart!.Marks)
        {
            if (MarkAt(mark) is not { } p) continue;
            bool pinned = IsPinned(mark);
            var colour = mark.Complete ? Line : Tint(mark.Place);
            bool selected = Expanded && _selected is { } picked && picked.Point == mark.Point && picked.Place == mark.Place;
            // (0.323.0) Its badge as TopoMap draws a place (PlaceEmblem), smaller on the minimap.
            float k = Expanded ? 0.8f : Focus is null ? 0.68f : 1.3f;
            var outward = p - field.GetCenter();
            if (!Expanded && Focus is null && outward.Length() >= field.Size.X * 0.5f - 12.5f)
            {
                // At the minimap's rim: a small arrow on its badge's outer side, pointing the place's way.
                var way = outward.Normalized();
                var tip = p + way * (9.5f * k + 5f);
                var foot = p + way * (9.5f * k - 1.5f);
                var arrow = new[] { tip, foot + way.Orthogonal() * 4f, foot - way.Orthogonal() * 4f };
                DrawPolyline(new[] { arrow[0], arrow[1], arrow[2], arrow[0] }, Ink, 2f, true);
                DrawColoredPolygon(arrow, colour);
            }
            if (pinned) Diamond(p, Expanded ? 11f : 9f, Cyan);
            else if (mark.Lead || selected) DrawArc(p, 9f, 0f, Mathf.Tau, 18, colour, 1.2f, true);
            PlaceEmblem.Chart(this, mark.Place, p, colour, TitleStyle.Mono, k);
            if (Expanded && !mark.Complete && (mark.Lead || selected || pinned))
            {
                string text = PlaceName(mark);
                float textWidth = TitleStyle.Mono.GetStringSize(text, fontSize: 13).X;
                float x = p.X + textWidth + 18f < field.End.X ? p.X + 15f : p.X - textWidth - 14f;
                if (x >= field.Position.X + 2f) Write(new Vector2(x, p.Y + 4f), text, 13, Text, textWidth + 2f);
            }
        }
    }

    bool IsPinned(ChartMark mark) => Chart?.Pin is { } pin && pin.Point == mark.Point && pin.Place == mark.Place;

    Vector2? MarkAt(ChartMark mark)
    {
        var field = Field;
        var p = Screen(mark.Point.Position);
        var inset = field.Grow(-12f);
        var direction = p - field.GetCenter();
        if (Expanded || Focus is not null ? inset.HasPoint(p) : direction.LengthSquared() <= inset.Size.X * inset.Size.X * 0.25f) return p;
        // (0.322.0) Out of the minimap's reach every place she has found and not finished waits at its rim, pointing
        // its way (DrawMarks); not the dives, found all over the reef.
        if (!Expanded)
            return (mark.Complete || mark.Place is ChartPlace.Dive or ChartPlace.Arrival) && !IsPinned(mark) ? null
                : field.GetCenter() + direction.Normalized() * (inset.Size.X * 0.5f);
        if ((!mark.Lead || mark.Complete) && !IsPinned(mark)) return null;
        float fraction = Math.Min((inset.Size.X * 0.5f) / Math.Max(Math.Abs(direction.X), 0.001f), (inset.Size.Y * 0.5f) / Math.Max(Math.Abs(direction.Y), 0.001f));
        return field.GetCenter() + direction * fraction;
    }

    void Diamond(Vector2 at, float radius, Color colour) => DrawPolyline(new[]
    {
        at + Vector2.Up * radius, at + Vector2.Right * radius, at + Vector2.Down * radius, at + Vector2.Left * radius, at + Vector2.Up * radius,
    }, colour, 2f, true);

    void Write(Vector2 point, string text, int size, Color colour, float width = -1f) =>
        DrawString(TitleStyle.Mono, point, text, HorizontalAlignment.Left, width, size, colour);
}
