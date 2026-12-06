using Microsoft.Xna.Framework;

namespace Apartment.Rendering;

/// <summary>
/// Soft indoor daylight with a two-band toon ramp, in one place so the mood can be tuned without touching every color.
/// Static scenery bakes it into vertex colors (<see cref="SceneMesh"/>); moving things shade per frame (<see cref="ToonBatch"/>).
/// </summary>
public static class Lighting
{
    /// <summary>Direction toward the main light (daylight through the windows, from the south-east and above).</summary>
    public static readonly Vector3 LightDir = Vector3.Normalize(new Vector3(0.35f, 0.85f, 0.4f));
    private static readonly Vector3 ShadowTint = new(0.72f, 0.70f, 0.78f);
    private static readonly Vector3 RimColor = new(1.0f, 0.96f, 0.88f);

    /// <summary>Warm light inside the apartment.</summary>
    public static readonly Vector3 Apartment = new(1.0f, 0.97f, 0.9f);
    /// <summary>The stairwell: dimmer and greener, under a bare bulb.</summary>
    public static readonly Vector3 Stairwell = new(0.82f, 0.86f, 0.8f);
    /// <summary>Outdoors (the balcony and the yard below).</summary>
    public static readonly Vector3 Outdoors = new(1.0f, 1.0f, 1.0f);

    /// <summary>The toon ramp for one surface point.</summary>
    public static Color Shade(Vector3 baseColor, Vector3 n, Vector3 toEye, float rim)
    {
        float ndl = Vector3.Dot(n, LightDir);
        float lit = SmoothStep(-0.2f, 0.3f, ndl);
        var c = Vector3.Lerp(baseColor * ShadowTint, baseColor, lit);
        c += baseColor * 0.06f * MathF.Max(n.Y, 0f); // bounce from the ceiling
        float edge = 1f - MathF.Abs(Vector3.Dot(n, toEye));
        c = Vector3.Lerp(c, RimColor, SmoothStep(0.55f, 0.92f, edge) * rim);
        return new Color(Vector3.Clamp(c, Vector3.Zero, Vector3.One));
    }

    private static float SmoothStep(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
