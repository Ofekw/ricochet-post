using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace RicochetPost;

internal sealed partial class StageView
{
    // Keep the hardware and parcel courses in the map texture so damage never
    // splits the terrain into separate GPU batches or requires a new texture.
    private const int Course = 20;
    private const int TrimHeight = 4 * Course + 100;
    private const int Lip = 4;
    private static readonly Color PaperEdge = new(255, 222, 184);
    private static readonly Color Cord = new(220, 142, 89);

    private Rectangle Source(int x, int y, int width, int height) =>
        new(x, map.Texture.Height - y - height, width, -height);

    private static void PaintTrim()
    {
        int w = ScreenSize.Width, y = ScreenSize.Height;
        DrawRectangle(0, y, w, 4 * Course, Ink);
        DrawRectangle(0, y, w, Lip, PaperEdge);
        DrawRectangle(0, y + 4, w, 3, new Color(92, 151, 211));
        DrawRectangle(0, y + 15, w, 3, new Color(72, 105, 147));
        for (int x = 0; x < w; x += 40)
        {
            DrawRectangle(x + 2, y + 6, 36, 9, new Color(45, 68, 107));
            DrawRectangle(x + 15, y + 8, 18, 2, Ink);
            DrawRectangle(x + 15, y + 12, 13, 2, new Color(81, 113, 152));
            DrawRectangle(x + 4, y + 5, 7, 11, Ink);
            DrawRectangle(x + 5, y + 7, 5, 6, Steel);
            DrawRectangle(x + 5, y + 7, 3, 2, Color.White);
            DrawRectangle(x + 36, y + 4, 3, 3, Steel);
        }

        y += Course;
        DrawRectangle(0, y, w, Lip, PaperEdge);
        DrawRectangle(0, y + 4, w, 2, Brick);
        DrawRectangle(0, y + 6, w, 10, new Color(76, 40, 57));
        DrawRectangle(0, y + 16, w, 2, new Color(168, 78, 58));
        for (int x = 0; x < w; x += 20)
        {
            for (int j = 0; j < 5; j++)
                DrawRectangle(x + 10 - j * 2, y + 6 + j * 2, 9, 2, new Color(244, 129, 80));
            DrawRectangle(x, y + 4, 2, 2, new Color(137, 64, 55));
        }

        y += Course;
        for (int row = 0; row < 2; row++)
        for (int x = -row * 20; x < w; x += 40)
        {
            int t = y + row * Course;
            int style = (x / 20 + row * 4) % 5;
            DrawRectangle(x + 1, t, 38, 18, new Color(94, 46, 55));
            DrawRectangle(x + 1, t, 35, 15, style == 1 ? new Color(148, 65, 54) : new Color(171, 79, 56));
            DrawRectangle(x + 1, t, 38, 3, Brick);
            DrawRectangle(x + 1, t + 3, 2, 12, Cord);
            int tape = x + (style < 2 ? 10 : 26);
            DrawRectangle(tape, t, 6, 17, new Color(121, 54, 49));
            DrawRectangle(tape, t, 4, 15, Cord);
            DrawRectangle(tape, t, 4, 3, PaperEdge);
            if (style == 1 || style == 3)
            {
                int label = x + (style == 1 ? 20 : 8);
                DrawRectangle(label, t + 5, 11, 7, new Color(220, 163, 119));
                DrawRectangle(label + 2, t + 7, 6, 2, new Color(128, 68, 59));
            }
        }

        y += 2 * Course;
        DrawRectangleGradientV(0, y, 160, 100, new Color(68, 42, 47, 228), Color.Blank);
        for (int side = 0; side < 2; side++)
        {
            int x = side * 152;
            DrawRectangle(x, y, 8, 40, Ink);
            DrawRectangle(x, y, 8, 30, Rail);
            DrawRectangle(side * 125, y, 35, 6, Rail);
            DrawRectangle(x + 2, y + 38, 4, 10, Rail);
            DrawRectangle(43 + side * 65, y, 9, 4, Rail);
        }
        for (int j = 0; j < 11; j++)
        {
            int top = y + (5 - Math.Abs(5 - j)) * 3;
            DrawRectangle(160 + j * 4, top, 4, 12, Ink);
            DrawRectangle(160 + j * 4, top + 1, 4, 8, Rail);
        }
        DrawRectangle(210, y, 40, Lip, PaperEdge);
        DrawRectangle(210, y + Lip, 2, Course - Lip, Ink);
    }

    private void DrawCourse(Tile tile, int x, int row, int width, bool exposed)
    {
        int cell = TerrainGrid.Cell, y = row * cell;
        int strip = tile switch { Tile.Steel => 0, Tile.Deck => 1, _ => 2 + row % 2 };
        int top = ScreenSize.Height + strip * Course;
        DrawTexturePro(map.Texture, Source(x, top, width, Course), new(x, y, width, cell), Vector2.Zero, 0, Color.White);
        if (tile != Tile.Brick) return;

        int trim = ScreenSize.Height + 4 * Course;
        if (exposed)
            DrawTexturePro(map.Texture, Source(210, trim, 40, Lip), new(x, y, width, Lip), Vector2.Zero, 0, Color.White);
        var seam = Source(210, trim + Lip, 2, Course - Lip);
        DrawTextureRec(map.Texture, seam, new(x, y + Lip), Color.White);
        DrawTextureRec(map.Texture, seam, new(x + width - 2, y + Lip), Color.White);
    }

    private void Gate(Vector2 edge, int span, float angle, float clock)
    {
        int trim = ScreenSize.Height + 4 * Course;
        DrawTexturePro(map.Texture, Source(0, trim, 160, 100), new(edge.X, edge.Y, span, 100),
            new(span / 2f, 0), angle, Color.White);
        // Drops enter at the ceiling. Keep the side arrows above the firing line.
        bool entering = angle == 0;
        if (Math.Abs(angle) == 90) edge.Y -= span * 0.17f;
        for (int i = 0; i < 3; i++)
        {
            float distance = 16 + i * 21;
            float pulse = MathF.Cos((clock * 1.5f + (entering ? -i : i) / 3f) * MathF.Tau);
            DrawTexturePro(map.Texture, Source(160, trim, 44, 27), new(edge.X, edge.Y, 44, 27),
                new(22, 13 + (entering ? -distance : distance)), entering ? angle : angle + 180,
                Fade(Color.White, 0.74f + pulse * 0.26f));
        }
    }
}
