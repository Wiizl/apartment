using Apartment.Rendering;
using Microsoft.Xna.Framework;

namespace Apartment.World;

/// <summary>
/// Turns <see cref="FloorPlan"/> into placeholder 3D geometry made in code (floors, walls with door and window holes,
/// stairs with railings, the lift shaft, the rest of the building and the yard below). Real GLB models replace pieces later.
///
/// Geometry goes into visibility layers, keyed by the height it sits at, so the camera (which looks down from above)
/// is never blocked by a flight or landing over the player's head: see <see cref="Level.LayerAlpha"/>.
/// </summary>
public static class LevelBuilder
{
    /// <summary>Layer that is always drawn.</summary>
    public const float Always = -100f;
    public const float Floor6 = 0f;
    private const float S = FloorPlan.Scale, H = FloorPlan.HeightScale;
    /// <summary>Plan meters to world meters, for meshes built in plan meters.</summary>
    private static Matrix Scale3 => Matrix.CreateScale(S, H, S);

    private static readonly Color Cap = new(72, 64, 60), Jamb = new(226, 220, 208), Sill = new(242, 240, 232);
    private static readonly Color Frame = new(244, 244, 238), Glass = new(196, 224, 242), WindowGlass = new(170, 210, 236), ThresholdWood = new(150, 110, 75);
    private static readonly Color Concrete = new(170, 164, 154), Handrail = new(128, 76, 44), Metal = new(50, 50, 56);
    private static readonly Color Unavailable = new(62, 60, 66), FacadeGlass = new(78, 96, 116);
    private static readonly Color Grass = new(112, 140, 86), Asphalt = new(98, 98, 104), Trunk = new(96, 72, 52);
    private static readonly Color StripeRed = new(196, 52, 40), StripeWhite = new(236, 236, 230);

    private static readonly ToonMesh Sphere = ToonMesh.Sphere(10, 8);
    private static readonly ToonMesh TubeMesh = ToonMesh.Tube(8, 1f, 1f);

    /// <summary>The building's outline, long east-west (the rest of the block of sections).</summary>
    public static readonly Rect Footprint = FloorPlan.R(-34f, -0.25f, 34f, 12.30f);
    private static Rect ApartmentBox => FloorPlan.ApartmentBox;
    private static Rect StairwellBox => FloorPlan.StairwellBox;
    /// <summary>Open air in front of the balcony (balconies are set into the facade).</summary>
    public static readonly Rect BalconyNotch = FloorPlan.R(3.33f, -0.25f, 6.41f, 1.61f);

    /// <summary>
    /// Visibility layer for something whose lowest walkable point is at <paramref name="y"/>: the floor-6 level and
    /// anything below it is always drawn; higher stairs and landings fade out while the player is below them.
    /// A landing above floor 6 stays in view from floor 6 (you see the half-landing at the top of the flight); flights
    /// above it fade sooner, as they would hang over the camera.
    /// </summary>
    public static float LayerFor(float y, bool landing = false) =>
        y < -0.01f ? Always : y <= 0.01f ? Floor6 : landing ? y - 0.2f : y + 0.5f * H;

    /// <param name="layer">Mesh for a visibility layer.</param>
    /// <param name="wallMesh">Mesh for one wall: walls are kept apart so the ones between the camera and the player can fade.</param>
    /// <param name="glassMesh">Mesh for one wall's window panes, drawn see-through after everything else.</param>
    public static void Build(Func<float, SceneMesh> layer, Func<Wall, SceneMesh> wallMesh, Func<Wall, SceneMesh> glassMesh)
    {
        Floors(layer);
        foreach (var w in FloorPlan.Walls) BuildWall(wallMesh(w), w, glassMesh);
        foreach (var f in FloorPlan.Flights) BuildFlight(layer, f);
        LiftShaft(layer(Always));
        RestOfBuilding(layer);
        Yard(layer(Always));
    }

    // ---- Floors --------------------------------------------------------------------------------

    private static void Floors(Func<float, SceneMesh> layer)
    {
        var floor6 = layer(Floor6);
        foreach (var room in FloorPlan.Rooms)
        {
            if (room == FloorPlan.Stairwell) continue;
            floor6.Tint = TintFor(room.Zone);
            foreach (var a in room.Areas) PatternFloor(floor6, a, room.FloorY, room.Style);
        }
        // Concrete slab under the apartment (shows at the balcony edge).
        floor6.Tint = Lighting.Outdoors;
        foreach (var r in ApartmentBox.Subtract(FloorPlan.R(3.33f, -0.25f, 6.41f, 0.40f)))
            floor6.Box(new Vector3(r.X0, -0.3f * H, r.Z0), new Vector3(r.X1, -0.02f, r.Z1), FloorPlan.Facade);

        floor6.Tint = Lighting.Apartment;
        foreach (var d in FloorPlan.Doors)
            if (!d.Locked)
                floor6.Floor(d.Threshold.X0, d.Threshold.Z0, d.Threshold.X1, d.Threshold.Z1, d.FloorY + 0.004f, ThresholdWood);

        // Every floor landing and half-landing built.
        var style = FloorPlan.StairStyle;
        foreach (float y in FloorPlan.LandingHeights())
        {
            var m = layer(LayerFor(y, landing: true));
            Landing(m, FloorPlan.LandingNorth, y, style);
            Landing(m, FloorPlan.LandingSouth, y, style);
        }
        foreach (float y in FloorPlan.HalfLandingHeights())
            Landing(layer(LayerFor(y, landing: true)), FloorPlan.HalfLandingArea, y, style);
    }

    private static void Landing(SceneMesh m, Rect r, float y, RoomStyle style)
    {
        m.Tint = Lighting.Stairwell;
        m.Box(new Vector3(r.X0, y - 0.25f * H, r.Z0), new Vector3(r.X1, y - 0.02f, r.Z1), Concrete, bottom: true);
        PatternFloor(m, r, y, style);
    }

    private static void PatternFloor(SceneMesh m, Rect r, float y, RoomStyle s)
    {
        y += 0.002f;
        switch (s.Pattern)
        {
            case FloorPattern.Plain:
                m.Floor(r.X0, r.Z0, r.X1, r.Z1, y, s.Floor);
                break;
            case FloorPattern.Checker:
                for (int i = (int)MathF.Floor(r.X0 / s.PatternSize); i * s.PatternSize < r.X1; i++)
                    for (int j = (int)MathF.Floor(r.Z0 / s.PatternSize); j * s.PatternSize < r.Z1; j++)
                    {
                        float x0 = MathF.Max(r.X0, i * s.PatternSize), x1 = MathF.Min(r.X1, (i + 1) * s.PatternSize);
                        float z0 = MathF.Max(r.Z0, j * s.PatternSize), z1 = MathF.Min(r.Z1, (j + 1) * s.PatternSize);
                        if (x1 - x0 > 1e-4f && z1 - z0 > 1e-4f) m.Floor(x0, z0, x1, z1, y, ((i + j) & 1) == 0 ? s.Floor : s.Floor2);
                    }
                break;
            case FloorPattern.Planks:
                // Boards run north-south, a metre long, with staggered joints.
                const float board = 1.0f;
                for (int i = (int)MathF.Floor(r.X0 / s.PatternSize); i * s.PatternSize < r.X1; i++)
                {
                    float x0 = MathF.Max(r.X0, i * s.PatternSize), x1 = MathF.Min(r.X1, (i + 1) * s.PatternSize);
                    if (x1 - x0 < 1e-4f) continue;
                    float offset = (((i % 3) + 3) % 3) * board / 3f;
                    for (int j = (int)MathF.Floor((r.Z0 - offset) / board); j * board + offset < r.Z1; j++)
                    {
                        float z0 = MathF.Max(r.Z0, j * board + offset), z1 = MathF.Min(r.Z1, (j + 1) * board + offset);
                        if (z1 - z0 > 1e-4f) m.Floor(x0, z0, x1, z1, y, ((i + j) & 1) == 0 ? s.Floor : s.Floor2);
                    }
                }
                break;
        }
    }

    // ---- Walls ---------------------------------------------------------------------------------

    private static void BuildWall(SceneMesh m, Wall w, Func<Wall, SceneMesh> glassMesh)
    {
        bool alongX = w.AlongX;
        float a0 = alongX ? w.Area.X0 : w.Area.Z0, a1 = alongX ? w.Area.X1 : w.Area.Z1;
        var cuts = new SortedSet<float> { a0, a1 };
        foreach (var o in w.Openings) { cuts.Add(Math.Clamp(o.From, a0, a1)); cuts.Add(Math.Clamp(o.To, a0, a1)); }
        var edges = cuts.ToArray();

        for (int i = 0; i + 1 < edges.Length; i++)
        {
            float s0 = edges[i], s1 = edges[i + 1];
            if (s1 - s0 < 1e-4f) continue;
            var holes = w.Openings.Where(o => o.From <= s0 + 1e-4f && o.To >= s1 - 1e-4f).OrderBy(o => o.Bottom).ToList();
            float y = w.Bottom;
            foreach (var h in holes.Append(new Opening(s0, s1, w.Top, w.Top, OpeningKind.Door)))
            {
                if (h.Bottom > y + 1e-4f)
                {
                    bool windowBelow = holes.Any(o => o.Kind == OpeningKind.Window && MathF.Abs(o.Bottom - h.Bottom) < 1e-3f && h.Bottom < w.Top - 1e-3f);
                    var min = alongX ? new Vector3(s0, y, w.Area.Z0) : new Vector3(w.Area.X0, y, s0);
                    var max = alongX ? new Vector3(s1, h.Bottom, w.Area.Z1) : new Vector3(w.Area.X1, h.Bottom, s1);
                    WallBox(m, min, max, isWallTop: h.Bottom >= w.Top - 1e-4f, topIsSill: windowBelow, hasBottom: y > w.Bottom + 1e-4f);
                }
                y = MathF.Max(y, h.Top);
            }
        }

        foreach (var o in w.Openings.Where(o => o.Kind == OpeningKind.Window)) WindowFrame(m, glassMesh(w), w, o);
    }

    /// <summary>A solid piece of wall. Each side takes the look of the room it faces (or the facade outside).</summary>
    private static void WallBox(SceneMesh m, Vector3 min, Vector3 max, bool isWallTop, bool topIsSill, bool hasBottom)
    {
        Vector3[] c =
        {
            new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z), new(max.X, min.Y, max.Z), new(min.X, min.Y, max.Z),
            new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z),
        };
        m.Tint = Lighting.Apartment;
        // Full-height walls show a dark cut on top, so rooms read clearly from above; low walls (parapets) do not.
        bool cut = isWallTop && max.Y >= 2f;
        m.Tint = cut ? Vector3.One : Lighting.Apartment;
        m.Quad(c[4], c[5], c[6], c[7], Vector3.Up, cut ? Cap : topIsSill ? Sill : isWallTop ? FloorPlan.Facade : Jamb, lit: !cut);
        if (hasBottom) m.Quad(c[0], c[1], c[2], c[3], Vector3.Down, Jamb);
        Side(m, min, max, -Vector3.UnitZ);
        Side(m, min, max, Vector3.UnitZ);
        Side(m, min, max, -Vector3.UnitX);
        Side(m, min, max, Vector3.UnitX);
        m.BoxOutline(min, max);
    }

    private static void Side(SceneMesh m, Vector3 min, Vector3 max, Vector3 n)
    {
        // The face's corners, and a point just in front of it to find out what it faces.
        float fx = n.X > 0 ? max.X : n.X < 0 ? min.X : (min.X + max.X) / 2f;
        float fz = n.Z > 0 ? max.Z : n.Z < 0 ? min.Z : (min.Z + max.Z) / 2f;
        float px = fx + n.X * 0.06f, pz = fz + n.Z * 0.06f;
        (float u0, float u1) = n.X != 0 ? (min.Z, max.Z) : (min.X, max.X);
        Vector3 P(float u, float y) => n.X != 0 ? new Vector3(fx, y, u) : new Vector3(u, y, fz);

        void Band(float y0, float y1, Color color)
        {
            if (y1 - y0 < 1e-4f) return;
            m.Quad(P(u0, y0), P(u1, y0), P(u1, y1), P(u0, y1), n, color);
        }

        bool inOpening = FloorPlan.Walls.Any(w => w.Area.Contains(px, pz)) || FloorPlan.LiftShaft.Contains(px, pz);
        var room = inOpening ? null : FloorPlan.RoomAt(px, pz);
        if (room == null)
        {
            m.Tint = inOpening ? Lighting.Apartment : Lighting.Outdoors;
            Band(min.Y, max.Y, inOpening ? Jamb : FloorPlan.Facade);
            return;
        }
        m.Tint = TintFor(room.Zone);
        var s = room.Style;
        float dado = room.FloorY + s.DadoHeight;
        if (s.DadoHeight <= 0f || dado <= min.Y) Band(min.Y, max.Y, s.WallUpper);
        else if (dado >= max.Y) Band(min.Y, max.Y, s.WallLower);
        else { Band(min.Y, dado, s.WallLower); Band(dado, max.Y, s.WallUpper); }
    }

    /// <summary>White frame and a middle post in a window hole, and its pane in <paramref name="glass"/> (see-through).</summary>
    private static void WindowFrame(SceneMesh m, SceneMesh glass, Wall w, Opening o)
    {
        m.Tint = Lighting.Apartment;
        bool alongX = w.AlongX;
        float mid = alongX ? (w.Area.Z0 + w.Area.Z1) / 2f : (w.Area.X0 + w.Area.X1) / 2f;
        const float depth = 0.04f, bar = 0.05f;
        void Bar(float s0, float s1, float y0, float y1)
        {
            var min = alongX ? new Vector3(s0, y0, mid - depth) : new Vector3(mid - depth, y0, s0);
            var max = alongX ? new Vector3(s1, y1, mid + depth) : new Vector3(mid + depth, y1, s1);
            m.Box(min, max, Frame, bottom: true);
        }
        Bar(o.From, o.From + bar, o.Bottom, o.Top);
        Bar(o.To - bar, o.To, o.Bottom, o.Top);
        Bar(o.From, o.To, o.Bottom, o.Bottom + bar);
        Bar(o.From, o.To, o.Top - bar, o.Top);
        float c = (o.From + o.To) / 2f;
        Bar(c - bar / 2f, c + bar / 2f, o.Bottom, o.Top);
        Bar(o.From, c, o.Top - 0.45f, o.Top - 0.45f + bar); // transom over one half (a fortochka)

        foreach (var side in new[] { -1f, 1f })
        {
            float p = mid + side * 0.005f;
            Vector3 P(float s, float y) => alongX ? new Vector3(s, y, p) : new Vector3(p, y, s);
            var n = alongX ? new Vector3(0, 0, side) : new Vector3(side, 0, 0);
            glass.Quad(P(o.From, o.Bottom), P(o.To, o.Bottom), P(o.To, o.Top), P(o.From, o.Top), n, WindowGlass, lit: false);
        }
    }

    // ---- Stairs --------------------------------------------------------------------------------

    private static void BuildFlight(Func<float, SceneMesh> layer, Flight f)
    {
        var m = layer(LayerFor(MathF.Min(f.YAtZ0, f.YAtZ1) + 0.1f * H));
        m.Tint = Lighting.Stairwell;
        int n = FloorPlan.TreadsPerFlight;
        float depth = f.Area.Depth / n, rise = (f.YAtZ1 - f.YAtZ0) / (n + 1);
        for (int i = 0; i < n; i++)
        {
            float top = f.YAtZ0 + (i + 1) * rise;
            float z0 = f.Area.Z0 + i * depth, z1 = z0 + depth;
            m.Box(new Vector3(f.Area.X0, top - MathF.Abs(rise) - 0.18f * H, z0), new Vector3(f.Area.X1, top, z1), Concrete, bottom: true);
        }

        // Railing along the stair well: a wooden handrail on thin metal bars, one per tread.
        float inward = (f.RailX > (f.Area.X0 + f.Area.X1) / 2f ? -0.05f : 0.05f) * S;
        float rx = f.RailX + inward;
        const float railHeight = 0.9f * H;
        m.Rod(TubeMesh, new Vector3(rx, f.YAtZ0 + railHeight, f.Area.Z0), new Vector3(rx, f.YAtZ1 + railHeight, f.Area.Z1), 0.03f * H, Handrail);
        for (int i = 0; i < n; i++)
        {
            float z = f.Area.Z0 + (i + 0.5f) * depth;
            float top = f.YAtZ0 + (i + 1) * rise;
            float rail = MathHelper.Lerp(f.YAtZ0, f.YAtZ1, (z - f.Area.Z0) / f.Area.Depth) + railHeight;
            m.Rod(TubeMesh, new Vector3(rx, top, z), new Vector3(rx, rail, z), 0.01f * H, Metal, outline: false);
        }

        // A flight out of walking range that starts from a walkable half-landing gets a striped barrier at its foot.
        if (!f.Walkable && FloorPlan.Walkable(f.YAtZ1, f.YAtZ1))
        {
            float y = f.YAtZ1, z = f.Area.Z1 + 0.12f * S;
            var b = layer(LayerFor(y, landing: true));
            b.Tint = Lighting.Stairwell;
            Barrier(b, f.Area.X0 + 0.08f * S, f.Area.X1 - 0.08f * S, y, z);
        }
    }

    private static void Barrier(SceneMesh m, float x0, float x1, float y, float z)
    {
        // Built in plan meters around the given point.
        m.Transform = Scale3 * Matrix.CreateTranslation(0f, y, z);
        x0 /= S; x1 /= S; y = 0f; z = 0f;
        const float stripe = 0.2f;
        int k = 0;
        for (float x = x0; x < x1 - 1e-3f; x += stripe, k++)
            m.Box(new Vector3(x, y + 0.78f, z - 0.025f), new Vector3(MathF.Min(x1, x + stripe), y + 0.92f, z + 0.025f), (k & 1) == 0 ? StripeRed : StripeWhite, outline: false, bottom: true);
        m.BoxOutline(new Vector3(x0, y + 0.78f, z - 0.025f), new Vector3(x1, y + 0.92f, z + 0.025f));
        foreach (float lx in new[] { x0 + 0.1f, x1 - 0.1f })
        {
            m.Rod(TubeMesh, new Vector3(lx, y, z - 0.18f), new Vector3(lx, y + 0.85f, z), 0.025f, Metal);
            m.Rod(TubeMesh, new Vector3(lx, y, z + 0.18f), new Vector3(lx, y + 0.85f, z), 0.025f, Metal);
        }
        m.Transform = Matrix.Identity;
    }

    // ---- Lift ----------------------------------------------------------------------------------

    private static void LiftShaft(SceneMesh m)
    {
        var r = FloorPlan.LiftShaft;
        var min = new Vector3(r.X0, FloorPlan.StairwellBottom, r.Z0);
        var max = new Vector3(r.X1, FloorPlan.StairwellTop, r.Z1);
        WallBox(m, min, max, isWallTop: true, topIsSill: false, hasBottom: false);
        // Call button beside each half-landing's lift door, with its little red lamp (plan meters, from the shaft corner).
        m.Tint = Lighting.Stairwell;
        foreach (float y in FloorPlan.HalfLandingHeights())
        {
            m.Transform = Scale3 * Matrix.CreateTranslation(r.X0, y, 0f);
            m.Box(new Vector3(-0.02f, 1.0f, 11.55f), new Vector3(0f, 1.16f, 11.66f), new Color(60, 60, 64));
            m.Box(new Vector3(-0.03f, 1.06f, 11.585f), new Vector3(-0.02f, 1.1f, 11.625f), new Color(230, 70, 50), outline: false, lit: false);
        }
        m.Transform = Matrix.Identity;
    }

    // ---- The rest of the building, and the yard ------------------------------------------------

    private static void RestOfBuilding(Func<float, SceneMesh> layer)
    {
        var always = layer(Always);
        // Floors 6 and 7 outside our flat and the stairwell: the neighbours' flats, solid and dark on top ("not available").
        float top = FloorPlan.StairwellTop;
        foreach (var r in Rect.SubtractAll(new[] { Footprint }, new[] { ApartmentBox, StairwellBox }))
            Block(always, r, -0.3f * H, top, Unavailable);
        Block(always, FloorPlan.R(-2.98f, 7.98f, -2.18f, 12.30f), FloorPlan.StairwellBottom, top, Unavailable);
        Block(always, FloorPlan.R(1.23f, 7.98f, 1.71f, 10.0f), FloorPlan.StairwellBottom, top, Unavailable);

        // Floors 1 to 5 below, with the stairwell carried on down and balconies set into the facade.
        var shaft = FloorPlan.R(-2.83f, 6.47f, 1.54f, 12.02f);
        foreach (var r in Rect.SubtractAll(new[] { Footprint }, new[] { BalconyNotch, shaft }))
            Block(always, r, FloorPlan.GroundY, -0.3f * H, Unavailable);
        Block(always, shaft, FloorPlan.GroundY, FloorPlan.FloorY(FloorPlan.StairsFromFloor) - 0.3f * H, Unavailable);

        // Balconies of the storeys below (plan meters, one storey up each time).
        always.Tint = Lighting.Outdoors;
        for (int floor = FloorPlan.LowestFloor; floor < FloorPlan.HomeFloor; floor++)
        {
            always.Transform = Scale3 * Matrix.CreateTranslation(0f, FloorPlan.FloorY(floor), 0f);
            always.Box(new Vector3(3.33f, -0.2f, 0.40f), new Vector3(6.41f, 0f, 1.61f), FloorPlan.Facade, bottom: true);
            always.Box(new Vector3(3.33f, 0f, 0.40f), new Vector3(6.41f, 1.0f, 0.50f), FloorPlan.Facade);
            always.Box(new Vector3(6.25f, 0f, 0.50f), new Vector3(6.41f, 1.0f, 1.61f), FloorPlan.Facade);
            FacadeWindow(always, 3.84f, 4.54f, 0f, 2.1f, 1.61f - 0.005f);
            FacadeWindow(always, 4.66f, 5.76f, 0.85f, 2.2f, 1.61f - 0.005f);
        }
        // Floor 7's balcony floor (its walls are real, see FloorPlan.Walls).
        foreach (float fy in FloorPlan.LandingHeights().Where(y => y > 0.01f))
        {
            var m = layer(LayerFor(fy));
            m.Tint = Lighting.Outdoors;
            m.Transform = Scale3 * Matrix.CreateTranslation(0f, fy, 0f);
            m.Box(new Vector3(3.33f, -0.2f, 0.40f), new Vector3(6.41f, -0.01f, 1.61f), FloorPlan.Facade, bottom: true);
            m.Transform = Matrix.Identity;
        }

        // Window rows on the yard side, every 3.33 plan m, lined up with our kitchen window.
        for (int floor = FloorPlan.LowestFloor; floor < FloorPlan.StairsToFloor + 1; floor++)
        {
            always.Transform = Scale3 * Matrix.CreateTranslation(0f, FloorPlan.FloorY(floor), 0f);
            for (int col = -10; col <= 9; col++)
            {
                float cx = 1.765f + col * 3.33f, x0 = cx - 0.555f, x1 = cx + 0.555f;
                if (x1 > 3.33f && x0 < 6.41f) continue;                                    // the balcony notch
                if (floor >= FloorPlan.HomeFloor && x1 > -0.25f && x0 < 6.41f) continue;  // real walls from floor 6 up
                FacadeWindow(always, x0, x1, 0.85f, 2.2f, -0.25f - 0.005f);
            }
        }
        always.Transform = Matrix.Identity;
    }

    /// <summary>A plain block: facade on the sides, <paramref name="top"/> color on top.</summary>
    private static void Block(SceneMesh m, Rect r, float y0, float y1, Color top)
    {
        m.Tint = Lighting.Outdoors;
        var min = new Vector3(r.X0, y0, r.Z0);
        var max = new Vector3(r.X1, y1, r.Z1);
        m.Box(min, max, FloorPlan.Facade, outline: false);
        m.Quad(new(r.X0, y1 + 0.002f, r.Z0), new(r.X1, y1 + 0.002f, r.Z0), new(r.X1, y1 + 0.002f, r.Z1), new(r.X0, y1 + 0.002f, r.Z1), Vector3.Up, top, lit: false);
        m.BoxOutline(min, max);
    }

    private static void FacadeWindow(SceneMesh m, float x0, float x1, float y0, float y1, float z)
    {
        var n = -Vector3.UnitZ;
        m.Quad(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), n, FacadeGlass, lit: false);
        float c = (x0 + x1) / 2f;
        m.Quad(new(c - 0.025f, y0, z - 0.002f), new(c + 0.025f, y0, z - 0.002f), new(c + 0.025f, y1, z - 0.002f), new(c - 0.025f, y1, z - 0.002f), n, Frame, lit: false);
    }

    /// <summary>The yard and the building across it, in plan meters (scaled up like the rest of the world).</summary>
    private static void Yard(SceneMesh m)
    {
        m.Transform = Scale3;
        float g = FloorPlan.GroundY / H, storey = FloorPlan.StoreyHeight / H;
        float up = S / H; // trees keep their shape
        m.Tint = Lighting.Outdoors;
        m.Floor(-90f, -90f, 90f, 80f, g, Grass);
        m.Floor(-90f, -4.5f, 90f, -0.25f, g + 0.01f, Asphalt);
        m.Floor(-90f, -16.5f, 90f, -14.5f, g + 0.01f, Asphalt);

        (float x, float z)[] trees = { (-12, -10), (-4, -20), (6, -9.5f), (14, -21), (22, -10), (-21, -23), (9, -27), (-9, -30), (28, -25), (-28, -11), (2, -34), (17, -33) };
        int i = 0;
        foreach (var (x, z) in trees)
        {
            m.Rod(TubeMesh, new Vector3(x, g, z), new Vector3(x, g + 2.6f * up, z), 0.2f, Trunk);
            var leaves = (i++ % 3) switch { 0 => new Color(86, 128, 70), 1 => new Color(104, 142, 76), _ => new Color(72, 112, 66) };
            m.Ellipsoid(Sphere, new Vector3(x, g + 4.4f * up, z), new Vector3(2.3f, 2.7f * up, 2.3f), leaves);
        }
        foreach (float bx in new[] { -6f, 0.5f, 8f })
        {
            m.Box(new Vector3(bx, g + 0.4f, -6.0f), new Vector3(bx + 1.6f, g + 0.48f, -5.55f), new Color(140, 96, 60));
            m.Box(new Vector3(bx + 0.1f, g, -5.9f), new Vector3(bx + 0.2f, g + 0.4f, -5.65f), Metal);
            m.Box(new Vector3(bx + 1.4f, g, -5.9f), new Vector3(bx + 1.5f, g + 0.4f, -5.65f), Metal);
        }
        // Sandpit.
        m.Box(new Vector3(-16f, g, -18f), new Vector3(-12f, g + 0.3f, -17.8f), new Color(150, 100, 70));
        m.Box(new Vector3(-16f, g, -14.2f), new Vector3(-12f, g + 0.3f, -14f), new Color(150, 100, 70));
        m.Box(new Vector3(-16f, g, -17.8f), new Vector3(-15.8f, g + 0.3f, -14.2f), new Color(150, 100, 70));
        m.Box(new Vector3(-12.2f, g, -17.8f), new Vector3(-12f, g + 0.3f, -14.2f), new Color(150, 100, 70));
        m.Floor(-15.8f, -17.8f, -12.2f, -14.2f, g + 0.15f, new Color(220, 196, 140));

        // The building across the yard.
        var across = new Rect(-60f, -58f, 60f, -46f);
        Block(m, across, g, g + 0.9f + 9 * storey, Unavailable);
        for (int floor = 0; floor < 9; floor++)
            for (int col = -17; col <= 17; col++)
            {
                float cx = col * 3.33f, y = g + 0.9f + floor * storey;
                float z = across.Z1 + 0.005f;
                var n = Vector3.UnitZ;
                m.Quad(new(cx - 0.55f, y + 0.85f, z), new(cx + 0.55f, y + 0.85f, z), new(cx + 0.55f, y + 2.2f, z), new(cx - 0.55f, y + 2.2f, z), n, FacadeGlass, lit: false);
            }
        m.Transform = Matrix.Identity;
    }

    // ---- Doors ---------------------------------------------------------------------------------

    /// <summary>A door leaf in its own space: hinge at the origin, leaf along +X, standing on Y = 0.</summary>
    public static SceneMesh BuildDoor(DoorSpec d)
    {
        // Built in plan meters, scaled up to the world.
        var m = new SceneMesh { Tint = d.Kind is DoorKind.Neighbor or DoorKind.Lift ? Lighting.Stairwell : Lighting.Apartment, Transform = Scale3 };
        float w = d.Width / S - 0.01f, h = d.Height / H - 0.01f, t = d.Kind == DoorKind.Entrance ? 0.07f : 0.045f;
        var color = d.Kind switch
        {
            DoorKind.Entrance => new Color(116, 46, 38),         // padded leatherette
            DoorKind.Lift => new Color(130, 110, 86),
            DoorKind.Neighbor => d.Id switch { "flat-nw" => new Color(92, 62, 46), "flat-w" => new Color(70, 46, 44), _ => new Color(104, 80, 56) },
            _ => new Color(236, 234, 224),
        };
        m.Box(new Vector3(0.005f, 0f, -t / 2f), new Vector3(w, h, t / 2f), color, bottom: true);

        switch (d.Kind)
        {
            case DoorKind.Glazed:
                m.Box(new Vector3(0.13f, 0.95f, -t / 2f - 0.004f), new Vector3(w - 0.13f, h - 0.15f, t / 2f + 0.004f), Glass, outline: false);
                break;
            case DoorKind.Entrance:
                // Piping on the padding, and a peephole.
                foreach (float s in new[] { -1f, 1f })
                {
                    float z = s * (t / 2f + 0.003f);
                    m.Box(new Vector3(0.12f, 0.15f, Math.Min(z, z + s * 0.006f)), new Vector3(w - 0.12f, 0.17f, Math.Max(z, z + s * 0.006f)), new Color(150, 120, 70), outline: false);
                    m.Box(new Vector3(0.12f, h - 0.17f, Math.Min(z, z + s * 0.006f)), new Vector3(w - 0.12f, h - 0.15f, Math.Max(z, z + s * 0.006f)), new Color(150, 120, 70), outline: false);
                }
                m.Box(new Vector3(w / 2f - 0.015f, 1.52f, -t / 2f - 0.01f), new Vector3(w / 2f + 0.015f, 1.55f, t / 2f + 0.01f), Metal, outline: false);
                break;
            case DoorKind.Lift:
                m.Box(new Vector3(w / 2f - 0.07f, 1.0f, -t / 2f - 0.004f), new Vector3(w / 2f + 0.07f, 1.7f, t / 2f + 0.004f), FacadeGlass, outline: false);
                break;
        }
        // Handle on both faces, near the free edge.
        m.Box(new Vector3(w - 0.13f, 0.98f, -t / 2f - 0.05f), new Vector3(w - 0.06f, 1.02f, t / 2f + 0.05f), new Color(170, 160, 140));
        return m;
    }

    public static Vector3 TintFor(Zone zone) => zone switch
    {
        Zone.Apartment => Lighting.Apartment,
        Zone.Stairwell => Lighting.Stairwell,
        _ => Lighting.Outdoors,
    };
}
