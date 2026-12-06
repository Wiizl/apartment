using Apartment.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Apartment.World;

/// <summary>The built 6th floor: geometry in visibility layers, the doors, and the walk map.</summary>
public sealed class Level : IDisposable
{
    public IReadOnlyList<Door> Doors { get; }
    public WalkMap Walk { get; }
    /// <summary>The grid NPCs path on: the main apartment only.</summary>
    public NavGrid Nav { get; }

    private readonly SortedDictionary<float, SceneMesh> _layers = new();
    private readonly Dictionary<Door, SceneMesh> _doorMeshes = new();
    private readonly List<(Wall wall, SceneMesh mesh)> _walls = new();
    private readonly Dictionary<Wall, float> _wallAlpha = new();
    private readonly Dictionary<Wall, SceneMesh> _glass = new();
    private readonly Dictionary<Door, float> _doorAlpha = new();

    /// <summary>How see-through a wall or door gets while it stands between the camera and the player.</summary>
    public const float CutawayAlpha = 0.18f;
    /// <summary>How solid window panes are: mostly see-through, with a hint of blue.</summary>
    public const float GlassAlpha = 0.3f;

    public Level(bool openDoors = false)
    {
        Doors = FloorPlan.Doors.Select(d => new Door(d, openDoors)).ToList();
        Walk = new WalkMap(FloorPlan.Surfaces(), Doors);
        Nav = new NavGrid(Doors);
    }

    public void Build(GraphicsDevice device)
    {
        LevelBuilder.Build(Layer, w =>
        {
            var mesh = new SceneMesh();
            _walls.Add((w, mesh));
            _wallAlpha[w] = 1f;
            return mesh;
        }, w =>
        {
            if (!_glass.TryGetValue(w, out var mesh)) _glass[w] = mesh = new SceneMesh();
            return mesh;
        });
        foreach (var m in _layers.Values) m.Upload(device);
        foreach (var (_, m) in _walls) m.Upload(device);
        foreach (var m in _glass.Values) m.Upload(device);
        foreach (var d in Doors)
        {
            var mesh = LevelBuilder.BuildDoor(d.Spec);
            mesh.Upload(device);
            _doorMeshes[d] = mesh;
            _doorAlpha[d] = 1f;
        }
    }

    private SceneMesh Layer(float layerBase)
    {
        if (!_layers.TryGetValue(layerBase, out var m)) _layers[layerBase] = m = new SceneMesh();
        return m;
    }

    public void Update(float dt)
    {
        foreach (var d in Doors) d.Update(dt);
    }

    /// <summary>
    /// Fades the walls and door leaves that stand between the camera and the player (the cutaway view), and brings the
    /// rest back. Only pieces that reach above the line of sight count, so low parapets stay.
    /// </summary>
    public void UpdateCutaway(Vector3 eye, Vector3 player, float dt)
    {
        float k = 1f - MathF.Exp(-10f * dt);
        var from = new Vector2(eye.X, eye.Z);
        var to = new Vector2(player.X, player.Z);
        // Stop a little short of the player, so the wall they stand against stays.
        var dir = to - from;
        float len = dir.Length();
        if (len > 0.3f) to = from + dir * ((len - 0.25f) / len);

        foreach (var (w, _) in _walls)
        {
            // Also fade a wall right beside the camera, which would otherwise fill half the screen.
            bool between = len > 0.3f && w.Top > player.Y + 1.2f && w.Bottom < eye.Y
                && (SegmentHits(from, to, w.Area.Grow(0.02f)) || w.Area.Overlaps(from, 0.45f));
            _wallAlpha[w] += ((between ? CutawayAlpha : 1f) - _wallAlpha[w]) * k;
        }
        foreach (var d in Doors)
        {
            var leaf = new Vector2(MathF.Cos(d.Angle), -MathF.Sin(d.Angle)) * d.Spec.Width;
            var a = d.Spec.Hinge;
            var r = new Rect(MathF.Min(a.X, a.X + leaf.X) - 0.03f, MathF.Min(a.Y, a.Y + leaf.Y) - 0.03f, MathF.Max(a.X, a.X + leaf.X) + 0.03f, MathF.Max(a.Y, a.Y + leaf.Y) + 0.03f);
            bool between = len > 0.3f && MathF.Abs(d.Spec.FloorY - player.Y) < 1f && SegmentHits(from, to, r);
            _doorAlpha[d] += ((between ? CutawayAlpha : 1f) - _doorAlpha[d]) * k;
        }
    }

    /// <summary>True if the segment from <paramref name="a"/> to <paramref name="b"/> crosses the rectangle (slab test).</summary>
    public static bool SegmentHits(Vector2 a, Vector2 b, Rect r)
    {
        float t0 = 0f, t1 = 1f;
        var d = b - a;
        if (!Clip(-d.X, a.X - r.X0) || !Clip(d.X, r.X1 - a.X) || !Clip(-d.Y, a.Y - r.Z0) || !Clip(d.Y, r.Z1 - a.Y)) return false;
        return t0 <= t1;

        bool Clip(float p, float q)
        {
            if (MathF.Abs(p) < 1e-7f) return q >= 0f;
            float t = q / p;
            if (p < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
            return true;
        }
    }

    /// <summary>
    /// How solid a layer is drawn for a player standing at height <paramref name="viewerY"/>: layers more than about
    /// 1.5 m above the player's floor fade out, so the camera above the player's head always sees them.
    /// </summary>
    public static float LayerAlpha(float layerBase, float viewerY) =>
        layerBase <= LevelBuilder.Always ? 1f : Math.Clamp(1f - (layerBase - (viewerY + 1.5f)) / 0.5f, 0f, 1f);

    /// <summary>Everything solid. Draw the player after this, then <see cref="DrawFaded"/>.</summary>
    public void DrawSolid(GraphicsDevice device, BasicEffect effect, float viewerY)
    {
        foreach (var (key, mesh) in _layers)
            if (LayerAlpha(key, viewerY) > 0.99f) mesh.Draw(device, effect);
        foreach (var (w, mesh) in _walls)
            if (_wallAlpha[w] > 0.99f) mesh.Draw(device, effect);
        foreach (var (door, mesh) in _doorMeshes)
            if (DoorAlpha(door, viewerY) > 0.99f) mesh.Draw(device, effect, 1f, door.World);
    }

    /// <summary>Layers fading out overhead, walls cut away in front of the player and window panes: see-through, drawn last.</summary>
    public void DrawFaded(GraphicsDevice device, BasicEffect effect, float viewerY)
    {
        // Read the depth buffer but don't write it, so faded pieces never hide what is behind them.
        device.DepthStencilState = DepthStencilState.DepthRead;
        foreach (var (key, mesh) in _layers)
        {
            float a = LayerAlpha(key, viewerY);
            if (a is > 0.01f and <= 0.99f) mesh.Draw(device, effect, a);
        }
        foreach (var (w, mesh) in _walls)
            if (_wallAlpha[w] <= 0.99f) mesh.Draw(device, effect, _wallAlpha[w]);
        foreach (var (door, mesh) in _doorMeshes)
        {
            float a = DoorAlpha(door, viewerY);
            if (a <= 0.99f) mesh.Draw(device, effect, a, door.World);
        }
        // Window panes last, so whatever is behind them (the yard, the room across) shows through.
        foreach (var (w, mesh) in _glass)
            mesh.Draw(device, effect, GlassAlpha * _wallAlpha[w]);
        device.DepthStencilState = DepthStencilState.Default;
    }

    private float DoorAlpha(Door d, float viewerY) =>
        MathF.Min(_doorAlpha[d], LayerAlpha(LevelBuilder.LayerFor(d.Spec.FloorY, landing: true), viewerY));

    public void Dispose()
    {
        foreach (var (_, m) in _walls) m.Dispose();
        foreach (var m in _glass.Values) m.Dispose();
        foreach (var m in _layers.Values) m.Dispose();
        foreach (var m in _doorMeshes.Values) m.Dispose();
    }
}
