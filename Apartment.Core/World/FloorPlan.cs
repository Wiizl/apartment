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
/// layout; the level, the walk map, the NPC grid and the tests all read it.
///
/// Measurements below are written in plan meters: 145 plan pixels = 1 plan meter. That scale makes every printed area
/// come out right (kitchen 7.4, bathroom 2.9, toilet 1.4, hall 6.4, living room 13 m²), so room proportions are the plan's
/// own. The game world is the plan stretched by <see cref="Scale"/> across (X and Z) and by <see cref="HeightScale"/> up
/// (Y): the floors are drawn roomy and low, against a small player. Every horizontal number goes through <see cref="R"/>,
/// <see cref="P"/> or <c>* Scale</c>, and every height through <c>* HeightScale</c>.
/// Origin: the inside corner of the kitchen's outer walls (plan pixel 672, 52). X runs east (right on the plan),
/// Z south (down the plan), Y up; floor 6 is Y = 0.
///
/// The stairwell is a U-shaped stair, the same on every floor: from a floor landing one flight climbs to the half-landing
/// above (where the lift stops; lifts in these buildings stop between floors) and the other climbs from there to the next
/// floor. It is generated per floor: <see cref="StairsFromFloor"/>..<see cref="StairsToFloor"/> are built, and the player
/// may walk between <see cref="WalkMinY"/> and <see cref="WalkMaxY"/>. Widen those to open floors 1 to 9.
/// </summary>
public static class FloorPlan
{
    /// <summary>World meters per plan meter, across (X and Z).</summary>
    public const float Scale = 1.44f;
    /// <summary>World meters per plan meter, up (Y).</summary>
    public const float HeightScale = 0.96f;
    public const float PixelsPerMeter = 145f / Scale; // plan pixels per world meter

    public const float WallHeight = 2.55f * HeightScale;   // ceiling height
    public const float StoreyHeight = 2.8f * HeightScale;  // floor to floor
    public const float DoorHeight = 2.05f * HeightScale;
    public const float SillHeight = 0.85f * HeightScale, WindowTop = 2.2f * HeightScale;
    public const float HalfLanding = StoreyHeight / 2f; // half-landings sit this far above each floor
    public const int TreadsPerFlight = 11; // 12 risers of 11 cm, treads 33 cm deep

    // ---- Floors and stairs to build -------------------------------------------------------------

    public const int LowestFloor = 1, TopFloor = 9;
    /// <summary>The floor the apartment is on (Y = 0).</summary>
    public const int HomeFloor = 6;
    /// <summary>Floors whose stairwell is built: the flights from each of these floors up to the next, and their landings.</summary>
    public const int StairsFromFloor = 5, StairsToFloor = 7;
    /// <summary>Heights the player may reach on the stairs: from the lift's half-landing below floor 6 to the one above.</summary>
    public const float WalkMinY = -HalfLanding, WalkMaxY = HalfLanding;

    public static float FloorY(int floor) => (floor - HomeFloor) * StoreyHeight;
    public static float StairwellBottom => FloorY(StairsFromFloor) - 0.1f * HeightScale;
    public static float StairwellTop => FloorY(StairsToFloor) + WallHeight;
    /// <summary>The yard: five storeys and a plinth below floor 6.</summary>
    public const float GroundY = -(HomeFloor - LowestFloor) * StoreyHeight - 0.9f * HeightScale;

    public static bool Walkable(float y0, float y1) => MathF.Min(y0, y1) >= WalkMinY - 0.01f && MathF.Max(y0, y1) <= WalkMaxY + 0.01f;

    // ---- Units -------------------------------------------------------------------------------

    /// <summary>A rectangle given in plan meters, in world meters.</summary>
    public static Rect R(float x0, float z0, float x1, float z1) => new(x0 * Scale, z0 * Scale, x1 * Scale, z1 * Scale);
    /// <summary>A point given in plan meters, in world meters.</summary>
    public static Vector2 P(float x, float z) => new(x * Scale, z * Scale);

    /// <summary>Converts plan pixels to world meters (for checking against docs/plan.png).</summary>
    public static Vector2 FromPixels(float px, float py) => new((px - 672f) / PixelsPerMeter, (py - 52f) / PixelsPerMeter);

    // ---- Styles ------------------------------------------------------------------------------

    private static readonly Color Wallpaper = new(230, 214, 170), HallPaper = new(206, 182, 140), LivingPaper = new(200, 206, 168);
    private static readonly Color Tiles = new(168, 204, 214), Paint = new(236, 236, 228);
    public static readonly Color StairGreen = new(86, 134, 108), Whitewash = new(222, 222, 212);
    public static readonly Color Facade = new(204, 198, 186);

    public static readonly RoomStyle KitchenStyle = new(new(206, 190, 158), new(150, 118, 92), FloorPattern.Checker, 0.3f * Scale, Wallpaper, Wallpaper, 0f);
    public static readonly RoomStyle BathStyle = new(new(218, 218, 212), new(184, 190, 196), FloorPattern.Checker, 0.15f * Scale, Tiles, Paint, 1.6f * HeightScale);
    public static readonly RoomStyle ToiletStyle = new(new(218, 218, 212), new(184, 190, 196), FloorPattern.Checker, 0.15f * Scale, Tiles, Paint, 1.2f * HeightScale);
    public static readonly RoomStyle HallStyle = new(new(166, 106, 70), new(154, 97, 63), FloorPattern.Planks, 0.2f * Scale, HallPaper, HallPaper, 0f);
    public static readonly RoomStyle LivingStyle = new(new(182, 130, 80), new(164, 114, 68), FloorPattern.Planks, 0.12f * Scale, LivingPaper, LivingPaper, 0f);
    public static readonly RoomStyle BalconyStyle = new(new(166, 162, 154), new(166, 162, 154), FloorPattern.Plain, 1f, Facade, Facade, 0f);
    /// <summary>Painted green to about shoulder height, whitewashed above (the dado line is a world height here).</summary>
    public static readonly RoomStyle StairStyle = new(new(152, 128, 110), new(128, 108, 94), FloorPattern.Checker, 0.25f * Scale, StairGreen, Whitewash, 1.3f * HeightScale);

    // ---- Rooms -------------------------------------------------------------------------------

    public static readonly Room Kitchen = new("kitchen", "Kitchen", Zone.Apartment, 0f, KitchenStyle, 7.4f,
        R(0f, 0f, 3.01f, 2.22f), R(1.76f, 2.22f, 3.01f, 2.80f));
    public static readonly Room Bathroom = new("bathroom", "Bathroom", Zone.Apartment, 0f, BathStyle, 2.9f,
        R(0f, 2.30f, 1.66f, 4.05f));
    public static readonly Room Toilet = new("toilet", "Toilet", Zone.Apartment, 0f, ToiletStyle, 1.4f,
        R(0f, 4.13f, 1.66f, 4.94f));
    public static readonly Room Hall = new("hall", "Hall", Zone.Apartment, 0f, HallStyle, 6.4f,
        R(1.76f, 2.88f, 3.01f, 6.25f), R(0f, 5.02f, 1.76f, 6.25f));
    public static readonly Room Living = new("living", "Living room", Zone.Apartment, 0f, LivingStyle, 13f,
        R(3.15f, 1.91f, 6.16f, 6.25f));
    public static readonly Room Balcony = new("balcony", "Balcony", Zone.Outdoors, 0f, BalconyStyle, 3.4f,
        R(3.33f, 0.50f, 6.25f, 1.61f));
    /// <summary>Floor landing, both flights and the half-landings: one space for the camera, on every floor.</summary>
    public static readonly Room Stairwell = new("stairwell", "Stairwell", Zone.Stairwell, 0f, StairStyle, 0f,
        R(-2.83f, 6.47f, 1.54f, 7.40f), R(-1.98f, 7.40f, 1.06f, 10.33f), R(-1.98f, 10.33f, 1.23f, 12.02f));

    public static readonly Room[] Rooms = { Kitchen, Bathroom, Toilet, Hall, Living, Balcony, Stairwell };

    public static Room? RoomAt(float x, float z) => Rooms.FirstOrDefault(r => r.Contains(x, z));

    /// <summary>Areas each storey repeats: the apartment's footprint (outer walls included) and the balcony's open front.</summary>
    public static readonly Rect ApartmentBox = R(-0.25f, -0.25f, 6.41f, 6.47f);
    public static readonly Rect StairwellBox = R(-2.98f, 6.25f, 1.71f, 12.30f);

    // ---- Stairs ------------------------------------------------------------------------------

    private static readonly float FlightStart = 7.85f * Scale, FlightEnd = 10.33f * Scale;
    public static readonly Rect LeftFlight = R(-1.98f, 7.85f, -0.63f, 10.33f);
    public static readonly Rect RightFlight = R(-0.41f, 7.85f, 1.06f, 10.33f);
    /// <summary>A floor landing (two parts), and a half-landing (the lift stops there).</summary>
    public static readonly Rect LandingNorth = R(-2.83f, 6.47f, 1.54f, 7.40f), LandingSouth = R(-1.98f, 7.40f, 1.06f, 7.85f);
    public static readonly Rect HalfLandingArea = R(-1.98f, 10.33f, 1.23f, 12.02f);

    /// <summary>Every flight built: from each floor, one up the west side to the half-landing, one on up the east side.</summary>
    public static readonly Flight[] Flights = Enumerable.Range(StairsFromFloor, StairsToFloor - StairsFromFloor).SelectMany(f =>
    {
        float y = FloorY(f);
        return new[]
        {
            new Flight(LeftFlight, y, y + HalfLanding, Walkable(y, y + HalfLanding), LeftFlight.X1),
            new Flight(RightFlight, y + StoreyHeight, y + HalfLanding, Walkable(y + HalfLanding, y + StoreyHeight), RightFlight.X0),
        };
    }).ToArray();

    /// <summary>Heights of the floor landings and half-landings built.</summary>
    public static IEnumerable<float> LandingHeights() =>
        Enumerable.Range(StairsFromFloor, StairsToFloor - StairsFromFloor + 1).Select(FloorY);
    public static IEnumerable<float> HalfLandingHeights() =>
        Enumerable.Range(StairsFromFloor, StairsToFloor - StairsFromFloor).Select(f => FloorY(f) + HalfLanding);

    // ---- Doors -------------------------------------------------------------------------------

    private static DoorSpec D(string id, string name, DoorKind kind, Vector2 hinge, Vector2 closed, Vector2 open, float width, float floorY, float height, Rect threshold) =>
        new(id, name, kind, hinge, closed, open, width * Scale, floorY, height, threshold);

    /// <summary>The locked doors on a landing of another storey (the flat above ours, and the neighbours).</summary>
    private static IEnumerable<DoorSpec> LandingDoors(int floor, bool includeOurs)
    {
        float y = FloorY(floor);
        string f = floor == HomeFloor ? "" : $"-{floor}";
        if (includeOurs)
            yield return D("flat" + f, "Neighbour's door", DoorKind.Neighbor, P(1.43f, 6.36f), -Vector2.UnitX, Vector2.UnitY, 0.86f, y, DoorHeight, R(0.57f, 6.25f, 1.43f, 6.47f));
        yield return D("flat-nw" + f, "Neighbour's door", DoorKind.Neighbor, P(-1.65f, 6.36f), -Vector2.UnitX, Vector2.UnitY, 0.88f, y, DoorHeight, R(-2.53f, 6.25f, -1.65f, 6.47f));
        yield return D("flat-w" + f, "Neighbour's door", DoorKind.Neighbor, P(-2.905f, 7.30f), -Vector2.UnitY, Vector2.UnitX, 0.75f, y, DoorHeight, R(-2.98f, 6.55f, -2.83f, 7.30f));
        yield return D("flat-e" + f, "Neighbour's door", DoorKind.Neighbor, P(1.625f, 7.30f), -Vector2.UnitY, -Vector2.UnitX, 0.75f, y, DoorHeight, R(1.54f, 6.55f, 1.71f, 7.30f));
    }

    /// <summary>Floors with landing doors built: those with a landing at or above floor 6 (below it the landing walls are solid scenery).</summary>
    private static IEnumerable<int> DoorFloors() => Enumerable.Range(HomeFloor, StairsToFloor - HomeFloor + 1);

    public static readonly DoorSpec[] Doors = new[]
    {
        // Apartment entrance: padded leatherette, opens out onto the landing.
        D("entrance", "Front door", DoorKind.Entrance, P(1.43f, 6.36f), -Vector2.UnitX, Vector2.UnitY, 0.86f, 0f, DoorHeight, R(0.57f, 6.25f, 1.43f, 6.47f)),
        D("kitchen", "Kitchen door", DoorKind.Glazed, P(2.68f, 2.84f), -Vector2.UnitX, -Vector2.UnitY, 0.79f, 0f, DoorHeight, R(1.89f, 2.80f, 2.68f, 2.88f)),
        // Bathroom and toilet doors open out into the hall, as they did in these flats.
        D("bathroom", "Bathroom door", DoorKind.Interior, P(1.71f, 3.41f), Vector2.UnitY, Vector2.UnitX, 0.62f, 0f, 2.0f * HeightScale, R(1.66f, 3.41f, 1.76f, 4.03f)),
        D("toilet", "Toilet door", DoorKind.Interior, P(1.71f, 4.83f), -Vector2.UnitY, Vector2.UnitX, 0.62f, 0f, 2.0f * HeightScale, R(1.66f, 4.21f, 1.76f, 4.83f)),
        D("living", "Living room door", DoorKind.Glazed, P(3.08f, 3.92f), -Vector2.UnitY, Vector2.UnitX, 0.81f, 0f, DoorHeight, R(3.01f, 3.11f, 3.15f, 3.92f)),
        D("balcony", "Balcony door", DoorKind.Glazed, P(3.84f, 1.76f), Vector2.UnitX, Vector2.UnitY, 0.70f, 0f, 2.1f * HeightScale, R(3.84f, 1.61f, 4.54f, 1.91f)),
        // The lift's outer door (hinged, as in older lifts) on the half-landing below floor 6.
        D("lift", "Lift", DoorKind.Lift, P(1.205f, 11.45f), -Vector2.UnitY, -Vector2.UnitX, 0.70f, FloorY(HomeFloor - 1) + HalfLanding, 2.0f * HeightScale, R(1.12f, 10.75f, 1.23f, 11.45f)),
    }.Concat(DoorFloors().SelectMany(f => LandingDoors(f, includeOurs: f != HomeFloor))).ToArray();

    // ---- Walls -------------------------------------------------------------------------------

    private static Opening DoorGap(float from, float to, float floorY = 0f, float height = DoorHeight) => new(from * Scale, to * Scale, floorY, floorY + height, OpeningKind.Door);
    private static Opening Window(float from, float to, float floorY = 0f) => new(from * Scale, to * Scale, floorY + SillHeight, floorY + WindowTop, OpeningKind.Window);

    /// <summary>
    /// The apartment's outer walls on one storey (<paramref name="floorY"/>), from <paramref name="bottom"/> up to that
    /// storey's ceiling. Floor 6 has them as built; floor 7 repeats them on top, so the building goes on up.
    /// </summary>
    private static IEnumerable<Wall> OuterWalls(float floorY, float bottom)
    {
        float top = floorY + WallHeight;
        yield return new Wall(R(-0.25f, -0.25f, 3.33f, 0f), bottom, top, Window(1.21f, 2.32f, floorY));                       // kitchen, north
        yield return new Wall(R(-0.25f, 0f, 0f, 6.47f), bottom, top);                                                       // west
        yield return new Wall(R(3.01f, -0.25f, 3.33f, 1.61f), bottom, top);                                                 // kitchen / balcony
        yield return new Wall(R(3.01f, 1.61f, 6.41f, 1.91f), bottom, top, DoorGap(3.84f, 4.54f, floorY, 2.1f * HeightScale), Window(4.66f, 5.76f, floorY)); // living / balcony
        yield return new Wall(R(6.16f, 1.61f, 6.41f, 6.47f), bottom, top);                                                  // living, east
        // South: the apartment's, and the landing's north wall with the neighbour's door.
        yield return new Wall(R(-2.98f, 6.25f, 6.41f, 6.47f), bottom, top, DoorGap(-2.53f, -1.65f, floorY), DoorGap(0.57f, 1.43f, floorY));
        // Balcony parapets.
        yield return new Wall(R(3.33f, 0.40f, 6.41f, 0.50f), floorY, floorY + 1.0f * HeightScale);
        yield return new Wall(R(6.25f, 0.50f, 6.41f, 1.61f), floorY, floorY + 1.0f * HeightScale);
    }

    /// <summary>Floor 6's walls, floor 7's outer walls on top, and the stairwell's walls over every built floor.</summary>
    public static readonly Wall[] Walls = OuterWalls(0f, 0f)
        .Concat(new[]
        {
            // Partitions.
            new Wall(R(3.01f, 1.91f, 3.15f, 6.25f), 0f, WallHeight, DoorGap(3.11f, 3.92f)),                      // hall / living
            new Wall(R(1.76f, 2.80f, 3.01f, 2.88f), 0f, WallHeight, DoorGap(1.89f, 2.68f)),                      // kitchen / hall
            new Wall(R(0f, 2.22f, 1.76f, 2.30f), 0f, WallHeight),                                                // kitchen / bathroom
            new Wall(R(1.66f, 2.30f, 1.76f, 5.02f), 0f, WallHeight, DoorGap(3.41f, 4.03f, 0f, 2.0f * HeightScale), DoorGap(4.21f, 4.83f, 0f, 2.0f * HeightScale)), // bathroom, toilet / hall
            new Wall(R(0f, 4.05f, 1.66f, 4.13f), 0f, WallHeight),                                                // bathroom / toilet
            new Wall(R(0f, 4.94f, 1.66f, 5.02f), 0f, WallHeight),                                                // toilet / hall
        })
        .Concat(Enumerable.Range(HomeFloor + 1, StairsToFloor - HomeFloor).SelectMany(f => OuterWalls(FloorY(f), FloorY(f - 1) + WallHeight)))
        .Concat(StairwellWalls())
        .ToArray();

    private static IEnumerable<Wall> StairwellWalls()
    {
        float b = StairwellBottom, t = StairwellTop;
        var doorFloors = DoorFloors().Select(FloorY).ToArray();
        yield return new Wall(R(-2.98f, 6.47f, -2.83f, 7.40f), b, t, doorFloors.Select(y => DoorGap(6.55f, 7.30f, y)).ToArray()); // landing, west (neighbours)
        yield return new Wall(R(1.54f, 6.47f, 1.71f, 7.40f), b, t, doorFloors.Select(y => DoorGap(6.55f, 7.30f, y)).ToArray());   // landing, east (neighbours)
        yield return new Wall(R(-2.98f, 7.40f, -1.98f, 7.98f), b, t);                                       // pier, west
        yield return new Wall(R(1.06f, 7.40f, 1.71f, 7.98f), b, t);                                         // pier, east
        yield return new Wall(R(-2.18f, 7.98f, -1.98f, 12.30f), b, t);                                      // stairs, west
        yield return new Wall(R(1.06f, 7.98f, 1.23f, 10.33f), b, t);                                        // stairs, east
        // South, with two windows at every half-landing.
        yield return new Wall(R(-2.18f, 12.02f, 1.23f, 12.30f), b, t,
            HalfLandingHeights().SelectMany(y => new[] { Window(-1.84f, -0.77f, y), Window(-0.28f, 0.71f, y) }).ToArray());
    }

    /// <summary>The lift shaft, a solid block with the lift door on its west face.</summary>
    public static readonly Rect LiftShaft = R(1.23f, 10.0f, 3.10f, 12.30f);

    // ---- Walking ------------------------------------------------------------------------------

    /// <summary>Every floor the player can stand on: rooms, door thresholds, and the landings and flights in walking range.</summary>
    public static IEnumerable<Surface> Surfaces()
    {
        foreach (var room in Rooms)
        {
            if (room == Stairwell) continue;
            foreach (var a in room.Areas) yield return new Surface(a, room.FloorY, room.FloorY);
        }
        foreach (var d in Doors)
            if (!d.Locked) yield return new Surface(d.Threshold, d.FloorY, d.FloorY);
        foreach (float y in LandingHeights().Where(y => Walkable(y, y)))
        {
            yield return new Surface(LandingNorth, y, y);
            yield return new Surface(LandingSouth, y, y);
        }
        foreach (var f in Flights)
            if (f.Walkable) yield return new Surface(f.Area, f.YAtZ0, f.YAtZ1);
        foreach (float y in HalfLandingHeights().Where(y => Walkable(y, y)))
            yield return new Surface(HalfLandingArea, y, y);
    }

    /// <summary>Where a new game starts: in the hall, facing the kitchen.</summary>
    public static readonly Vector2 Spawn = P(2.4f, 5.5f);
    public const float SpawnYaw = MathF.PI; // facing north

    /// <summary>A standing point in the middle of each named room (desktop --room).</summary>
    public static (Vector2 at, float y)? NamedSpot(string name) => name.ToLowerInvariant() switch
    {
        "kitchen" => (P(1.5f, 1.2f), 0f),
        "bathroom" => (P(0.8f, 3.2f), 0f),
        "toilet" => (P(0.8f, 4.5f), 0f),
        "hall" => (Spawn, 0f),
        "living" => (P(4.6f, 4.0f), 0f),
        "balcony" => (P(4.8f, 1.05f), 0f),
        "landing" => (P(0.3f, 7.0f), 0f),
        "midlanding" => (P(0.2f, 11.2f), -HalfLanding),
        "upperlanding" => (P(-1.3f, 11.2f), HalfLanding),
        _ => null,
    };
}
