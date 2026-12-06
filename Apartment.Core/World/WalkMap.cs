using Microsoft.Xna.Framework;

namespace Apartment.World;

/// <summary>
/// Where the player can stand. There is no wall collision as such: you can stand only where there is floor
/// (rooms, door thresholds, landings, walkable flights), at about the height you are already at, and not in a
/// closed doorway. Walls, the stair well and the flights to other floors simply have no floor under them.
/// </summary>
public sealed class WalkMap
{
    /// <summary>How far floor height may differ from the player's height and still count as the same floor (stairs are ramps).</summary>
    public const float StepTolerance = 0.3f;

    private readonly Surface[] _surfaces;
    private readonly IReadOnlyList<Door> _doors;

    public WalkMap(IEnumerable<Surface> surfaces, IReadOnlyList<Door> doors)
    {
        _surfaces = surfaces.ToArray();
        _doors = doors;
    }

    public IReadOnlyList<Surface> Surfaces => _surfaces;

    /// <summary>Floor height at (x, z) on the surface closest to <paramref name="nearY"/>, or null if there is no floor there.</summary>
    public float? HeightAt(float x, float z, float nearY)
    {
        float? best = null;
        float bestDiff = StepTolerance;
        foreach (var s in _surfaces)
        {
            if (!s.Area.Contains(x, z)) continue;
            float h = s.HeightAt(z);
            float diff = MathF.Abs(h - nearY);
            if (diff <= bestDiff) { bestDiff = diff; best = h; }
        }
        return best;
    }

    /// <summary>True if a body of <paramref name="radius"/> fits at <paramref name="p"/>: floor under its middle and all round its edge, and no closed door in the way.</summary>
    public bool CanStand(Vector2 p, float y, float radius)
    {
        if (HeightAt(p.X, p.Y, y) is null) return false;
        const int points = 8;
        for (int i = 0; i < points; i++)
        {
            float a = MathHelper.TwoPi * i / points;
            if (HeightAt(p.X + MathF.Cos(a) * radius, p.Y + MathF.Sin(a) * radius, y) is null) return false;
        }
        foreach (var d in _doors)
            if (d.Blocking && MathF.Abs(d.Spec.FloorY - y) < 1f && d.Spec.Threshold.Overlaps(p, radius * 0.9f)) return false;
        return true;
    }
}
