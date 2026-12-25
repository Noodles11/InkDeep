using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>A depth read as rooms and the ways between them (stage 4 of docs/superpowers/specs/2026-12-24-ink-deep-v2-plan.md).</summary>
public sealed class ReefTopologyTests
{
    /// <summary>Round rooms (x, z, radius) and the passages (a, b) between them, on a map 90 × 60.</summary>
    static ReefTopology Read((float X, float Z, float R)[] rooms, (int A, int B)[] ways, Vector2 landing)
    {
        const int width = 90;
        var water = new bool[width * 60];
        for (int i = 0; i < water.Length; i++)
        {
            var p = new Vector2(i % width, i / width);
            water[i] = rooms.Any(r => Vector2.Distance(p, new(r.X, r.Z)) < r.R) || ways.Any(w =>
            {
                Vector2 a = new(rooms[w.A].X, rooms[w.A].Z), b = new(rooms[w.B].X, rooms[w.B].Z);
                float t = Math.Clamp(Vector2.Dot(p - a, b - a) / (b - a).LengthSquared(), 0f, 1f);
                return Vector2.Distance(p, a + (b - a) * t) < 1.3f;
            });
        }
        return new ReefTopology(water, width, landing);
    }

    // A chain 0–1–2 with a loop 2–3–4 and a dead end 5 off the loop.
    static readonly (float, float, float)[] Rooms = [(10, 30, 6), (28, 30, 6), (46, 30, 7), (62, 14, 6), (62, 46, 6), (80, 14, 6)];
    static readonly (int, int)[] Ways = [(0, 1), (1, 2), (2, 3), (2, 4), (3, 4), (3, 5)];

    [Fact]
    public void Round_rooms_and_the_ways_between_them_are_read_as_drawn()
    {
        var reef = Read(Rooms, Ways, new Vector2(10, 30));
        int Id(int room) => reef.RoomAt(new Vector2(Rooms[room].Item1, Rooms[room].Item2))!.Id;
        Assert.Equal(6, Enumerable.Range(0, 6).Select(Id).Distinct().Count());
        // (A long passage may be a room of its own between two: ways are counted, not steps.)
        Assert.True(reef.Rooms[Id(0)].DeadEnd);
        Assert.True(reef.Rooms[Id(5)].DeadEnd);
        Assert.Equal(2, reef.Rooms[Id(1)].Exits.Count);
        Assert.True(reef.Rooms[Id(2)].Junction);
        Assert.True(reef.Rooms[Id(3)].Junction);
        Assert.False(reef.Rooms[Id(4)].Junction);
        Assert.Equal(1, reef.Loops);
    }

    [Fact]
    public void Its_rooms_know_their_middle_their_size_and_how_far_they_are_by_water()
    {
        var reef = Read(Rooms, Ways, new Vector2(10, 30));
        var last = reef.RoomAt(new Vector2(80, 14))!;
        Assert.InRange(Vector2.Distance(last.Centre, new Vector2(80, 14)), 0f, 1.5f);
        Assert.InRange(last.Radius, 5f, 7f);
        // 36 to the third room, 23 up to the fourth, 18 on.
        Assert.InRange(last.Far, 70f, 84f);
        Assert.Equal(last, reef.Rooms.MaxBy(r => r.Far));
    }

    [Fact]
    public void Rock_belongs_to_no_room_and_all_water_to_one()
    {
        var reef = Read(Rooms, Ways, new Vector2(10, 30));
        Assert.Null(reef.RoomAt(new Vector2(45, 5)));
        Assert.Equal(reef.Rooms.Sum(r => r.Cells), Enumerable.Range(0, 90 * 60).Count(i => reef.RoomAt(new Vector2(i % 90, i / 90)) is not null));
        // The rooms within reach of the rock between 2, 3 and 4 (and the ways that join them, where long enough to be rooms).
        Assert.True(reef.RoomsNear(new Vector2(57, 30), 13f).Count >= 3);
    }
}
