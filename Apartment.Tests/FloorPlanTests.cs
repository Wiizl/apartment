using Apartment.World;

namespace Apartment.Tests;

/// <summary>The rooms keep the plan's sizes and proportions (docs/plan.png, 145 px = 1 m).</summary>
public class FloorPlanTests
{
    public static TheoryData<string> RoomsWithArea => new(FloorPlan.Rooms.Where(r => r.PlanArea > 0).Select(r => r.Id));

    [Theory]
    [MemberData(nameof(RoomsWithArea))]
    public void Room_area_matches_the_plan(string id)
    {
        var room = FloorPlan.Rooms.Single(r => r.Id == id);
        // In plan meters, within 8% (the balcony's printed 3.4 includes its parapet; the plan's walls are drawn by hand).
        float planArea = room.Area / (FloorPlan.Scale * FloorPlan.Scale);
        Assert.InRange(planArea, room.PlanArea * 0.92f, room.PlanArea * 1.08f);
    }

    [Fact]
    public void Living_room_has_the_plans_proportions()
    {
        // Inner corners on the plan: (1129, 329) to (1565, 958).
        var a = FloorPlan.FromPixels(1129, 329);
        var b = FloorPlan.FromPixels(1565, 958);
        var r = FloorPlan.Living.Areas.Single();
        Assert.Equal(a.X, r.X0, 0.05f);
        Assert.Equal(a.Y, r.Z0, 0.05f);
        Assert.Equal(b.X, r.X1, 0.05f);
        Assert.Equal(b.Y, r.Z1, 0.05f);
    }

    [Fact]
    public void Rooms_do_not_overlap()
    {
        var areas = FloorPlan.Rooms.SelectMany(r => r.Areas.Select(a => (r.Id, a))).ToList();
        for (int i = 0; i < areas.Count; i++)
            for (int j = i + 1; j < areas.Count; j++)
                if (areas[i].Id != areas[j].Id)
                    Assert.False(areas[i].a.Overlaps(areas[j].a), $"{areas[i].Id} overlaps {areas[j].Id}");
    }

    [Fact]
    public void Every_door_sits_in_a_gap_in_a_wall()
    {
        foreach (var d in FloorPlan.Doors.Where(d => d.Kind != DoorKind.Lift))
        {
            var c = d.Threshold.Center;
            // Storeys repeat walls in the same place, so find the one with a door gap at this door's height.
            var gap = FloorPlan.Walls.Where(w => w.Area.Contains(c)).SelectMany(w => w.Openings.Select(o => (w, o)))
                .Where(x => x.o.Kind == OpeningKind.Door && MathF.Abs(x.o.Bottom - d.FloorY) < 0.01f
                    && x.o.From <= (x.w.AlongX ? c.X : c.Y) && x.o.To >= (x.w.AlongX ? c.X : c.Y));
            Assert.True(gap.Any(), $"{d.Id}: no gap in a wall at its threshold");
        }
    }
}

/// <summary>The stairwell is generated per floor, ready to run from floor 1 to floor 9.</summary>
public class StairwellTests
{
    [Fact]
    public void Every_built_floor_is_joined_to_the_next_by_two_flights()
    {
        for (int f = FloorPlan.StairsFromFloor; f < FloorPlan.StairsToFloor; f++)
        {
            float y = FloorPlan.FloorY(f), half = y + FloorPlan.HalfLanding, next = FloorPlan.FloorY(f + 1);
            Assert.Contains(FloorPlan.Flights, x => x.YAtZ0 == y && MathF.Abs(x.YAtZ1 - half) < 1e-4f);
            Assert.Contains(FloorPlan.Flights, x => MathF.Abs(x.YAtZ0 - next) < 1e-4f && MathF.Abs(x.YAtZ1 - half) < 1e-4f);
        }
    }

    [Fact]
    public void Only_the_flights_next_to_floor_6_are_walkable_for_now()
    {
        var walkable = FloorPlan.Flights.Where(f => f.Walkable).ToList();
        Assert.Equal(2, walkable.Count);
        Assert.All(walkable, f => Assert.True(MathF.Min(f.YAtZ0, f.YAtZ1) >= -FloorPlan.HalfLanding - 0.01f && MathF.Max(f.YAtZ0, f.YAtZ1) <= FloorPlan.HalfLanding + 0.01f));
    }

    [Fact]
    public void Floor_7_repeats_the_apartments_outer_walls()
    {
        float y7 = FloorPlan.FloorY(7);
        Assert.Contains(FloorPlan.Walls, w => w.Top >= y7 + FloorPlan.WallHeight - 0.01f && w.Openings.Any(o => o.Kind == OpeningKind.Window && o.Bottom > y7));
        Assert.True(FloorPlan.Walls.Count(w => w.Bottom >= FloorPlan.WallHeight - 0.01f && w.Bottom < y7 + 0.01f) >= 6);
    }
}
