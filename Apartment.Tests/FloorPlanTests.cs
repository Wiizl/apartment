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
        // Within 8% (the balcony's printed 3.4 includes its parapet; the plan's walls are drawn by hand).
        Assert.InRange(room.Area, room.PlanArea * 0.92f, room.PlanArea * 1.08f);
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
            var wall = FloorPlan.Walls.SingleOrDefault(w => w.Area.Contains(c));
            Assert.True(wall != null, $"{d.Id}: no wall at its threshold");
            float along = wall!.AlongX ? c.X : c.Y;
            Assert.Contains(wall.Openings, o => o.Kind == OpeningKind.Door && o.From <= along && o.To >= along && o.Bottom <= d.FloorY + 0.01f);
        }
    }
}
