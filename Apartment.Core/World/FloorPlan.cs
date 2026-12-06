using Microsoft.Xna.Framework;

namespace Apartment.World;

public enum Zone { Apartment, Stairwell, Outdoors }
public enum FloorPattern { Plain, Checker, Planks }
public enum OpeningKind { Door, Window }
public enum DoorKind { Interior, Glazed, Entrance, Neighbor, Lift }

/// <summary>How a room looks: floor color and pattern, wall color below and above the dado line (0 = one color).</summary>
public sealed record RoomStyle(Color Floor, Color Floor2, FloorPattern Pattern, float PatternSize, Color WallLower, Color WallUpper, float DadoHeight);

/// <summary>A room (or the stairwell) as one or more rectangles of floor. <see cref="PlanArea"/> is the area printed on docs/plan.png.</summary>
public sealed record Room(string Id, string Name, Zone Zone, float FloorY, RoomStyle Style, float PlanArea, params Rect[] Areas)
{
    public bool Contains(float x, float z) => Areas.Any(a => a.Contains(x, z));
    public float Area => Areas.Sum(a => a.Area);
}

/// <summary>A hole in a wall: along the wall from <see cref="From"/> to <see cref="To"/>, and from <see cref="Bottom"/> to <see cref="Top"/> in world height.</summary>
public readonly record struct Opening(float From, float To, float Bottom, float Top, OpeningKind Kind);

/// <summary>A straight wall: a box over <see cref="Area"/> from <see cref="Bottom"/> to <see cref="Top"/>, with openings along its long side.</summary>
public sealed record Wall(Rect Area, float Bottom, float Top, params Opening[] Openings)
{
    public bool AlongX => Area.Width >= Area.Depth;
}

/// <summary>Floor the player can walk on: flat, or a ramp (stairs) whose height goes from <see cref="YAtZ0"/> to <see cref="YAtZ1"/> along Z.</summary>
public sealed record Surface(Rect Area, float YAtZ0, float YAtZ1)
{
    public float HeightAt(float z) => MathHelper.Lerp(YAtZ0, YAtZ1, Math.Clamp((z - Area.Z0) / Area.Depth, 0f, 1f));
}

/// <summary>
/// A flight of stairs over <see cref="Area"/>, climbing along Z from <see cref="YAtZ0"/> to <see cref="YAtZ1"/>.
/// Only walkable flights get a <see cref="Surface"/>; the others are scenery (the way on to the 5th and 7th floors).
/// </summary>
public sealed record Flight(Rect Area, float YAtZ0, float YAtZ1, bool Walkable, float RailX);

/// <summary>
/// A door leaf hinged at <see cref="Hinge"/>. Closed it points along <see cref="Closed"/> for <see cref="Width"/>;
/// open it points along <see cref="Open"/>. <see cref="Threshold"/> is the gap in the wall it closes.
/// </summary>
public sealed record DoorSpec(string Id, string Name, DoorKind Kind, Vector2 Hinge, Vector2 Closed, Vector2 Open, float Width, float FloorY, float Height, Rect Threshold)
{
    public bool Locked => Kind is DoorKind.Neighbor or DoorKind.Lift;
}

/// <summary>
/// The 6th floor of a 9-floor Soviet panel building, measured off docs/plan.png. This is the one place that holds the
/// layout; the level, the walk map and the tests all read it.
///
/// Scale: 145 plan pixels = 1 m. That scale makes every printed area come out right (kitchen 7.4, bathroom 2.9, toilet 1.4,
/// hall 6.4, living room 13 m²), so room proportions are the plan's own. Origin: the inside corner of the kitchen's
/// outer walls (plan pixel 672, 52). X runs east (right on the plan), Z south (down the plan), Y up; floor 6 is Y = 0.
///
/// The stairwell is a U-shaped stair: from the floor landing one flight climbs to the upper half-landing (towards the
/// 7th floor) and the other goes down to the lower half-landing, where the lift stops (lifts in these buildings stop
/// between floors).
/// </summary>
public static class FloorPlan
{
    public const float PixelsPerMeter = 145f;
    public const float WallHeight = 2.55f;   // ceiling height of the apartment
    public const float StoreyHeight = 2.8f;  // floor to floor
    public const float DoorHeight = 2.05f;
    public const float SillHeight = 0.85f, WindowTop = 2.2f;
    public const float HalfLanding = StoreyHeight / 2f; // 1.4 m: half-landings sit this far above and below floor 6
    public const float StairwellBottom = -StoreyHeight - 0.1f, StairwellTop = 4.4f;
    /// <summary>The yard: five storeys and a plinth below floor 6.</summary>
    public const float GroundY = -5 * StoreyHeight - 0.9f;
    public const int TreadsPerFlight = 8; // 9 risers of 0.156 m, treads 0.31 m deep

    /// <summary>Converts plan pixels to meters (for checking against docs/plan.png).</summary>
    public static Vector2 FromPixels(float px, float py) => new((px - 672f) / PixelsPerMeter, (py - 52f) / PixelsPerMeter);

    // ---- Styles ------------------------------------------------------------------------------

    private static readonly Color Wallpaper = new(230, 214, 170), HallPaper = new(206, 182, 140), LivingPaper = new(200, 206, 168);
    private static readonly Color Tiles = new(168, 204, 214), Paint = new(236, 236, 228);
    public static readonly Color StairGreen = new(86, 134, 108), Whitewash = new(222, 222, 212);
    public static readonly Color Facade = new(204, 198, 186);

    public static readonly RoomStyle KitchenStyle = new(new(206, 190, 158), new(150, 118, 92), FloorPattern.Checker, 0.3f, Wallpaper, Wallpaper, 0f);
    public static readonly RoomStyle BathStyle = new(new(218, 218, 212), new(184, 190, 196), FloorPattern.Checker, 0.15f, Tiles, Paint, 1.6f);
    public static readonly RoomStyle ToiletStyle = new(new(218, 218, 212), new(184, 190, 196), FloorPattern.Checker, 0.15f, Tiles, Paint, 1.2f);
    public static readonly RoomStyle HallStyle = new(new(166, 106, 70), new(154, 97, 63), FloorPattern.Planks, 0.2f, HallPaper, HallPaper, 0f);
    public static readonly RoomStyle LivingStyle = new(new(182, 130, 80), new(164, 114, 68), FloorPattern.Planks, 0.12f, LivingPaper, LivingPaper, 0f);
    public static readonly RoomStyle BalconyStyle = new(new(166, 162, 154), new(166, 162, 154), FloorPattern.Plain, 1f, Facade, Facade, 0f);
    /// <summary>Painted green to about shoulder height on floor 6, whitewashed above (the dado line is a world height here).</summary>
    public static readonly RoomStyle StairStyle = new(new(152, 128, 110), new(128, 108, 94), FloorPattern.Checker, 0.25f, StairGreen, Whitewash, 1.3f);

    // ---- Rooms -------------------------------------------------------------------------------

    public static readonly Room Kitchen = new("kitchen", "Kitchen", Zone.Apartment, 0f, KitchenStyle, 7.4f,
        new Rect(0f, 0f, 3.01f, 2.22f), new Rect(1.76f, 2.22f, 3.01f, 2.80f));
    public static readonly Room Bathroom = new("bathroom", "Bathroom", Zone.Apartment, 0f, BathStyle, 2.9f,
        new Rect(0f, 2.30f, 1.66f, 4.05f));
    public static readonly Room Toilet = new("toilet", "Toilet", Zone.Apartment, 0f, ToiletStyle, 1.4f,
        new Rect(0f, 4.13f, 1.66f, 4.94f));
    public static readonly Room Hall = new("hall", "Hall", Zone.Apartment, 0f, HallStyle, 6.4f,
        new Rect(1.76f, 2.88f, 3.01f, 6.25f), new Rect(0f, 5.02f, 1.76f, 6.25f));
    public static readonly Room Living = new("living", "Living room", Zone.Apartment, 0f, LivingStyle, 13f,
        new Rect(3.15f, 1.91f, 6.16f, 6.25f));
    public static readonly Room Balcony = new("balcony", "Balcony", Zone.Outdoors, 0f, BalconyStyle, 3.4f,
        new Rect(3.33f, 0.50f, 6.25f, 1.61f));
    /// <summary>Floor landing, both flights and the half-landings: one space for the camera.</summary>
    public static readonly Room Stairwell = new("stairwell", "Stairwell", Zone.Stairwell, 0f, StairStyle, 0f,
        new Rect(-2.83f, 6.47f, 1.54f, 7.40f), new Rect(-1.98f, 7.40f, 1.06f, 10.33f), new Rect(-1.98f, 10.33f, 1.23f, 12.02f));

    public static readonly Room[] Rooms = { Kitchen, Bathroom, Toilet, Hall, Living, Balcony, Stairwell };

    public static Room? RoomAt(float x, float z) => Rooms.FirstOrDefault(r => r.Contains(x, z));

    // ---- Stairs ------------------------------------------------------------------------------

    private const float FlightStart = 7.85f, FlightEnd = 10.33f;
    private static readonly Rect LeftFlight = new(-1.98f, FlightStart, -0.63f, FlightEnd);
    private static readonly Rect RightFlight = new(-0.41f, FlightStart, 1.06f, FlightEnd);

    public static readonly Flight[] Flights =
    {
        new(LeftFlight, 0f, HalfLanding, Walkable: true, RailX: LeftFlight.X1),                                 // up, towards floor 7
        new(RightFlight, 0f, -HalfLanding, Walkable: true, RailX: RightFlight.X0),                              // down to the lift
        new(RightFlight, StoreyHeight, HalfLanding, Walkable: false, RailX: RightFlight.X0),                    // on up to floor 7
        new(LeftFlight, -StoreyHeight, -HalfLanding, Walkable: false, RailX: LeftFlight.X1),                    // on down to floor 5
    };

    /// <summary>Floor landing (floor 6) and the two half-landings.</summary>
    public static readonly Rect LandingNorth = new(-2.83f, 6.47f, 1.54f, 7.40f), LandingSouth = new(-1.98f, 7.40f, 1.06f, FlightStart);
    public static readonly Rect UpperHalfLanding = new(-1.98f, FlightEnd, 1.06f, 12.02f);
    public static readonly Rect LowerHalfLanding = new(-1.98f, FlightEnd, 1.23f, 12.02f);

    // ---- Doors -------------------------------------------------------------------------------

    public static readonly DoorSpec[] Doors =
    {
        // Apartment entrance: padded leatherette, opens out onto the landing.
        new("entrance", "Front door", DoorKind.Entrance, new(1.43f, 6.36f), -Vector2.UnitX, Vector2.UnitY, 0.86f, 0f, DoorHeight, new Rect(0.57f, 6.25f, 1.43f, 6.47f)),
        new("kitchen", "Kitchen door", DoorKind.Glazed, new(2.68f, 2.84f), -Vector2.UnitX, -Vector2.UnitY, 0.79f, 0f, DoorHeight, new Rect(1.89f, 2.80f, 2.68f, 2.88f)),
        // Bathroom and toilet doors open out into the hall, as they did in these flats.
        new("bathroom", "Bathroom door", DoorKind.Interior, new(1.71f, 3.41f), Vector2.UnitY, Vector2.UnitX, 0.62f, 0f, DoorHeight - 0.05f, new Rect(1.66f, 3.41f, 1.76f, 4.03f)),
        new("toilet", "Toilet door", DoorKind.Interior, new(1.71f, 4.83f), -Vector2.UnitY, Vector2.UnitX, 0.62f, 0f, DoorHeight - 0.05f, new Rect(1.66f, 4.21f, 1.76f, 4.83f)),
        new("living", "Living room door", DoorKind.Glazed, new(3.08f, 3.11f), Vector2.UnitY, Vector2.UnitX, 0.81f, 0f, DoorHeight, new Rect(3.01f, 3.11f, 3.15f, 3.92f)),
        new("balcony", "Balcony door", DoorKind.Glazed, new(3.84f, 1.76f), Vector2.UnitX, Vector2.UnitY, 0.70f, 0f, 2.1f, new Rect(3.84f, 1.61f, 4.54f, 1.91f)),
        // The neighbours' doors: locked.
        new("flat-nw", "Neighbour's door", DoorKind.Neighbor, new(-1.65f, 6.36f), -Vector2.UnitX, Vector2.UnitY, 0.88f, 0f, DoorHeight, new Rect(-2.53f, 6.25f, -1.65f, 6.47f)),
        new("flat-w", "Neighbour's door", DoorKind.Neighbor, new(-2.905f, 7.30f), -Vector2.UnitY, Vector2.UnitX, 0.75f, 0f, DoorHeight, new Rect(-2.98f, 6.55f, -2.83f, 7.30f)),
        new("flat-e", "Neighbour's door", DoorKind.Neighbor, new(1.625f, 7.30f), -Vector2.UnitY, -Vector2.UnitX, 0.75f, 0f, DoorHeight, new Rect(1.54f, 6.55f, 1.71f, 7.30f)),
        // The lift's outer door (hinged, as in older lifts) on the lower half-landing.
        new("lift", "Lift", DoorKind.Lift, new(1.205f, 11.45f), -Vector2.UnitY, -Vector2.UnitX, 0.70f, -HalfLanding, 2.0f, new Rect(1.12f, 10.75f, 1.23f, 11.45f)),
    };

    // ---- Walls -------------------------------------------------------------------------------

    private static Opening DoorGap(float from, float to, float floorY = 0f, float height = DoorHeight) => new(from, to, floorY, floorY + height, OpeningKind.Door);
    private static Opening Window(float from, float to, float floorY = 0f) => new(from, to, floorY + SillHeight, floorY + WindowTop, OpeningKind.Window);

    /// <summary>Apartment walls (floor 6 only) and stairwell walls (from the 5th floor landing up past the upper half-landing).</summary>
    public static readonly Wall[] Walls =
    {
        // Outer walls of the apartment.
        new(new Rect(-0.25f, -0.25f, 3.33f, 0f), 0f, WallHeight, Window(1.21f, 2.32f)),                         // kitchen, north
        new(new Rect(-0.25f, 0f, 0f, 6.47f), 0f, WallHeight),                                                   // west
        new(new Rect(3.01f, -0.25f, 3.33f, 1.61f), 0f, WallHeight),                                             // kitchen / balcony
        new(new Rect(3.01f, 1.61f, 6.41f, 1.91f), 0f, WallHeight, DoorGap(3.84f, 4.54f, height: 2.1f), Window(4.66f, 5.76f)), // living / balcony
        new(new Rect(6.16f, 1.61f, 6.41f, 6.47f), 0f, WallHeight),                                              // living, east
        // South wall: the apartment's, and the landing's north wall with the neighbour's door.
        new(new Rect(-2.98f, 6.25f, 6.41f, 6.47f), 0f, WallHeight, DoorGap(-2.53f, -1.65f), DoorGap(0.57f, 1.43f)),
        // Partitions.
        new(new Rect(3.01f, 1.91f, 3.15f, 6.25f), 0f, WallHeight, DoorGap(3.11f, 3.92f)),                       // hall / living
        new(new Rect(1.76f, 2.80f, 3.01f, 2.88f), 0f, WallHeight, DoorGap(1.89f, 2.68f)),                       // kitchen / hall
        new(new Rect(0f, 2.22f, 1.76f, 2.30f), 0f, WallHeight),                                                 // kitchen / bathroom
        new(new Rect(1.66f, 2.30f, 1.76f, 5.02f), 0f, WallHeight, DoorGap(3.41f, 4.03f, height: DoorHeight - 0.05f), DoorGap(4.21f, 4.83f, height: DoorHeight - 0.05f)), // bathroom, toilet / hall
        new(new Rect(0f, 4.05f, 1.66f, 4.13f), 0f, WallHeight),                                                 // bathroom / toilet
        new(new Rect(0f, 4.94f, 1.66f, 5.02f), 0f, WallHeight),                                                 // toilet / hall
        // Balcony parapets.
        new(new Rect(3.33f, 0.40f, 6.41f, 0.50f), 0f, 1.0f),
        new(new Rect(6.25f, 0.50f, 6.41f, 1.61f), 0f, 1.0f),
        // Stairwell.
        new(new Rect(-2.98f, 6.47f, -2.83f, 7.40f), StairwellBottom, StairwellTop, DoorGap(6.55f, 7.30f)),       // landing, west (neighbour)
        new(new Rect(1.54f, 6.47f, 1.71f, 7.40f), StairwellBottom, StairwellTop, DoorGap(6.55f, 7.30f)),         // landing, east (neighbour)
        new(new Rect(-2.98f, 7.40f, -1.98f, 7.98f), StairwellBottom, StairwellTop),                             // pier, west
        new(new Rect(1.06f, 7.40f, 1.71f, 7.98f), StairwellBottom, StairwellTop),                               // pier, east
        new(new Rect(-2.18f, 7.98f, -1.98f, 12.30f), StairwellBottom, StairwellTop),                            // stairs, west
        new(new Rect(1.06f, 7.98f, 1.23f, 10.33f), StairwellBottom, StairwellTop),                              // stairs, east
        new(new Rect(-2.18f, 12.02f, 1.23f, 12.30f), StairwellBottom, StairwellTop,                             // south, windows on both half-landings
            Window(-1.84f, -0.77f, -HalfLanding), Window(-0.28f, 0.71f, -HalfLanding),
            Window(-1.84f, -0.77f, HalfLanding), Window(-0.28f, 0.71f, HalfLanding)),
    };

    /// <summary>The lift shaft, a solid block with the lift door on its west face.</summary>
    public static readonly Rect LiftShaft = new(1.23f, 10.0f, 3.10f, 12.30f);

    // ---- Walking ------------------------------------------------------------------------------

    /// <summary>Every floor the player can stand on: rooms, door thresholds, landings and the two walkable flights.</summary>
    public static IEnumerable<Surface> Surfaces()
    {
        foreach (var room in Rooms)
        {
            if (room == Stairwell) continue;
            foreach (var a in room.Areas) yield return new Surface(a, room.FloorY, room.FloorY);
        }
        foreach (var d in Doors)
            if (!d.Locked) yield return new Surface(d.Threshold, d.FloorY, d.FloorY);
        yield return new Surface(LandingNorth, 0f, 0f);
        yield return new Surface(LandingSouth, 0f, 0f);
        foreach (var f in Flights)
            if (f.Walkable) yield return new Surface(f.Area, f.YAtZ0, f.YAtZ1);
        yield return new Surface(UpperHalfLanding, HalfLanding, HalfLanding);
        yield return new Surface(LowerHalfLanding, -HalfLanding, -HalfLanding);
    }

    /// <summary>Where a new game starts: in the hall, facing the kitchen.</summary>
    public static readonly Vector2 Spawn = new(2.4f, 5.5f);
    public const float SpawnYaw = MathF.PI; // facing north

    /// <summary>A standing point in the middle of each named room (desktop --room).</summary>
    public static (Vector2 at, float y)? NamedSpot(string name) => name.ToLowerInvariant() switch
    {
        "kitchen" => (new(1.5f, 1.2f), 0f),
        "bathroom" => (new(0.8f, 3.2f), 0f),
        "toilet" => (new(0.8f, 4.5f), 0f),
        "hall" => (Spawn, 0f),
        "living" => (new(4.6f, 4.0f), 0f),
        "balcony" => (new(4.8f, 1.05f), 0f),
        "landing" => (new(0.3f, 7.0f), 0f),
        "midlanding" => (new(0.2f, 11.2f), -HalfLanding),
        "upperlanding" => (new(-1.3f, 11.2f), HalfLanding),
        _ => null,
    };
}
