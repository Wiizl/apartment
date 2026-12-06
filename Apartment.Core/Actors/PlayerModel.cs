using Apartment.Rendering;
using Microsoft.Xna.Framework;

namespace Apartment.Actors;

/// <summary>
/// Placeholder person made of smooth toon parts (1.72 m tall, drawn at <see cref="Player.ModelScale"/>), swinging arms and legs while walking.
/// A rigged GLB character replaces it later.
/// </summary>
public sealed class PlayerModel
{
    private static readonly Color Skin = new(232, 196, 166), Hair = new(84, 58, 40), Shirt = new(78, 104, 146);
    private static readonly Color Trousers = new(58, 60, 70), Shoes = new(40, 34, 32);
    private static readonly Color Outline = new(24, 20, 22);
    private const float OutlineWidth = 0.012f;

    private readonly ToonMesh _sphere = ToonMesh.Sphere(14, 10);
    private readonly ToonMesh _tube = ToonMesh.Tube(10, 1f, 1f);
    private readonly ToonMesh _torso = ToonMesh.Tube(12, 0.86f, 1f);

    public void Draw(ToonBatch main, ToonBatch outline, Player p, Vector3 eye, Vector3 tint)
    {
        var place = Matrix.CreateScale(Player.ModelScale) * Matrix.CreateRotationY(p.Yaw) * Matrix.CreateTranslation(p.Position.X, p.Y, p.Position.Y);
        float swing = MathF.Sin(p.WalkPhase) * 0.45f * p.Moving;
        float bob = MathF.Abs(MathF.Cos(p.WalkPhase)) * 0.025f * p.Moving;

        void Part(ToonMesh mesh, Matrix local, Color color)
        {
            var world = local * Matrix.CreateTranslation(0, bob, 0) * place;
            main.AddLit(mesh, world, color, eye, tint);
            outline.AddOutline(mesh, world, OutlineWidth, Outline);
        }

        // Legs swing from the hips, arms from the shoulders, opposite to each other.
        foreach (float side in new[] { -1f, 1f })
        {
            float a = swing * side;
            var hip = new Vector3(side * 0.095f, 0.86f, 0f);
            var foot = hip + new Vector3(0, -0.8f * MathF.Cos(a), 0.8f * MathF.Sin(a));
            Part(_tube, ToonMesh.Segment(hip, foot, 0.075f), Trousers);
            Part(_sphere, Matrix.CreateScale(0.06f, 0.045f, 0.12f) * Matrix.CreateTranslation(foot + new Vector3(0, 0.0f, 0.05f)), Shoes);

            var shoulder = new Vector3(side * 0.235f, 1.38f, 0f);
            var hand = shoulder + new Vector3(side * 0.03f, -0.6f * MathF.Cos(a * 0.8f), -0.6f * MathF.Sin(a * 0.8f));
            Part(_tube, ToonMesh.Segment(shoulder, hand, 0.052f), Shirt);
            Part(_sphere, Matrix.CreateScale(0.05f) * Matrix.CreateTranslation(hand), Skin);
        }

        Part(_torso, Matrix.CreateScale(0.2f, 0.3f, 0.13f) * Matrix.CreateTranslation(0, 1.14f, 0), Shirt);
        Part(_sphere, Matrix.CreateScale(0.205f, 0.09f, 0.135f) * Matrix.CreateTranslation(0, 1.42f, 0), Shirt);   // shoulders
        Part(_tube, Matrix.CreateScale(0.05f, 0.06f, 0.05f) * Matrix.CreateTranslation(0, 1.5f, 0), Skin);        // neck
        Part(_sphere, Matrix.CreateScale(0.105f, 0.125f, 0.115f) * Matrix.CreateTranslation(0, 1.62f, 0.005f), Skin);
        Part(_sphere, Matrix.CreateScale(0.11f, 0.08f, 0.115f) * Matrix.CreateTranslation(0, 1.69f, -0.015f), Hair);
        Part(_sphere, Matrix.CreateScale(0.018f, 0.025f, 0.02f) * Matrix.CreateTranslation(0, 1.61f, 0.118f), Skin); // nose: shows which way they face
    }
}
