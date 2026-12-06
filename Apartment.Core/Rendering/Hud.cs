using Apartment.Core.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Apartment.Rendering;

/// <summary>Draws the d-pad, the interact button with its prompt, the room name and short messages.</summary>
public sealed class Hud : IDisposable
{
    private readonly Texture2D _pixel, _circle;

    public Hud(GraphicsDevice device)
    {
        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData(new[] { Color.White });
        _circle = MakeCircle(device, 128);
    }

    public void Draw(SpriteBatch batch, TouchControls c, string? prompt, string room, string? message, float messageAlpha, int width, int height)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);

        // D-pad: a soft disc with a cross; the arms being pushed light up.
        Circle(batch, c.PadCenter, c.PadRadius * 1.05f, Pm(0, 0, 0, 70));
        float arm = c.PadRadius * 0.34f, len = c.PadRadius * 0.95f;
        var dark = Pm(30, 30, 36, 170);
        Rect(batch, c.PadCenter - new Vector2(len, arm), new Vector2(len * 2f, arm * 2f), dark);
        Rect(batch, c.PadCenter - new Vector2(arm, len), new Vector2(arm * 2f, len * 2f), dark);
        var lit = Pm(255, 236, 190, 210);
        var d = c.Direction;
        if (d.X < -0.3f) Rect(batch, c.PadCenter - new Vector2(len, arm), new Vector2(len - arm, arm * 2f), lit);
        if (d.X > 0.3f) Rect(batch, c.PadCenter + new Vector2(arm, -arm), new Vector2(len - arm, arm * 2f), lit);
        if (d.Y < -0.3f) Rect(batch, c.PadCenter - new Vector2(arm, len), new Vector2(arm * 2f, len - arm), lit);
        if (d.Y > 0.3f) Rect(batch, c.PadCenter + new Vector2(-arm, arm), new Vector2(arm * 2f, len - arm), lit);
        float tip = len * 0.78f, s = arm * 0.5f;
        var mark = Pm(255, 255, 255, 150);
        foreach (var dir in new[] { -Vector2.UnitX, Vector2.UnitX, -Vector2.UnitY, Vector2.UnitY })
            Circle(batch, c.PadCenter + dir * tip, s * 0.7f, mark);

        // Interact button: lit when there is something to use, with the action written on it.
        bool active = prompt != null;
        var fill = active ? (c.InteractHeld ? Pm(200, 150, 60, 235) : Pm(240, 190, 80, 225)) : Pm(40, 40, 46, 110);
        Circle(batch, c.ButtonCenter, c.ButtonRadius, fill);
        string label = prompt ?? "USE";
        float scale = MathF.Max(1f, MathF.Floor(MathF.Min(c.ButtonRadius * 1.5f / Math.Max(1, PixelFont.Measure(label)), c.ButtonRadius * 0.5f / PixelFont.Height)));
        PixelFont.DrawCentered(batch, _pixel, label, c.ButtonCenter, scale, active ? new Color(40, 30, 20) : Pm(255, 255, 255, 110));

        // Where you are, top left.
        float text = MathF.Max(2f, MathF.Floor(height / 150f));
        Rect(batch, new Vector2(text * 3, text * 3), new Vector2(PixelFont.Measure(room) * text + text * 4, PixelFont.Height * text + text * 4), Pm(0, 0, 0, 110));
        PixelFont.Draw(batch, _pixel, room, new Vector2(text * 5, text * 5), text, Color.White);

        // A short message, top middle.
        if (message != null && messageAlpha > 0f)
        {
            float big = text * 1.5f;
            var size = new Vector2(PixelFont.Measure(message) * big, PixelFont.Height * big);
            var at = new Vector2(width / 2f - size.X / 2f, height * 0.12f);
            Rect(batch, at - new Vector2(big * 3), size + new Vector2(big * 6), Pm(0, 0, 0, (int)(150 * messageAlpha)));
            PixelFont.Draw(batch, _pixel, message, at, big, Color.White * messageAlpha);
        }

        batch.End();
    }

    /// <summary>SpriteBatch blends premultiplied colors.</summary>
    private static Color Pm(int r, int g, int b, int a) => new Color(r, g, b) * (a / 255f);

    private void Rect(SpriteBatch b, Vector2 at, Vector2 size, Color color) =>
        b.Draw(_pixel, at, null, color, 0f, Vector2.Zero, size, SpriteEffects.None, 0f);

    private void Circle(SpriteBatch b, Vector2 center, float radius, Color color) =>
        b.Draw(_circle, center, null, color, 0f, new Vector2(_circle.Width / 2f), radius * 2f / _circle.Width, SpriteEffects.None, 0f);

    private static Texture2D MakeCircle(GraphicsDevice device, int size)
    {
        var data = new Color[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = MathF.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                float a = Math.Clamp(r - d, 0f, 1f);
                data[y * size + x] = new Color(a, a, a, a); // premultiplied white
            }
        var tex = new Texture2D(device, size, size);
        tex.SetData(data);
        return tex;
    }

    public void Dispose()
    {
        _pixel.Dispose();
        _circle.Dispose();
    }
}
