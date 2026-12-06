using Apartment.Actors;
using Apartment.World;
using Microsoft.Xna.Framework;

namespace Apartment.Tests;

/// <summary>Where the player can and cannot go, found by flooding the walk map from the spawn point.</summary>
public class WalkingTests
{
    private const float Step = 0.05f;

    /// <summary>Every spot reachable from the spawn, as (x, z, floor height).</summary>
    private static List<(Vector2 p, float y)> Reachable(Level level)
    {
        var seen = new HashSet<(int, int, int)>();
        var result = new List<(Vector2, float)>();
        var queue = new Queue<(Vector2 p, float y)>();
        queue.Enqueue((FloorPlan.Spawn, 0f));
        seen.Add(Key(FloorPlan.Spawn, 0f));
        while (queue.Count > 0)
        {
            var (p, y) = queue.Dequeue();
            result.Add((p, y));
            foreach (var d in new[] { new Vector2(Step, 0), new Vector2(-Step, 0), new Vector2(0, Step), new Vector2(0, -Step) })
            {
                var q = p + d;
                if (!level.Walk.CanStand(q, y, Player.Radius)) continue;
                float qy = level.Walk.HeightAt(q.X, q.Y, y)!.Value;
                if (seen.Add(Key(q, qy))) queue.Enqueue((q, qy));
            }
        }
        return result;
    }

    private static (int, int, int) Key(Vector2 p, float y) =>
        ((int)MathF.Round(p.X / Step), (int)MathF.Round(p.Y / Step), (int)MathF.Round(y / 0.5f));

    [Fact]
    public void With_doors_open_every_room_and_both_half_landings_can_be_reached()
    {
        var reach = Reachable(new Level(openDoors: true));
        foreach (var room in FloorPlan.Rooms)
            Assert.True(reach.Any(s => room.Contains(s.p.X, s.p.Y)), $"cannot reach {room.Name}");
        Assert.Contains(reach, s => MathF.Abs(s.y - FloorPlan.HalfLanding) < 0.01f && FloorPlan.HalfLandingArea.Contains(s.p));
        Assert.Contains(reach, s => MathF.Abs(s.y + FloorPlan.HalfLanding) < 0.01f && FloorPlan.HalfLandingArea.Contains(s.p));
    }

    [Fact]
    public void Other_floors_are_out_of_bounds()
    {
        var reach = Reachable(new Level(openDoors: true));
        Assert.All(reach, s => Assert.InRange(s.y, -FloorPlan.HalfLanding - 0.01f, FloorPlan.HalfLanding + 0.01f));
    }

    [Fact]
    public void Closed_doors_keep_you_in_the_hall()
    {
        var reach = Reachable(new Level(openDoors: false));
        Assert.All(reach, s => Assert.Equal("hall", FloorPlan.RoomAt(s.p.X, s.p.Y)?.Id ?? "hall"));
    }

    [Fact]
    public void Neighbours_doors_and_the_lift_never_open()
    {
        var level = new Level(openDoors: true);
        foreach (var d in level.Doors.Where(d => d.Spec.Locked))
        {
            d.Toggle();
            d.Update(1f);
            Assert.Equal(0f, d.Openness);
            Assert.True(d.Blocking);
        }
    }

    [Fact]
    public void Player_walks_from_the_hall_through_the_open_door_into_the_living_room()
    {
        var level = new Level(openDoors: true);
        var player = new Player(FloorPlan.Spawn, 0f, FloorPlan.SpawnYaw);
        Vector2[] route = { FloorPlan.P(2.4f, 3.5f), FloorPlan.P(3.6f, 3.5f), FloorPlan.P(4.6f, 4.0f) };
        foreach (var target in route)
            for (int i = 0; i < 600 && Vector2.Distance(player.Position, target) > 0.05f; i++)
                player.Update(Vector2.Normalize(target - player.Position), 1f / 60f, level.Walk);
        Assert.Equal("living", FloorPlan.RoomAt(player.Position.X, player.Position.Y)?.Id);
    }

    [Fact]
    public void Player_walks_down_to_the_lift()
    {
        var level = new Level(openDoors: true);
        var player = new Player(FloorPlan.Spawn, 0f, FloorPlan.SpawnYaw);
        Vector2[] route = { FloorPlan.P(1.0f, 5.8f), FloorPlan.P(1.0f, 7.0f), FloorPlan.P(0.3f, 7.6f), FloorPlan.P(0.3f, 10.8f), FloorPlan.P(0.8f, 11.1f) };
        foreach (var target in route)
            for (int i = 0; i < 900 && Vector2.Distance(player.Position, target) > 0.05f; i++)
                player.Update(Vector2.Normalize(target - player.Position), 1f / 60f, level.Walk);
        Assert.Equal(-FloorPlan.HalfLanding, player.Y, 0.01f);
        Assert.Equal(DoorKind.Lift, Interaction.Find(level.Doors, player)?.Spec.Kind);
    }

    [Fact]
    public void Interact_finds_the_door_in_front()
    {
        var level = new Level();
        var player = new Player(FloorPlan.P(2.3f, 3.3f), 0f, MathF.PI); // in the hall, facing the kitchen door
        Assert.Equal("kitchen", Interaction.Find(level.Doors, player)?.Spec.Id);
    }
}
