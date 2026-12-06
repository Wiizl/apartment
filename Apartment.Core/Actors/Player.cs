using Apartment.World;
using Microsoft.Xna.Framework;

namespace Apartment.Actors;

/// <summary>The player: a body of <see cref="Radius"/> walking on the <see cref="WalkMap"/>, sliding along walls.</summary>
public sealed class Player
{
    /// <summary>Body size against the 1.72 m placeholder: the character is drawn 20% smaller than that.</summary>
    public const float ModelScale = 0.8f;
    public const float Radius = 0.22f * ModelScale;
    public const float WalkSpeed = 1.6f;   // m/s
    private const float TurnRate = 12f;

    public Vector2 Position { get; private set; }
    /// <summary>Height of the floor under the player.</summary>
    public float Y { get; private set; }
    /// <summary>Which way the player faces: 0 = south (+Z), π/2 = east (+X).</summary>
    public float Yaw { get; private set; }
    /// <summary>0 standing .. 1 walking, eased.</summary>
    public float Moving { get; private set; }
    /// <summary>Walk cycle, in radians.</summary>
    public float WalkPhase { get; private set; }

    public Vector2 Facing => new(MathF.Sin(Yaw), MathF.Cos(Yaw));

    public Player(Vector2 position, float y, float yaw)
    {
        Position = position;
        Y = y;
        Yaw = yaw;
    }

    /// <param name="direction">Wanted direction on the ground (X, Z), unit length or zero.</param>
    public void Update(Vector2 direction, float dt, WalkMap walk)
    {
        bool wants = direction.LengthSquared() > 1e-6f;
        if (wants)
        {
            float target = MathF.Atan2(direction.X, direction.Y);
            Yaw = MathHelper.WrapAngle(Yaw + MathHelper.WrapAngle(target - Yaw) * (1f - MathF.Exp(-TurnRate * dt)));
            var step = direction * WalkSpeed * dt;
            // Full step, else slide along whichever axis is free.
            bool moved = TryMove(Position + step, walk)
                || TryMove(Position + new Vector2(step.X, 0f), walk)
                || TryMove(Position + new Vector2(0f, step.Y), walk);
            wants = moved;
        }
        Moving += ((wants ? 1f : 0f) - Moving) * (1f - MathF.Exp(-10f * dt));
        if (wants) WalkPhase += dt * WalkSpeed * 4.2f;
        else WalkPhase += (MathF.Round(WalkPhase / MathF.PI) * MathF.PI - WalkPhase) * (1f - MathF.Exp(-8f * dt));
    }

    private bool TryMove(Vector2 next, WalkMap walk)
    {
        if (!walk.CanStand(next, Y, Radius)) return false;
        Position = next;
        Y = walk.HeightAt(next.X, next.Y, Y) ?? Y;
        return true;
    }
}
