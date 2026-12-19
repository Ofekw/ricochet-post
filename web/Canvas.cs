using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using static RicochetPost.Sheets;

// Only the drawing surface used by the shared views. The browser project doesn't load raylib.
namespace Raylib_cs;

[StructLayout(LayoutKind.Sequential)]
public record struct Color(byte R, byte G, byte B, byte A)
{
    public Color(int r, int g, int b, int a = 255) : this((byte)r, (byte)g, (byte)b, (byte)a) { }
    internal readonly int Rgba => R << 24 | G << 16 | B << 8 | A;
    public static Color Blank => default;
    public static Color Black => new(0, 0, 0);
    public static Color White => new(255, 255, 255);
}

public record struct Rectangle(float X, float Y, float Width, float Height)
{
    public Rectangle(Vector2 position, Vector2 size) : this(position.X, position.Y, size.X, size.Y) { }
}

internal enum Font { Default }
internal readonly record struct Image(int Width, int Height, Color Fill);
internal readonly record struct Texture2D(int Id, int Width, int Height);
internal readonly record struct RenderTexture2D(Texture2D Texture);
internal enum TextureFilter { Bilinear }
internal enum BlendMode { AlphaPremultiply }

internal static partial class Raylib
{
    public static int GetScreenWidth() => Screen.Shared.Width;
    public static int GetScreenHeight() => Screen.Shared.Height;

    public static Color GetColor(uint rgba) => new((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);
    public static Color Fade(Color color, float amount) => color with { A = (byte)(255 * Math.Clamp(amount, 0, 1)) };
    public static Color ColorLerp(Color a, Color b, float t)
    {
        byte Mix(byte first, byte last) => (byte)(first + (last - first) * t);
        return new(Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B), Mix(a.A, b.A));
    }

    [JSImport("canvas.clear", "game")]
    private static partial void Clear(int color);
    public static void ClearBackground(Color color) => Clear(color.Rgba);

    [JSImport("canvas.rectangle", "game")]
    private static partial void Rect(float x, float y, float w, float h, int color, float radius);
    public static void DrawRectangle(int x, int y, int w, int h, Color c) => Rect(x, y, w, h, c.Rgba, 0);
    public static void DrawRectangleRec(Rectangle r, Color c) => Rect(r.X, r.Y, r.Width, r.Height, c.Rgba, 0);
    public static void DrawRectangleV(Vector2 at, Vector2 size, Color c) => DrawRectangleRec(new(at, size), c);
    public static void DrawPixel(int x, int y, Color c) => DrawRectangle(x, y, 1, 1, c);
    public static void DrawRectangleRounded(Rectangle r, float roundness, int segments, Color c) =>
        Rect(r.X, r.Y, r.Width, r.Height, c.Rgba, roundness * Math.Min(r.Width, r.Height) / 2);
    public static void DrawRectanglePro(Rectangle r, Vector2 pivot, float angle, Color c)
    {
        Rlgl.PushMatrix();
        Rlgl.Translatef(r.X, r.Y, 0);
        Rlgl.Rotatef(angle, 0, 0, 1);
        Rect(-pivot.X, -pivot.Y, r.Width, r.Height, c.Rgba, 0);
        Rlgl.PopMatrix();
    }

    [JSImport("canvas.gradient", "game")]
    private static partial void Gradient(int x, int y, int w, int h, int start, int end);
    public static void DrawRectangleGradientV(int x, int y, int w, int h, Color top, Color bottom) =>
        Gradient(x, y, w, h, top.Rgba, bottom.Rgba);

    [JSImport("canvas.triangle", "game")]
    private static partial void Triangle(float ax, float ay, float bx, float by, float cx, float cy, int color);
    public static void DrawTriangle(Vector2 a, Vector2 b, Vector2 c, Color color) =>
        Triangle(a.X, a.Y, b.X, b.Y, c.X, c.Y, color.Rgba);

    [JSImport("canvas.line", "game")]
    private static partial void Line(float x1, float y1, float x2, float y2, float width, int color);
    public static void DrawLine(int x1, int y1, int x2, int y2, Color color) => Line(x1, y1, x2, y2, 1, color.Rgba);
    public static void DrawLineEx(Vector2 a, Vector2 b, float width, Color color) =>
        Line(a.X, a.Y, b.X, b.Y, width, color.Rgba);

    [JSImport("canvas.ellipse", "game")]
    private static partial void Ellipse(float x, float y, float rx, float ry, int color, bool outline);
    public static void DrawEllipse(int x, int y, float rx, float ry, Color c) => Ellipse(x, y, rx, ry, c.Rgba, false);
    public static void DrawEllipseLines(int x, int y, float rx, float ry, Color c) => Ellipse(x, y, rx, ry, c.Rgba, true);
    public static void DrawCircle(int x, int y, float radius, Color c) => DrawEllipse(x, y, radius, radius, c);
    public static void DrawCircleV(Vector2 at, float radius, Color c) => Ellipse(at.X, at.Y, radius, radius, c.Rgba, false);

    [JSImport("canvas.ring", "game")]
    private static partial void Ring(float x, float y, float inner, float outer, float start, float end, int color);
    public static void DrawRing(Vector2 at, float inner, float outer, float start, float end, int segments, Color c) =>
        Ring(at.X, at.Y, inner, outer, start, end, c.Rgba);
    public static void DrawCircleSector(Vector2 at, float radius, float start, float end, int segments, Color c) =>
        Ring(at.X, at.Y, 0, radius, start, end, c.Rgba);

    public static Font GetFontDefault() => Font.Default;
    [JSImport("canvas.measure", "game")]
    private static partial float Measure(string text, float size, float spacing);
    public static Vector2 MeasureTextEx(Font font, string text, float size, float spacing) =>
        new(Measure(text, size, spacing), size);
    [JSImport("canvas.text", "game")]
    private static partial void Text(string text, float x, float y, float size, float spacing, int color);
    public static void DrawTextEx(Font font, string text, Vector2 at, float size, float spacing, Color c) =>
        Text(text, at.X, at.Y, size, spacing, c.Rgba);

    [JSImport("canvas.create", "game")]
    private static partial int Create(int width, int height, int fill);
    public static Image GenImageColor(int width, int height, Color fill) => new(width, height, fill);
    public static Texture2D LoadTextureFromImage(Image image) =>
        new(Create(image.Width, image.Height, image.Fill.Rgba), image.Width, image.Height);
    public static void UnloadImage(Image image) { }
    public static RenderTexture2D LoadRenderTexture(int width, int height) =>
        new(LoadTextureFromImage(new(width, height, Color.Blank)));
    public static bool IsRenderTextureValid(RenderTexture2D target) => IsTextureValid(target.Texture);
    public static bool IsTextureValid(Texture2D texture) => texture.Id > 0;
    [JSImport("canvas.remove", "game")]
    private static partial void Remove(int id);
    public static void UnloadTexture(Texture2D texture) => Remove(texture.Id);
    public static void UnloadRenderTexture(RenderTexture2D target) => UnloadTexture(target.Texture);
    [JSImport("canvas.smooth", "game")]
    private static partial void Smooth(int id);
    public static void SetTextureFilter(Texture2D texture, TextureFilter filter) => Smooth(texture.Id);
    [JSImport("canvas.pixels", "game")]
    private static partial void Pixels(int id, [JSMarshalAs<JSType.MemoryView>] Span<byte> data);
    public static void UpdateTexture(Texture2D texture, Color[] pixels) =>
        Pixels(texture.Id, MemoryMarshal.AsBytes(pixels.AsSpan()));

    [JSImport("canvas.blit", "game")]
    private static partial void Blit(int id, float sx, float sy, float sw, float sh, float x, float y,
        float w, float h, float ox, float oy, float rotation, int color);
    public static void DrawTexturePro(Texture2D texture, Rectangle src, Rectangle dst, Vector2 origin, float angle, Color c) =>
        Blit(texture.Id, src.X, src.Y, src.Width, src.Height, dst.X, dst.Y, dst.Width, dst.Height,
            origin.X, origin.Y, angle, c.Rgba);
    public static void DrawTextureRec(Texture2D texture, Rectangle src, Vector2 at, Color c) =>
        DrawTexturePro(texture, src, new(at, new(Math.Abs(src.Width), Math.Abs(src.Height))), Vector2.Zero, 0, c);

    [JSImport("canvas.target", "game")]
    private static partial void Target(int id);
    public static void BeginTextureMode(RenderTexture2D target) => Target(target.Texture.Id);
    public static void EndTextureMode() => Target(0);
    public static void BeginDrawing() => Target(0);
    public static void EndDrawing() { }
    [JSImport("canvas.clip", "game")]
    public static partial void BeginScissorMode(int x, int y, int width, int height);
    public static void EndScissorMode() => Rlgl.PopMatrix();

    // Canvas 2D already composites premultiplied alpha and draws both windings.
    public static void BeginBlendMode(BlendMode mode) { }
    public static void EndBlendMode() { }
}

internal static partial class Rlgl
{
    [JSImport("canvas.save", "game")]
    public static partial void PushMatrix();
    [JSImport("canvas.restore", "game")]
    public static partial void PopMatrix();
    [JSImport("canvas.translate", "game")]
    public static partial void Translatef(float x, float y, float z);
    [JSImport("canvas.scale", "game")]
    public static partial void Scalef(float x, float y, float z);
    [JSImport("canvas.rotate", "game")]
    private static partial void Rotate(float degrees);
    public static void Rotatef(float degrees, float x, float y, float z)
    {
        if (x != 0 || y != 0 || z != 1)
            throw new NotSupportedException("Canvas rotation requires the positive Z axis.");
        Rotate(degrees);
    }
    public static void DisableBackfaceCulling() { }
    public static void EnableBackfaceCulling() { }
}
