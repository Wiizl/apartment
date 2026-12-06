using Apartment.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Apartment.World;

/// <summary>The built 6th floor: geometry in visibility layers, the doors, and the walk map.</summary>
public sealed class Level : IDisposable
{
    public IReadOnlyList<Door> Doors { get; }
    public WalkMap Walk { get; }

    private readonly SortedDictionary<float, SceneMesh> _layers = new();
    private readonly Dictionary<Door, SceneMesh> _doorMeshes = new();

    public Level(bool openDoors = false)
    {
        Doors = FloorPlan.Doors.Select(d => new Door(d, openDoors)).ToList();
        Walk = new WalkMap(FloorPlan.Surfaces(), Doors);
    }

    public void Build(GraphicsDevice device)
    {
        LevelBuilder.Build(Layer);
        foreach (var m in _layers.Values) m.Upload(device);
        foreach (var d in Doors)
        {
            var mesh = LevelBuilder.BuildDoor(d.Spec);
            mesh.Upload(device);
            _doorMeshes[d] = mesh;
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
    /// How solid a layer is drawn for a player standing at height <paramref name="viewerY"/>: layers more than about
    /// 1.5 m above the player's floor fade out, so the camera above the player's head always sees them.
    /// </summary>
    public static float LayerAlpha(float layerBase, float viewerY) =>
        layerBase <= LevelBuilder.Always ? 1f : Math.Clamp(1f - (layerBase - (viewerY + 1.5f)) / 0.5f, 0f, 1f);

    public void Draw(GraphicsDevice device, BasicEffect effect, float viewerY)
    {
        // Solid layers first, then the ones fading in or out.
        foreach (var (key, mesh) in _layers)
            if (LayerAlpha(key, viewerY) > 0.99f) mesh.Draw(device, effect);
        foreach (var (door, mesh) in _doorMeshes)
            mesh.Draw(device, effect, LayerAlpha(door.Spec.FloorY < 0 ? LevelBuilder.Always : LevelBuilder.Floor6, viewerY), door.World);
        foreach (var (key, mesh) in _layers)
        {
            float a = LayerAlpha(key, viewerY);
            if (a is > 0.01f and <= 0.99f) mesh.Draw(device, effect, a);
        }
    }

    public void Dispose()
    {
        foreach (var m in _layers.Values) m.Dispose();
        foreach (var m in _doorMeshes.Values) m.Dispose();
    }
}
