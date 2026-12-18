using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed class StageView : IDisposable
{
    private static readonly ScreenRow ScreenSize = Screen.Shared;
    private static readonly Color Rail = GetColor(Style.Arena.Route);
    private static readonly Color Steel = GetColor(Style.Arena.Steel);
    private static readonly Color Brick = GetColor(Style.Arena.Brick);
    private static readonly Color Ink = GetColor(Style.Arena.Ink);
    private readonly Arena arena;
    private readonly RenderTexture2D map;
    private readonly Dictionary<(SpriteFrame Frame, bool Mask), Texture2D> frames = [];

    public static Vector2 World(Vector2 point) => point - Arena.Origin;
    public static Vector2 MouseWorld(Vector2 mouse, Rectangle area) =>
        (mouse - new Vector2(area.X, area.Y)) * (ScreenSize.Width / area.Width) + Arena.Origin;

    public static RenderTexture2D NewTarget()
    {
        var target = LoadRenderTexture(ScreenSize.Width, ScreenSize.Height);
        if (!IsRenderTextureValid(target)) throw new InvalidOperationException("Could not create the shared game surface.");
        return target;
    }

    public static void Blit(RenderTexture2D target, Rectangle destination) =>
        DrawTexturePro(target.Texture, new(0, 0, target.Texture.Width, -target.Texture.Height),
            destination, Vector2.Zero, 0, Color.White);

    public StageView(Arena arena)
    {
        this.arena = arena;
        map = NewTarget();
        var textures = new Dictionary<string, Texture2D>();
        Texture2D Load(string file)
        {
            if (textures.TryGetValue(file, out var cached)) return cached;
            var image = LoadImage(file);
            if (!IsImageValid(image)) throw new InvalidDataException($"Invalid map image: {file}");
            ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
            ImageColorReplace(ref image, new Color(0, 255, 0), Color.Blank);
            var texture = LoadTextureFromImage(image);
            UnloadImage(image);
            if (!IsTextureValid(texture)) throw new InvalidDataException($"Cannot draw map image: {file}");
            SetTextureFilter(texture, TextureFilter.Bilinear);
            textures.Add(file, texture);
            return texture;
        }
        void Props(byte layer)
        {
            foreach (var prop in arena.Scenery)
            {
                if (prop.Layer != layer) continue;
                var tex = textures[prop.File];
                var pos = World(prop.Position);
                var size = prop.Size;
                var src = new Rectangle(0, 0, MathF.CopySign(tex.Width, size.X), MathF.CopySign(tex.Height, size.Y));
                var dest = new Rectangle(pos.X, pos.Y, Math.Abs(size.X), Math.Abs(size.Y));
                DrawTexturePro(tex, src, dest, Vector2.Max(Vector2.Zero, -size), prop.Rotation, prop.Tint);
            }
        }

        // Bake the actual PMS triangles and scenery once, only in GPU memory.
        var ground = Load(arena.Texture);
        SetTextureWrap(ground, TextureWrap.Repeat);
        foreach (var prop in arena.Scenery) Load(prop.File);
        BeginTextureMode(map);
        ClearBackground(Color.Blank);
        Props(0);
        Props(1);
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        Rlgl.SetTexture(ground.Id);
        Rlgl.Begin(DrawMode.Quads);
        foreach (var triangle in arena.Terrain)
        {
            Emit(triangle.A, triangle.Solid);
            Emit(triangle.B, triangle.Solid);
            Emit(triangle.C, triangle.Solid);
            Emit(triangle.C, triangle.Solid);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
        Props(2);
        EndTextureMode();
        foreach (var texture in textures.Values) UnloadTexture(texture);
    }

    private static void Emit(Vertex vertex, bool solid)
    {
        var at = World(vertex.Position);
        var c = vertex.Tint;
        Rlgl.Color4ub(c.R, c.G, c.B, solid ? c.A : (byte)(c.A / 2));
        Rlgl.TexCoord2f(vertex.Uv.X, vertex.Uv.Y);
        Rlgl.Vertex2f(at.X, at.Y);
    }

    public void DrawMap(float clock, bool selecting)
    {
        int cell = TerrainGrid.Cell;
        DrawRectangleGradientV(0, 0, ScreenSize.Width, ScreenSize.Height, arena.SkyTop, arena.SkyBottom);
        if (selecting)
        {
            Blit(map, new(0, 0, ScreenSize.Width, ScreenSize.Height));
            return;
        }
        // Blit intact spans from the PMS texture using exactly the same mask as collision.
        for (int row = 0; row < TerrainGrid.Rows; row++)
        {
            int y = row * cell;
            for (int column = 0; column < TerrainGrid.Columns;)
            {
                int first = column;
                var tile = arena.Ground[column++, row];
                while (column < TerrainGrid.Columns && arena.Ground[column, row] == tile) column++;
                int x = first * cell, width = (column - first) * cell;
                if (tile == Tile.Map)
                {
                    var src = new Rectangle(x, ScreenSize.Height - y - cell, width, -cell);
                    DrawTexturePro(map.Texture, src, new(x, y, width, cell), Vector2.Zero, 0, Color.White);
                }
                else if (tile == Tile.Brick)
                {
                    DrawRectangle(x, y, width, cell, Ink);
                    DrawRectangle(x + 1, y, width - 2, cell - 2, Brick);
                    DrawRectangle(x + 1, y + 4, width - 2, cell - 6, Fade(Ink, 0.48f));
                    for (int i = x + (row % 2 + 1) * cell; i < x + width; i += 2 * cell)
                        DrawRectangle(i - 2, y, 3, cell, Ink);
                }
                else if (tile == Tile.Steel)
                {
                    DrawRectangle(x, y, width, cell, Ink);
                    DrawRectangle(x, y, width, 5, Steel);
                    DrawRectangle(x, y + cell - 4, width, 3, Steel);
                    for (int i = x + cell / 2; i < x + width; i += cell)
                        DrawCircle(i, y + cell / 2, 3, Steel);
                }
                else if (tile == Tile.Deck)
                {
                    DrawRectangle(x, y, width, cell, Ink);
                    DrawRectangle(x, y, width, 4, Rail);
                    for (int i = x; i < x + width; i += cell)
                    {
                        DrawLineEx(new(i + 2, y + cell - 3), new(i + cell - 6, y + 6), 4, Fade(Rail, 0.62f));
                        DrawRectangle(i + cell - 6, y + cell - 6, 3, 3, Rail);
                    }
                }
            }
        }
        foreach (var passage in Passage.All)
        {
            int middle = passage.Offset + passage.Span / 2;
            if (passage.Horizontal)
            {
                Gate(new(0, middle), -Vector2.UnitX, clock);
                Gate(new(ScreenSize.Width, middle), Vector2.UnitX, clock);
            }
            else
            {
                Gate(new(middle, 0), Vector2.UnitY, clock);
                Gate(new(middle, ScreenSize.Height), Vector2.UnitY, clock);
            }
        }
    }

    private static void Gate(Vector2 at, Vector2 direction, float clock)
    {
        var wing = new Vector2(-direction.Y, direction.X) * 14;
        float sign = at.Y == 0 ? 1 : -1;
        for (int i = 0; i < 3; i++)
        {
            float k = (i + (sign < 0 ? 1 - clock * 3 % 1 : clock * 3 % 1)) / 3;
            var tip = at + direction * (sign * (5 + 58 * k));
            var heel = tip - direction * 10;
            var color = Fade(Rail, 0.28f + 0.68f * MathF.Sin(k * MathF.PI));
            DrawLineEx(tip, heel - wing, 5, color);
            DrawLineEx(tip, heel + wing, 5, color);
        }
    }

    private Texture2D FrameTexture(SpriteFrame frame, bool mask)
    {
        if (frames.TryGetValue((frame, mask), out var loaded)) return loaded;
        var image = GenImageColor(frame.Width, frame.Height, Color.Blank);
        var texture = LoadTextureFromImage(image);
        UnloadImage(image);
        if (!IsTextureValid(texture)) throw new InvalidDataException("Unable to upload a JJ2 frame to the display.");
        UpdateTexture(texture, mask ? Array.ConvertAll(frame.Pixels, p => p.A == 0 ? Color.Blank : Color.White) : frame.Pixels);
        frames.Add((frame, mask), texture);
        return texture;
    }

    public void Sprite(SpriteFrame frame, Vector2 position, float size, bool left = false, float degrees = 0,
        bool centered = false, bool shadow = true, Color? rim = null, float flash = 0)
    {
        var texture = FrameTexture(frame, false);
        float width = frame.Width * size, height = frame.Height * size;
        var source = new Rectangle(0, 0, left ? -frame.Width : frame.Width, frame.Height);
        var dest = new Rectangle(MathF.Round(position.X), MathF.Round(position.Y), width, height);
        var pivot = centered ? new Vector2(width, height) / 2 :
            new Vector2(left ? frame.Width + frame.OffsetX : -frame.OffsetX, -frame.OffsetY) * size;
        if (shadow)
        {
            var behind = dest;
            behind.Y += MathF.Max(3, size * 1.5f);
            behind.X -= size;
            DrawTexturePro(texture, source, behind, pivot, degrees, new Color(7, 8, 31, 160));
        }
        if (rim is { } tint)
        {
            var mask = FrameTexture(frame, true);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                DrawTexturePro(mask, source, dest, pivot + new Vector2(sign * 2, 0), degrees, tint);
                DrawTexturePro(mask, source, dest, pivot + new Vector2(0, sign * 2), degrees, tint);
            }
        }
        DrawTexturePro(texture, source, dest, pivot, degrees, Color.White);
        if (flash > 0)
            DrawTexturePro(FrameTexture(frame, true), source, dest, pivot, degrees, Fade(Color.White, flash));
    }

    public void Dispose()
    {
        foreach (var texture in frames.Values) UnloadTexture(texture);
        UnloadRenderTexture(map);
    }
}
