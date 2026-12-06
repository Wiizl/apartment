using Microsoft.Xna.Framework;

namespace Apartment.World;

/// <summary>
/// The 2D grid that NPCs think and path on, as in the raccoon project: rendering is 3D, AI runs on a flat grid.
/// It covers the main apartment only (rooms, balcony and the inside door thresholds). The front door, the stairwell
/// and the stairs are not on it: they are for the player alone.
///
/// A cell is free for an NPC when everything within <see cref="Clearance"/> of its middle is floor, so paths keep off
/// the walls (an NPC of radius 0.2 m never touches one) and still fit through the 0.62 m bathroom and toilet doors. Doors are checked when a path is asked for, so
/// opening and closing them needs no rebuild. Furniture goes in with <see cref="AddObstacle"/>.
/// </summary>
public sealed class NavGrid
{
    public const float CellSize = 0.05f;
    /// <summary>The area the grid covers: the apartment's inside, balcony included.</summary>
    public static readonly Rect Bounds = FloorPlan.R(0f, 0f, 6.2f, 6.3f);

    public int Width { get; }
    public int Height { get; }
    public float Clearance { get; }

    private readonly bool[] _floor;      // cell middle is apartment floor
    private readonly bool[] _free;       // floor all round within Clearance
    private readonly Door?[] _door;      // the door whose threshold this cell needs, if any
    private readonly List<Rect> _obstacles = new();
    private readonly IReadOnlyList<Door> _doors;

    /// <summary>Default <see cref="Clearance"/>: an NPC the player's size (radius 0.18 m) plus room for the path to cut across a cell.</summary>
    public const float DefaultClearance = 0.22f;

    public NavGrid(IReadOnlyList<Door> doors, float clearance = DefaultClearance)
    {
        _doors = doors;
        Clearance = clearance;
        Width = (int)MathF.Ceiling(Bounds.Width / CellSize);
        Height = (int)MathF.Ceiling(Bounds.Depth / CellSize);
        _floor = new bool[Width * Height];
        _free = new bool[Width * Height];
        _door = new Door?[Width * Height];
        Rebuild();
    }

    public static bool IsApartmentFloor(float x, float z)
    {
        var room = FloorPlan.RoomAt(x, z);
        if (room != null) return room.Zone != Zone.Stairwell;
        return FloorPlan.Doors.Any(d => !d.Locked && d.Kind != DoorKind.Entrance && d.Threshold.Contains(x, z));
    }

    /// <summary>Marks an area (a piece of furniture) as blocked for NPCs.</summary>
    public void AddObstacle(Rect r)
    {
        _obstacles.Add(r);
        Rebuild();
    }

    private void Rebuild()
    {
        for (int j = 0; j < Height; j++)
            for (int i = 0; i < Width; i++)
            {
                var c = CellCenter(i, j);
                _floor[j * Width + i] = IsApartmentFloor(c.X, c.Y) && !_obstacles.Any(o => o.Overlaps(c, 0.001f));
            }

        // Free = the floor reaches Clearance all round the cell's middle (checked on two rings of points).
        for (int j = 0; j < Height; j++)
            for (int i = 0; i < Width; i++)
            {
                var m = CellCenter(i, j);
                bool free = _floor[j * Width + i];
                for (int k = 0; free && k < 24; k++)
                {
                    float a = MathHelper.TwoPi * k / 24f;
                    var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                    free = Floor(m + dir * Clearance) && Floor(m + dir * Clearance * 0.5f);
                }
                _free[j * Width + i] = free;
                var c = CellCenter(i, j);
                _door[j * Width + i] = _doors.FirstOrDefault(d => !d.Spec.Locked && d.Spec.Threshold.Grow(Clearance).Contains(c));
            }
    }

    private bool Floor(Vector2 p) => IsApartmentFloor(p.X, p.Y) && !_obstacles.Any(o => o.Contains(p));

    public Vector2 CellCenter(int i, int j) => new(Bounds.X0 + (i + 0.5f) * CellSize, Bounds.Z0 + (j + 0.5f) * CellSize);

    public (int i, int j) CellAt(Vector2 p) =>
        ((int)MathF.Floor((p.X - Bounds.X0) / CellSize), (int)MathF.Floor((p.Y - Bounds.Z0) / CellSize));

    /// <summary>True if an NPC can stand in this cell (ignoring doors).</summary>
    public bool IsFree(int i, int j) => i >= 0 && j >= 0 && i < Width && j < Height && _free[j * Width + i];

    private bool Passable(int i, int j, bool openDoors)
    {
        if (!IsFree(i, j)) return false;
        var d = _door[j * Width + i];
        return d == null || openDoors || !d.Blocking;
    }

    /// <summary>
    /// Shortest path from <paramref name="from"/> to <paramref name="to"/> as points on the ground (A*, eight directions,
    /// no cutting corners), smoothed to as few straight legs as possible. Null if there is none.
    /// With <paramref name="throughClosedDoors"/>, closed doors count as passable (an NPC that opens them on the way).
    /// </summary>
    public List<Vector2>? FindPath(Vector2 from, Vector2 to, bool throughClosedDoors = false)
    {
        var start = Nearest(from, throughClosedDoors);
        var goal = Nearest(to, throughClosedDoors);
        if (start is not { } s || goal is not { } g) return null;

        int n = Width * Height;
        var cost = new float[n];
        Array.Fill(cost, float.PositiveInfinity);
        var came = new int[n];
        Array.Fill(came, -1);
        var open = new PriorityQueue<int, float>();
        int si = s.j * Width + s.i, gi = g.j * Width + g.i;
        cost[si] = 0f;
        open.Enqueue(si, Heuristic(s, g));

        while (open.TryDequeue(out int cur, out _))
        {
            if (cur == gi) break;
            int ci = cur % Width, cj = cur / Width;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int ni = ci + di, nj = cj + dj;
                    if (!Passable(ni, nj, throughClosedDoors)) continue;
                    if (di != 0 && dj != 0 && (!Passable(ci + di, cj, throughClosedDoors) || !Passable(ci, cj + dj, throughClosedDoors))) continue;
                    int next = nj * Width + ni;
                    float c = cost[cur] + (di != 0 && dj != 0 ? 1.41421f : 1f);
                    if (c >= cost[next]) continue;
                    cost[next] = c;
                    came[next] = cur;
                    open.Enqueue(next, c + Heuristic((ni, nj), g));
                }
        }
        if (float.IsPositiveInfinity(cost[gi])) return null;

        var cells = new List<(int i, int j)>();
        for (int c = gi; c != -1; c = came[c]) cells.Add((c % Width, c / Width));
        cells.Reverse();

        // String-pull: keep only the corners needed to stay on free cells.
        var path = new List<Vector2> { from };
        int anchor = 0;
        for (int k = 2; k < cells.Count; k++)
            if (!Clear(cells[anchor], cells[k], throughClosedDoors))
            {
                anchor = k - 1;
                path.Add(CellCenter(cells[anchor].i, cells[anchor].j));
            }
        path.Add(IsFree(CellAt(to).i, CellAt(to).j) ? to : CellCenter(g.i, g.j));
        return path;
    }

    private static float Heuristic((int i, int j) a, (int i, int j) b)
    {
        int dx = Math.Abs(a.i - b.i), dz = Math.Abs(a.j - b.j);
        return Math.Max(dx, dz) + 0.41421f * Math.Min(dx, dz);
    }

    /// <summary>True if every cell along the straight line (sampled at a quarter cell) is passable.</summary>
    private bool Clear((int i, int j) a, (int i, int j) b, bool openDoors)
    {
        var pa = CellCenter(a.i, a.j);
        var pb = CellCenter(b.i, b.j);
        int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(pa, pb) / (CellSize * 0.25f)));
        for (int s = 0; s <= steps; s++)
        {
            var (i, j) = CellAt(Vector2.Lerp(pa, pb, s / (float)steps));
            if (!Passable(i, j, openDoors)) return false;
        }
        return true;
    }

    /// <summary>The passable cell nearest to a point (within half a metre).</summary>
    private (int i, int j)? Nearest(Vector2 p, bool openDoors)
    {
        var (ci, cj) = CellAt(p);
        (int, int)? best = null;
        float bestD = float.MaxValue;
        for (int dj = -10; dj <= 10; dj++)
            for (int di = -10; di <= 10; di++)
            {
                if (!Passable(ci + di, cj + dj, openDoors)) continue;
                float d = Vector2.DistanceSquared(CellCenter(ci + di, cj + dj), p);
                if (d < bestD) { bestD = d; best = (ci + di, cj + dj); }
            }
        return best;
    }
}
