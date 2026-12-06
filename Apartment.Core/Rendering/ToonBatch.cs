using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Apartment.Rendering;

/// <summary>
/// Collects toon-shaded triangles on the CPU each frame (for moving things such as the player) and draws them with
/// MonoGame's BasicEffect. Outlines use the "inverted hull" trick: a copy pushed out along the normals, drawn dark
/// with its front faces culled.
/// </summary>
public sealed class ToonBatch
{
    private VertexPositionColor[] _vertices = new VertexPositionColor[3 * 4096];
    private int _count;

    public void Clear() => _count = 0;

    /// <summary>Transforms and shades a mesh. <paramref name="rim"/> is the strength of the edge light.</summary>
    public void AddLit(ToonMesh mesh, in Matrix world, Color color, Vector3 eye, Vector3 tint, float rim = 0.15f)
    {
        var normalMatrix = Matrix.Transpose(Matrix.Invert(world));
        var baseColor = color.ToVector3();
        Ensure(mesh.Positions.Count);
        for (int i = 0; i < mesh.Positions.Count; i++)
        {
            var p = Vector3.Transform(mesh.Positions[i], world);
            var n = Vector3.Normalize(Vector3.TransformNormal(mesh.Normals[i], normalMatrix));
            var c = Lighting.Shade(baseColor, n, Vector3.Normalize(eye - p), rim).ToVector3() * tint;
            _vertices[_count++] = new VertexPositionColor(p, new Color(c));
        }
    }

    /// <summary>Adds the mesh pushed out by <paramref name="width"/> along its normals, in one flat color.</summary>
    public void AddOutline(ToonMesh mesh, in Matrix world, float width, Color color)
    {
        var normalMatrix = Matrix.Transpose(Matrix.Invert(world));
        Ensure(mesh.Positions.Count);
        for (int i = 0; i < mesh.Positions.Count; i++)
        {
            var p = Vector3.Transform(mesh.Positions[i], world);
            var n = Vector3.Normalize(Vector3.TransformNormal(mesh.Normals[i], normalMatrix));
            _vertices[_count++] = new VertexPositionColor(p + n * width, color);
        }
    }

    public void Draw(GraphicsDevice device, Effect effect)
    {
        if (_count == 0) return;
        foreach (var pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, _count / 3);
        }
    }

    private void Ensure(int more)
    {
        if (_count + more > _vertices.Length)
            Array.Resize(ref _vertices, Math.Max(_vertices.Length * 2, _count + more));
    }
}
