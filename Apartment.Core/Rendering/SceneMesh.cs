using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Apartment.Rendering;

/// <summary>
/// Static low-poly geometry with toon shading baked into vertex colors, plus a dark outline hull.
/// Built on the CPU, then uploaded once; each mesh is two draw calls.
/// Triangles wind clockwise seen from outside (MonoGame's front face). The outline hull is drawn with
/// front faces culled, so only its back faces show as a thin dark rim around the object.
/// </summary>
public sealed class SceneMesh : IDisposable
{
    public static readonly Color OutlineColor = new(28, 24, 26);
    public const float OutlineWidth = 0.012f;

    private readonly List<VertexPositionColor> _main = new(), _outline = new();
    private VertexBuffer? _mainBuffer, _outlineBuffer;
    private int _mainTris, _outlineTris;
    private static readonly RasterizerState CullFrontFaces = new() { CullMode = CullMode.CullClockwiseFace };

    /// <summary>Multiplies the shaded color of everything added while it is set (not unlit surfaces, nor outlines).</summary>
    public Vector3 Tint = Vector3.One;

    /// <summary>
    /// Applied to every position added while it is set (a uniform scale and a move only: normals are not changed).
    /// Lets scenery be written in plan meters and placed in world meters.
    /// </summary>
    public Matrix Transform = Matrix.Identity;

    public int TriangleCount => (_main.Count + _outline.Count) / 3 + _mainTris + _outlineTris;
    public bool IsEmpty => _main.Count == 0 && _mainTris == 0;

    // ---- Building ------------------------------------------------------------------------------

    /// <summary>A shaded triangle facing <paramref name="normal"/>.</summary>
    public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color, bool lit = true) =>
        Add(_main, a, b, c, normal, lit ? Shade(color, normal) : color);

    /// <summary>A shaded quad (corners in loop order) facing <paramref name="normal"/>.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color, bool lit = true)
    {
        var shaded = lit ? Shade(color, normal) : color;
        Add(_main, a, b, c, normal, shaded);
        Add(_main, a, c, d, normal, shaded);
    }

    /// <summary>Flat quad facing up at height <paramref name="y"/>.</summary>
    public void Floor(float x0, float z0, float x1, float z1, float y, Color color, bool lit = true) =>
        Quad(new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1), Vector3.Up, color, lit);

    /// <summary>Axis-aligned box. The bottom face is skipped unless <paramref name="bottom"/> is set.</summary>
    public void Box(Vector3 min, Vector3 max, Color color, bool outline = true, bool lit = true, bool bottom = false)
    {
        AddBoxFaces(_main, min, max, color, lit, skipBottom: !bottom);
        if (outline)
            AddBoxFaces(_outline, min - new Vector3(OutlineWidth), max + new Vector3(OutlineWidth), OutlineColor, false, skipBottom: false);
    }

    /// <summary>Only the dark outline hull of a box (for boxes whose faces are added one by one).</summary>
    public void BoxOutline(Vector3 min, Vector3 max) =>
        AddBoxFaces(_outline, min - new Vector3(OutlineWidth), max + new Vector3(OutlineWidth), OutlineColor, false, skipBottom: false);

    /// <summary>A round bar from <paramref name="a"/> to <paramref name="b"/> (railings, legs).</summary>
    public void Rod(ToonMesh tube, Vector3 a, Vector3 b, float radius, Color color, bool outline = true)
    {
        if ((b - a).LengthSquared() < 1e-8f) return;
        AddSmooth(tube, ToonMesh.Segment(a, b, radius), color, outline);
    }

    /// <summary>Smooth ellipsoid (optionally rotated about Y) with per-vertex toon shading and a normal-pushed outline.</summary>
    public void Ellipsoid(ToonMesh sphere, Vector3 center, Vector3 radii, Color color, float yaw = 0f, bool outline = true)
    {
        var world = Matrix.CreateScale(radii) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(center);
        AddSmooth(sphere, world, color, outline);
    }

    /// <summary>Any smooth mesh placed with <paramref name="world"/>.</summary>
    public void AddSmooth(ToonMesh mesh, Matrix world, Color color, bool outline = true)
    {
        var normalMatrix = Matrix.Transpose(Matrix.Invert(world));
        for (int i = 0; i < mesh.Positions.Count; i++)
        {
            var p = Vector3.Transform(Vector3.Transform(mesh.Positions[i], world), Transform);
            var n = Vector3.Normalize(Vector3.TransformNormal(mesh.Normals[i], normalMatrix));
            _main.Add(new VertexPositionColor(p, Shade(color, n)));
            if (outline) _outline.Add(new VertexPositionColor(p + n * OutlineWidth * Transform.M11, OutlineColor));
        }
    }

    // ---- GPU -----------------------------------------------------------------------------------

    public void Upload(GraphicsDevice device)
    {
        _mainBuffer?.Dispose();
        _outlineBuffer?.Dispose();
        (_mainBuffer, _mainTris) = ToBuffer(device, _main);
        (_outlineBuffer, _outlineTris) = ToBuffer(device, _outline);
        _main.Clear();
        _outline.Clear();
    }

    /// <summary>Draws the outline then the surfaces. While see-through (<paramref name="alpha"/> &lt; 1) the outline is skipped.</summary>
    public void Draw(GraphicsDevice device, BasicEffect effect, float alpha = 1f, Matrix? world = null)
    {
        if (alpha <= 0.01f) return;
        bool solid = alpha > 0.99f;
        effect.World = world ?? Matrix.Identity;
        if (solid && _outlineBuffer != null)
        {
            device.BlendState = BlendState.Opaque;
            device.RasterizerState = CullFrontFaces;
            effect.Alpha = 1f;
            DrawBuffer(device, effect, _outlineBuffer, _outlineTris);
        }
        if (_mainBuffer != null)
        {
            // BasicEffect leaves vertex colors straight (not premultiplied), so blend non-premultiplied.
            device.BlendState = solid ? BlendState.Opaque : BlendState.NonPremultiplied;
            device.RasterizerState = RasterizerState.CullCounterClockwise;
            effect.Alpha = solid ? 1f : alpha;
            DrawBuffer(device, effect, _mainBuffer, _mainTris);
        }
        effect.Alpha = 1f;
        effect.World = Matrix.Identity;
        device.BlendState = BlendState.Opaque;
        device.RasterizerState = RasterizerState.CullCounterClockwise;
    }

    private static void DrawBuffer(GraphicsDevice device, Effect effect, VertexBuffer buffer, int tris)
    {
        device.SetVertexBuffer(buffer);
        foreach (var pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawPrimitives(PrimitiveType.TriangleList, 0, tris);
        }
    }

    private static (VertexBuffer?, int) ToBuffer(GraphicsDevice device, List<VertexPositionColor> verts)
    {
        if (verts.Count == 0) return (null, 0);
        var vb = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.WriteOnly);
        vb.SetData(verts.ToArray());
        return (vb, verts.Count / 3);
    }

    public void Dispose()
    {
        _mainBuffer?.Dispose();
        _outlineBuffer?.Dispose();
    }

    // ---- Helpers -------------------------------------------------------------------------------

    private Color Shade(Color c, Vector3 n) =>
        new(Lighting.Shade(c.ToVector3(), n, Vector3.Up, 0f).ToVector3() * Tint);

    private void Add(List<VertexPositionColor> list, Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color)
    {
        a = Vector3.Transform(a, Transform); b = Vector3.Transform(b, Transform); c = Vector3.Transform(c, Transform);
        // Clockwise from outside: the right-handed cross product points inward.
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f) (b, c) = (c, b);
        list.Add(new VertexPositionColor(a, color));
        list.Add(new VertexPositionColor(b, color));
        list.Add(new VertexPositionColor(c, color));
    }

    private void AddBoxFaces(List<VertexPositionColor> list, Vector3 min, Vector3 max, Color color, bool lit, bool skipBottom)
    {
        Vector3[] c =
        {
            new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z), new(max.X, min.Y, max.Z), new(min.X, min.Y, max.Z),
            new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z),
        };
        void F(int a, int b, int d, int e, Vector3 n)
        {
            var col = lit ? Shade(color, n) : color;
            Add(list, c[a], c[b], c[d], n, col);
            Add(list, c[a], c[d], c[e], n, col);
        }
        F(4, 5, 6, 7, Vector3.Up);
        if (!skipBottom) F(0, 1, 2, 3, Vector3.Down);
        F(0, 1, 5, 4, -Vector3.UnitZ);
        F(3, 2, 6, 7, Vector3.UnitZ);
        F(0, 3, 7, 4, -Vector3.UnitX);
        F(1, 2, 6, 5, Vector3.UnitX);
    }
}
