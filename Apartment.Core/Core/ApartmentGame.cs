using Apartment.Actors;
using Apartment.Core;
using Apartment.Core.Input;
using Apartment.Rendering;
using Apartment.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Apartment;

/// <summary>
/// Apartment: walk around a flat on the 6th floor of a Soviet 9-floor panel building, and its stairwell.
/// Landscape, d-pad on the left, interact on the right. Everything is made in code (no content pipeline); real
/// GLB models replace the placeholders later.
/// </summary>
public class ApartmentGame : Game
{
    /// <summary>When set, a screenshot is saved here at <see cref="CaptureFrame"/> and the game exits (desktop testing).</summary>
    public string? CapturePath { get; init; }
    public int CaptureFrame { get; init; } = 90;
    /// <summary>Camera straight above the whole floor, to compare with docs/plan.png (desktop testing).</summary>
    public bool PlanView { get; init; }
    /// <summary>Show the NPC grid (free cells green) in the plan view (desktop testing).</summary>
    public bool ShowNav { get; init; }
    /// <summary>Start with all the apartment's doors open (desktop testing).</summary>
    public bool OpenAllDoors { get; init; }
    /// <summary>Start in this room (see <see cref="FloorPlan.NamedSpot"/>), or at <see cref="SpawnX"/>, <see cref="SpawnZ"/>.</summary>
    public string? SpawnRoom { get; init; }
    public float? SpawnX { get; init; }
    public float? SpawnZ { get; init; }
    public float? SpawnYawDegrees { get; init; }

    private static readonly Color Sky = new(172, 198, 220);

    private readonly GraphicsDeviceManager _graphics;
    private BasicEffect _effect = null!;
    private SpriteBatch _spriteBatch = null!;
    private Hud _hud = null!;
    private Level _level = null!;
    private Player _player = null!;
    private readonly PlayerModel _playerModel = new();
    private readonly ToonBatch _playerBatch = new(), _playerOutline = new();
    private readonly TouchControls _controls = new();
    private readonly FollowCamera _camera = new();
    private static readonly RasterizerState CullFrontFaces = new() { CullMode = CullMode.CullClockwiseFace };

    private SceneMesh? _navOverlay;
    private Room _room = FloorPlan.Hall;
    private Door? _target;
    private string? _message;
    private float _messageTime;
    private int _frame;

    public ApartmentGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef,
            // MSAA on desktop only: some GL drivers refuse it and MonoGame then fails to create the device.
            PreferMultiSampling = !OperatingSystem.IsAndroid() && Environment.GetEnvironmentVariable("APARTMENT_NO_MSAA") == null,
            PreferredDepthStencilFormat = DepthFormat.Depth24,
            SupportedOrientations = DisplayOrientation.LandscapeLeft | DisplayOrientation.LandscapeRight,
        };
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
            _graphics.IsFullScreen = true;
        else
        {
            _graphics.PreferredBackBufferWidth = 1280;
            _graphics.PreferredBackBufferHeight = 720;
            Window.AllowUserResizing = true;
        }
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        // Let the mouse act as a finger on desktop (needs the window, so not in the constructor).
        Microsoft.Xna.Framework.Input.Touch.TouchPanel.EnableMouseTouchPoint = true;
        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _effect = new BasicEffect(GraphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false,
            TextureEnabled = false,
            // The yard and the far building fade a little into the haze.
            FogEnabled = true,
            FogColor = Sky.ToVector3(),
            FogStart = 30f,
            FogEnd = 130f,
        };
        _hud = new Hud(GraphicsDevice);
        _level = new Level(OpenAllDoors);
        _level.Build(GraphicsDevice);

        if (ShowNav) _navOverlay = BuildNavOverlay(_level.Nav);

        var (at, y) = SpawnRoom != null && FloorPlan.NamedSpot(SpawnRoom) is { } spot ? spot : (FloorPlan.Spawn, 0f);
        if (SpawnX is { } sx && SpawnZ is { } sz)
        {
            at = new Vector2(sx, sz);
            y = _level.Walk.HeightAt(sx, sz, 0f) ?? _level.Walk.HeightAt(sx, sz, -FloorPlan.HalfLanding) ?? _level.Walk.HeightAt(sx, sz, FloorPlan.HalfLanding) ?? 0f;
        }
        float yaw = SpawnYawDegrees is { } deg ? MathHelper.ToRadians(deg) : FloorPlan.SpawnYaw;
        _player = new Player(at, y, yaw);
        _room = FloorPlan.RoomAt(at.X, at.Y) ?? FloorPlan.Hall;
        _camera.Blocks = p => !CameraSpace(_room).Any(a => a.Grow(-0.1f).Contains(p));
        _camera.Snap(at, y, yaw);
        _camera.UpdateMatrices(GraphicsDevice.Viewport.AspectRatio);
    }

    protected override void Update(GameTime gameTime)
    {
        float dt = CapturePath != null ? 1f / 60f : MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
        var vp = GraphicsDevice.Viewport;
        _controls.Update(dt, vp.Width, vp.Height);

        var dir = _controls.Direction == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(_camera.PadToWorld(_controls.Direction));
        _player.Update(dir, dt, _level.Walk);
        _level.Update(dt);
        if (FloorPlan.RoomAt(_player.Position.X, _player.Position.Y) is { } room) _room = room;

        _target = Interaction.Find(_level.Doors, _player);
        if (_controls.InteractPressed && _target != null) Use(_target);
        _messageTime = MathF.Max(0f, _messageTime - dt);

        _camera.Update(_player.Position, _player.Y, _player.Yaw, _player.Moving, _controls.LookDelta, dt);
        _camera.UpdateMatrices(vp.AspectRatio);
        if (!PlanView) _level.UpdateCutaway(_camera.Eye, new Vector3(_player.Position.X, _player.Y, _player.Position.Y), dt);
        base.Update(gameTime);
    }

    /// <summary>
    /// Where the camera may go: anywhere inside the apartment (walls between it and the player fade out), or anywhere in
    /// the stairwell. It never goes outside the building or into the neighbours' flats.
    /// </summary>
    private static IEnumerable<Rect> CameraSpace(Room room) =>
        room.Zone == Zone.Stairwell ? room.Areas : new[] { FloorPlan.R(0f, 0f, 6.16f, 6.25f) };

    private void Use(Door door)
    {
        if (door.Spec.Kind == DoorKind.Lift) Say("The lift is out of order");
        else if (door.Spec.Locked) Say("Locked");
        else if (door.WantsOpen && door.Spec.Threshold.Overlaps(_player.Position, Player.Radius)) Say("Step out of the doorway");
        else door.Toggle();
    }

    private void Say(string message)
    {
        _message = message;
        _messageTime = 2f;
    }

    protected override void Draw(GameTime gameTime)
    {
        var device = GraphicsDevice;
        device.Clear(Sky);
        device.DepthStencilState = DepthStencilState.Default;
        device.BlendState = BlendState.Opaque;
        device.RasterizerState = RasterizerState.CullCounterClockwise;

        if (PlanView)
        {
            // Straight down, north at the top, like docs/plan.png.
            const float spanZ = 13.6f * FloorPlan.Scale;
            var center = new Vector3(1.75f, 0f, 6.0f) * FloorPlan.Scale;
            _effect.View = Matrix.CreateLookAt(center + Vector3.Up * 60f, center, -Vector3.UnitZ);
            _effect.Projection = Matrix.CreateOrthographic(spanZ * device.Viewport.AspectRatio, spanZ, 1f, 200f);
            _effect.FogEnabled = false;
        }
        else
        {
            _effect.View = _camera.View;
            _effect.Projection = _camera.Projection;
        }

        _level.DrawSolid(device, _effect, _player.Y);
        _navOverlay?.Draw(device, _effect, 0.55f);

        // The player: outline hull (front faces culled), then the shaded body.
        var eye = PlanView ? new Vector3(_player.Position.X, 60f, _player.Position.Y) : _camera.Eye;
        _playerBatch.Clear();
        _playerOutline.Clear();
        _playerModel.Draw(_playerBatch, _playerOutline, _player, eye, LevelBuilder.TintFor(_room.Zone));
        _effect.World = Matrix.Identity;
        device.RasterizerState = CullFrontFaces;
        _playerOutline.Draw(device, _effect);
        device.RasterizerState = RasterizerState.CullCounterClockwise;
        _playerBatch.Draw(device, _effect);
        _level.DrawFaded(device, _effect, _player.Y);

        if (!PlanView)
        {
            string? prompt = _target == null ? null : _target.Spec.Kind == DoorKind.Lift ? "CALL" : _target.WantsOpen ? "CLOSE" : "OPEN";
            _hud.Draw(_spriteBatch, _controls, prompt, _room.Name, _message, Math.Clamp(_messageTime / 0.4f, 0f, 1f), device.Viewport.Width, device.Viewport.Height);
        }

        base.Draw(gameTime);

        if (CapturePath != null && ++_frame == CaptureFrame)
        {
            SaveScreenshot(CapturePath);
            Exit();
        }
    }

    /// <summary>The NPC grid's free cells as green strips just above the floor.</summary>
    private SceneMesh BuildNavOverlay(NavGrid nav)
    {
        var m = new SceneMesh();
        float h = NavGrid.CellSize;
        for (int j = 0; j < nav.Height; j++)
            for (int i = 0; i < nav.Width; i++)
            {
                if (!nav.IsFree(i, j)) continue;
                int start = i;
                while (i + 1 < nav.Width && nav.IsFree(i + 1, j)) i++;
                var a = nav.CellCenter(start, j) - new Vector2(h / 2f);
                var b = nav.CellCenter(i, j) + new Vector2(h / 2f);
                m.Floor(a.X, a.Y, b.X, b.Y, 0.03f, new Color(60, 200, 90), lit: false);
            }
        m.Upload(GraphicsDevice);
        return m;
    }

    private void SaveScreenshot(string path)
    {
        int w = GraphicsDevice.PresentationParameters.BackBufferWidth;
        int h = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var data = new Color[w * h];
        GraphicsDevice.GetBackBufferData(data);
        using var tex = new Texture2D(GraphicsDevice, w, h);
        tex.SetData(data);
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir != null) Directory.CreateDirectory(dir);
        using var stream = File.Create(path);
        tex.SaveAsPng(stream, w, h);
    }

    protected override void UnloadContent()
    {
        _level?.Dispose();
        _navOverlay?.Dispose();
        _hud?.Dispose();
        base.UnloadContent();
    }
}
