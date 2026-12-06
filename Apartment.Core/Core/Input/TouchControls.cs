using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace Apartment.Core.Input;

/// <summary>
/// The on-screen controls, always visible in landscape:
/// <list type="bullet">
/// <item>D-pad (bottom left): eight directions, relative to the camera (up = away from the camera).</item>
/// <item>Interact button (bottom right): lit when there is something to use in front of the player (a door).</item>
/// <item>Dragging anywhere else on the right side of the screen turns the camera.</item>
/// </list>
/// More buttons can sit above the interact button later. On desktop the mouse acts as a finger; WASD / arrows move,
/// E or Space interacts, Q / R turn the camera.
/// </summary>
public sealed class TouchControls
{
    /// <summary>Unit direction on the d-pad (x right, y down = toward the camera), or zero.</summary>
    public Vector2 Direction { get; private set; }
    /// <summary>The interact button went down this frame.</summary>
    public bool InteractPressed { get; private set; }
    /// <summary>The interact button is being held (for drawing it pressed).</summary>
    public bool InteractHeld => _buttonTouch != -1 || _keyInteractHeld;
    /// <summary>Camera turn requested this frame, in radians (positive turns the view to the right).</summary>
    public float LookDelta { get; private set; }

    // Layout, in screen pixels (recomputed every frame so rotation and resizing just work).
    public Vector2 PadCenter { get; private set; }
    public float PadRadius { get; private set; }
    public Vector2 ButtonCenter { get; private set; }
    public float ButtonRadius { get; private set; }

    /// <summary>Scripted d-pad for automated checks: time → direction (pad space), or null for real input.</summary>
    public Func<float, Vector2>? Script { get; set; }

    private int _padTouch = -1, _buttonTouch = -1, _lookTouch = -1;
    private Vector2 _lastLook;
    private bool _keyInteractHeld;
    private KeyboardState _prevKeys;
    private float _time;

    public void Update(float dt, int screenWidth, int screenHeight)
    {
        _time += dt;
        PadRadius = screenHeight * 0.16f;
        PadCenter = new Vector2(PadRadius * 1.55f, screenHeight - PadRadius * 1.45f);
        ButtonRadius = screenHeight * 0.1f;
        ButtonCenter = new Vector2(screenWidth - ButtonRadius * 1.7f, screenHeight - ButtonRadius * 2.0f);
        LookDelta = 0f;
        InteractPressed = false;

        var pad = Vector2.Zero;
        var touches = TouchPanel.GetState();
        foreach (var t in touches)
        {
            bool down = t.State is TouchLocationState.Pressed or TouchLocationState.Moved;
            if (t.State == TouchLocationState.Pressed)
            {
                // Generous grab areas: thumbs are imprecise.
                if (_padTouch == -1 && Vector2.Distance(t.Position, PadCenter) < PadRadius * 1.6f) _padTouch = t.Id;
                else if (_buttonTouch == -1 && Vector2.Distance(t.Position, ButtonCenter) < ButtonRadius * 1.4f) { _buttonTouch = t.Id; InteractPressed = true; }
                else if (_lookTouch == -1 && t.Position.X > screenWidth * 0.4f) { _lookTouch = t.Id; _lastLook = t.Position; }
            }

            if (t.Id == _padTouch)
            {
                if (down) pad = (t.Position - PadCenter) / PadRadius;
                else _padTouch = -1;
            }
            else if (t.Id == _buttonTouch)
            {
                if (!down) _buttonTouch = -1;
            }
            else if (t.Id == _lookTouch)
            {
                if (down)
                {
                    LookDelta += (t.Position.X - _lastLook.X) / screenWidth * MathF.PI * 1.4f;
                    _lastLook = t.Position;
                }
                else _lookTouch = -1;
            }
        }
        // Forget touches that vanished without a release (e.g. the app was paused mid-drag).
        if (!Contains(touches, _padTouch)) _padTouch = -1;
        if (!Contains(touches, _buttonTouch)) _buttonTouch = -1;
        if (!Contains(touches, _lookTouch)) _lookTouch = -1;

        Direction = Snap(pad);

        var keys = Keyboard.GetState();
        if (Direction == Vector2.Zero)
        {
            var k = Vector2.Zero;
            if (keys.IsKeyDown(Keys.Left) || keys.IsKeyDown(Keys.A)) k.X -= 1;
            if (keys.IsKeyDown(Keys.Right) || keys.IsKeyDown(Keys.D)) k.X += 1;
            if (keys.IsKeyDown(Keys.Up) || keys.IsKeyDown(Keys.W)) k.Y -= 1;
            if (keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.S)) k.Y += 1;
            Direction = k == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(k);
        }
        if (Script != null) Direction = Snap(Script(_time) * 2f);

        _keyInteractHeld = keys.IsKeyDown(Keys.E) || keys.IsKeyDown(Keys.Space);
        if (_keyInteractHeld && !(_prevKeys.IsKeyDown(Keys.E) || _prevKeys.IsKeyDown(Keys.Space))) InteractPressed = true;
        if (keys.IsKeyDown(Keys.Q)) LookDelta -= 2.2f * dt;
        if (keys.IsKeyDown(Keys.R)) LookDelta += 2.2f * dt;
        _prevKeys = keys;
    }

    /// <summary>A d-pad has eight directions: snap to the nearest 45°, nothing inside the dead zone.</summary>
    public static Vector2 Snap(Vector2 pad)
    {
        if (pad.Length() < 0.25f) return Vector2.Zero;
        float a = MathF.Round(MathF.Atan2(pad.Y, pad.X) / MathHelper.PiOver4) * MathHelper.PiOver4;
        return new Vector2(MathF.Cos(a), MathF.Sin(a));
    }

    private static bool Contains(TouchCollection touches, int id)
    {
        if (id == -1) return true;
        foreach (var t in touches)
            if (t.Id == id) return true;
        return false;
    }
}
