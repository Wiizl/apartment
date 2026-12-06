using Microsoft.Xna.Framework;

namespace Apartment.World;

/// <summary>An axis-aligned rectangle on the ground plane, in meters: X east, Z south (down the page of docs/plan.png).</summary>
public readonly record struct Rect(float X0, float Z0, float X1, float Z1)
{
    public float Width => X1 - X0;
    public float Depth => Z1 - Z0;
    public float Area => Width * Depth;
    public Vector2 Center => new((X0 + X1) / 2f, (Z0 + Z1) / 2f);
    public bool IsEmpty => Width <= 1e-4f || Depth <= 1e-4f;

    public bool Contains(float x, float z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;
    public bool Contains(Vector2 p) => Contains(p.X, p.Y);

    public bool Overlaps(Rect o) => X0 < o.X1 && o.X0 < X1 && Z0 < o.Z1 && o.Z0 < Z1;

    /// <summary>True if a circle overlaps this rectangle.</summary>
    public bool Overlaps(Vector2 c, float radius)
    {
        float dx = c.X - Math.Clamp(c.X, X0, X1), dz = c.Y - Math.Clamp(c.Y, Z0, Z1);
        return dx * dx + dz * dz < radius * radius;
    }

    public Rect Grow(float d) => new(X0 - d, Z0 - d, X1 + d, Z1 + d);

    /// <summary>This rectangle minus <paramref name="hole"/>, as up to four rectangles.</summary>
    public IEnumerable<Rect> Subtract(Rect hole)
    {
        if (!Overlaps(hole)) { yield return this; yield break; }
        float hx0 = Math.Max(X0, hole.X0), hx1 = Math.Min(X1, hole.X1);
        float hz0 = Math.Max(Z0, hole.Z0), hz1 = Math.Min(Z1, hole.Z1);
        var parts = new[]
        {
            new Rect(X0, Z0, X1, hz0),   // north strip
            new Rect(X0, hz1, X1, Z1),   // south strip
            new Rect(X0, hz0, hx0, hz1), // west
            new Rect(hx1, hz0, X1, hz1), // east
        };
        foreach (var p in parts)
            if (!p.IsEmpty) yield return p;
    }

    /// <summary>All of <paramref name="from"/> minus every hole.</summary>
    public static List<Rect> SubtractAll(IEnumerable<Rect> from, IEnumerable<Rect> holes)
    {
        var current = from.ToList();
        foreach (var h in holes)
            current = current.SelectMany(r => r.Subtract(h)).ToList();
        return current;
    }
}
