using Microsoft.Xna.Framework;

namespace Apartment.World;

/// <summary>A door leaf that swings open and shut. Locked doors (neighbours, the lift) never open.</summary>
public sealed class Door
{
    public const float SwingSeconds = 0.45f;

    public DoorSpec Spec { get; }
    /// <summary>0 shut .. 1 fully open.</summary>
    public float Openness { get; private set; }
    public bool WantsOpen { get; private set; }

    public Door(DoorSpec spec, bool open = false)
    {
        Spec = spec;
        WantsOpen = open && !spec.Locked;
        Openness = WantsOpen ? 1f : 0f;
    }

    /// <summary>A closed (or closing, or barely open) door fills its doorway.</summary>
    public bool Blocking => !WantsOpen || Openness < 0.5f;

    /// <summary>Middle of the doorway on the ground, and the floor height there.</summary>
    public Vector2 Center => Spec.Threshold.Center;

    public void Toggle() { if (!Spec.Locked) WantsOpen = !WantsOpen; }

    public void Update(float dt)
    {
        float target = WantsOpen ? 1f : 0f;
        float step = dt / SwingSeconds;
        Openness = Openness < target ? MathF.Min(target, Openness + step) : MathF.Max(target, Openness - step);
    }

    /// <summary>Leaf rotation about Y: the leaf is modelled along +X from the hinge.</summary>
    public float Angle
    {
        get
        {
            float closed = DirAngle(Spec.Closed), open = DirAngle(Spec.Open);
            float t = Openness * Openness * (3f - 2f * Openness);
            return closed + MathHelper.WrapAngle(open - closed) * t;
        }
    }

    /// <summary>Matrix.CreateRotationY(a) turns +X to (cos a, 0, -sin a).</summary>
    private static float DirAngle(Vector2 d) => MathF.Atan2(-d.Y, d.X);

    public Matrix World => Matrix.CreateRotationY(Angle) * Matrix.CreateTranslation(Spec.Hinge.X, Spec.FloorY, Spec.Hinge.Y);
}
