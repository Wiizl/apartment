using Apartment.Actors;
using Microsoft.Xna.Framework;

namespace Apartment.World;

/// <summary>Picks what the interact button would use: the nearest door the player is close to and facing.</summary>
public static class Interaction
{
    public const float Reach = 0.85f;

    public static Door? Find(IEnumerable<Door> doors, Player p)
    {
        Door? best = null;
        float bestDistance = Reach;
        foreach (var d in doors)
        {
            if (MathF.Abs(d.Spec.FloorY - p.Y) > 0.7f) continue;
            var r = d.Spec.Threshold;
            var nearest = new Vector2(Math.Clamp(p.Position.X, r.X0, r.X1), Math.Clamp(p.Position.Y, r.Z0, r.Z1));
            float distance = Vector2.Distance(p.Position, nearest);
            if (distance > bestDistance) continue;
            var to = d.Center - p.Position;
            bool facing = to.LengthSquared() < 1e-6f || Vector2.Dot(Vector2.Normalize(to), p.Facing) > 0.1f;
            if (!facing && distance > 0.3f) continue;
            best = d;
            bestDistance = distance;
        }
        return best;
    }
}
