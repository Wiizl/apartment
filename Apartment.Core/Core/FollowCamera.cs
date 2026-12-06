using Microsoft.Xna.Framework;

namespace Apartment.Core;

/// <summary>
/// Third-person camera behind the player at about head height, as in the raccoon project. It stays inside the player's
/// room, so walls never come between it and the player: in a small room it moves in closer and rises (the rooms have no
/// ceilings), ending up looking down from above the player. It swings round behind the player as they walk; dragging on
/// the right turns it.
/// </summary>
public sealed class FollowCamera
{
    public const float Distance = 2.6f;      // behind the player
    public const float Height = 2.2f;        // above the player's floor, with the boom all the way out
    public const float CloseHeight = 3.7f;   // ...and with it all the way in (walls are 3.06 m, no ceilings)
    public const float FieldOfView = 55f;    // vertical, degrees
    private const float LookHeight = 0.85f, LookAhead = 0.9f;        // boom out: aim past the player's shoulder
    private const float CloseLookHeight = 0.5f, CloseLookAhead = 0.3f; // boom in: aim down at the player

    /// <summary>Direction the camera faces on the ground, same convention as the player's yaw (0 = south, π/2 = east).</summary>
    public float Yaw { get; private set; }
    public Matrix View { get; private set; }
    public Matrix Projection { get; private set; }
    public Vector3 Eye { get; private set; }

    private Vector3 _focus;
    private float _boom = 1f;

    /// <summary>True where the camera must not be (ground X, Z): outside the player's room.</summary>
    public Func<Vector2, bool>? Blocks { get; set; }

    public Vector2 Forward => new(MathF.Sin(Yaw), MathF.Cos(Yaw));
    public Vector2 Right => new(-MathF.Cos(Yaw), MathF.Sin(Yaw));

    /// <summary>Turns a pad direction (x right, y down) into a direction on the ground relative to the camera.</summary>
    public Vector2 PadToWorld(Vector2 pad) => Right * pad.X - Forward * pad.Y;

    public void Snap(Vector2 player, float floorY, float yaw)
    {
        Yaw = yaw;
        _focus = new Vector3(player.X, floorY, player.Y);
        _boom = FreeBoom();
    }

    public void Update(Vector2 player, float floorY, float playerYaw, float moving, float look, float dt)
    {
        Yaw = MathHelper.WrapAngle(Yaw + look);

        // Swing round behind the player, but not when they walk straight at the camera (that would spin the view).
        float diff = MathHelper.WrapAngle(playerYaw - Yaw);
        if (MathF.Abs(diff) < MathHelper.ToRadians(135f) && MathF.Abs(look) < 1e-4f)
            Yaw = MathHelper.WrapAngle(Yaw + diff * (1f - MathF.Exp(-1.4f * moving * dt)));

        _focus = Vector3.Lerp(_focus, new Vector3(player.X, floorY, player.Y), 1f - MathF.Exp(-10f * dt));

        float free = FreeBoom();
        _boom = free < _boom ? free : _boom + (free - _boom) * (1f - MathF.Exp(-3f * dt));
    }

    /// <summary>How much of the boom (0..1) is clear from the player back to the full distance.</summary>
    private float FreeBoom()
    {
        if (Blocks == null) return 1f;
        var focus = new Vector2(_focus.X, _focus.Z);
        const float step = 0.04f;
        for (float s = step; s <= 1f + 1e-4f; s += step)
            if (Blocks(focus - Forward * (Distance * s)))
                return MathF.Max(0f, s - step);
        return 1f;
    }

    public void UpdateMatrices(float aspectRatio)
    {
        var fwd = new Vector3(Forward.X, 0f, Forward.Y);
        // A short boom (small room) means looking down from higher up; a full one is a low view over the shoulder.
        float t = _boom * _boom;
        Eye = _focus - fwd * (Distance * _boom) + Vector3.Up * MathHelper.Lerp(CloseHeight, Height, t);
        var lookAt = _focus + fwd * MathHelper.Lerp(CloseLookAhead, LookAhead, t) + Vector3.Up * MathHelper.Lerp(CloseLookHeight, LookHeight, t);
        View = Matrix.CreateLookAt(Eye, lookAt, Vector3.Up);
        Projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(FieldOfView), aspectRatio, 0.05f, 140f);
    }
}
