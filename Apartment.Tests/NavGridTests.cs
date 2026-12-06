using Apartment.Actors;
using Apartment.World;
using Microsoft.Xna.Framework;

namespace Apartment.Tests;

/// <summary>NPC pathfinding: the main apartment only, around walls and through doors.</summary>
public class NavGridTests
{
    private static readonly Vector2 Hall = FloorPlan.P(2.4f, 5.5f), Living = FloorPlan.P(4.6f, 4.0f), Kitchen = FloorPlan.P(1.0f, 1.0f),
        Toilet = FloorPlan.P(0.8f, 4.5f), Balcony = FloorPlan.P(4.8f, 1.05f), Landing = FloorPlan.P(0.3f, 7.0f);

    [Fact]
    public void Paths_reach_every_room_with_the_doors_open()
    {
        var level = new Level(openDoors: true);
        foreach (var goal in new[] { Living, Kitchen, Toilet, Balcony, FloorPlan.P(0.8f, 3.2f) })
        {
            var path = level.Nav.FindPath(Hall, goal);
            Assert.NotNull(path);
            Assert.True(Vector2.Distance(path![^1], goal) < 0.15f);
        }
    }

    [Fact]
    public void Paths_stay_on_free_cells_and_off_the_walls()
    {
        var level = new Level(openDoors: true);
        var path = level.Nav.FindPath(Kitchen, Balcony)!;
        for (int k = 0; k + 1 < path.Count; k++)
            for (float t = 0; t <= 1f; t += 0.02f)
            {
                var p = Vector2.Lerp(path[k], path[k + 1], t);
                Assert.True(NavGrid.IsApartmentFloor(p.X, p.Y), $"path leaves the floor at {p}");
                Assert.True(level.Walk.CanStand(p, 0f, Player.Radius), $"too close to a wall at {p}");
            }
    }

    [Fact]
    public void Closed_doors_block_unless_the_npc_opens_them()
    {
        var level = new Level(openDoors: false);
        Assert.Null(level.Nav.FindPath(Hall, Living));
        Assert.NotNull(level.Nav.FindPath(Hall, Living, throughClosedDoors: true));
        level.Doors.Single(d => d.Spec.Id == "living").Toggle();
        level.Update(1f);
        Assert.NotNull(level.Nav.FindPath(Hall, Living));
    }

    [Fact]
    public void Npcs_never_leave_the_apartment()
    {
        var level = new Level(openDoors: true);
        Assert.Null(level.Nav.FindPath(Hall, Landing, throughClosedDoors: true));
        for (int j = 0; j < level.Nav.Height; j++)
            for (int i = 0; i < level.Nav.Width; i++)
                if (level.Nav.IsFree(i, j))
                {
                    var c = level.Nav.CellCenter(i, j);
                    Assert.NotEqual(Zone.Stairwell, FloorPlan.RoomAt(c.X, c.Y)?.Zone);
                }
    }

    [Fact]
    public void Furniture_is_walked_around()
    {
        var level = new Level(openDoors: true);
        var sofa = FloorPlan.R(3.9f, 3.0f, 5.6f, 3.9f);
        level.Nav.AddObstacle(sofa);
        var path = level.Nav.FindPath(FloorPlan.P(4.6f, 2.4f), FloorPlan.P(4.6f, 5.2f))!;
        Assert.NotNull(path);
        for (int k = 0; k + 1 < path.Count; k++)
            for (float t = 0; t <= 1f; t += 0.02f)
                Assert.False(sofa.Contains(Vector2.Lerp(path[k], path[k + 1], t)));
    }
}
