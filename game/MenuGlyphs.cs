using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed partial class MatchView
{
    private static void Chevron(Vector2 tip, Vector2 axis, float size, Color tint)
    {
        var heel = tip - axis * size;
        var wing = new Vector2(-axis.Y, axis.X) * size;
        DrawLineEx(heel + wing, tip, size * 0.5f, tint);
        DrawLineEx(heel - wing, tip, size * 0.5f, tint);
    }

    private void Keycap(float x, float y, float width, string label, bool pad = false, Color? tint = null, float scale = 1)
    {
        var fill = tint ?? Paper;
        var shadow = tint is { } color ? Fade(color, 0.55f) : Steel;
        width *= scale;
        if (pad)
        {
            DrawCircleV(new(x, y + 4 * scale), 25 * scale, shadow);
            DrawCircleV(new(x, y), 25 * scale, fill);
        }
        else
        {
            DrawRectangleRounded(new(x - width / 2, y - 18 * scale, width, 45 * scale), 0.29f, 4, shadow);
            DrawRectangleRounded(new(x - width / 2, y - 23 * scale, width, 45 * scale), 0.29f, 4, fill);
        }
        if (label.Length > 0) Line(label, x, y, (int)(32 * scale), width - 9, fill.Equals(Ink) ? Paper : Ink, center: true);
    }

    private void PadDirections(int x, Color tint)
    {
        int cross = x - 252, stick = x + 252;
        DrawRectangle(cross - 11, 294, 22, 60, Fade(tint, 0.55f));
        DrawRectangle(cross - 30, 313, 60, 22, tint);
        DrawRing(new(stick, 324), 24, 30, 0, 360, 28, tint);
        DrawCircle(stick, 324, 17, tint);
        for (int d = -1; d <= 1; d += 2)
        {
            Chevron(new(cross + 57 * d, 324), d * Vector2.UnitX, 14, tint);
            Chevron(new(stick + 57 * d, 324), d * Vector2.UnitX, 14, tint);
        }
        Line("D-PAD", cross, 384, 36, 125, Paper, true, center: true);
        Line("L STICK", stick, 384, 36, 125, Paper, true, center: true);
    }

    private static void MailMark(float x, float y)
    {
        Strip(x - 88, y - 26, 52, 10, 5, Pink);
        Strip(x - 104, y - 6, 63, 10, 5, Cyan);
        Strip(x - 82, y + 14, 38, 10, 5, Paper);
        Strip(x - 53, y - 34, 89, 78, 18, Pink);
        Strip(x - 51, y - 44, 90, 74, 18, Ink);
        Strip(x - 45, y - 39, 79, 64, 16, Cyan);
        DrawTriangle(new(x - 28, y - 35), new(x + 1, y + 5), new(x + 48, y - 35), Paper);
        DrawLineEx(new(x - 32, y - 36), new(x + 1, y + 5), 8, Ink);
        DrawLineEx(new(x - 4, y + 5), new(x + 49, y - 36), 8, Ink);
    }

    private static void Courier(Vector2 at, Color tint, float scale, bool robot = false)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * scale;
        void Box(float x, float y, float w, float h, Color color) =>
            DrawRectangleRounded(new(P(x, y), new Vector2(w, h) * scale), 0.4f, 4, color);
        Box(-24, 7, 48, 22, Ink);
        Box(-20, 11, 40, 14, tint);
        DrawLineEx(P(-8, 26), P(8, 10), scale * 5, Ink);
        if (robot)
        {
            DrawLineEx(P(0, -27), P(0, -15), scale * 9, Ink);
            DrawCircleV(P(0, -27), 7 * scale, Ink);
            DrawCircleV(P(0, -27), 4 * scale, tint);
            Box(-27, -12, 54, 16, Ink);
            Box(-22, -21, 44, 35, Ink);
            Box(-18, -17, 36, 27, tint);
            Box(-14, -11, 28, 15, Ink);
            DrawCircleV(P(-6, -4), 3 * scale, Paper);
            DrawCircleV(P(6, -4), 3 * scale, Paper);
        }
        else
        {
            DrawCircleV(P(0, -6), 21 * scale, Ink);
            DrawCircleV(P(0, -6), 17 * scale, tint);
            Box(-22, -16, 50, 10, Ink);
            Box(-17, -15, 42, 5, Paper);
            Box(-6, -5, 4, 9, Ink);
            Box(5, -5, 4, 9, Ink);
        }
    }

    private void ChoiceIcon(ChoiceRow? choice, Vector2 at, Color tint)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y);
        var cut = tint.Equals(Ink) ? Gold : Ink;
        if (choice == Choice.Layout)
        {
            for (int i = -1; i <= 1; i++)
            {
                var step = new Vector2(7, i == 0 ? 4 : -4);
                var mid = P(18 * i, 0);
                var h = new Vector2(0, 19);
                DrawTriangle(mid - step - h, mid - step + h, mid + step + h, tint);
                DrawTriangle(mid - step - h, mid + step + h, mid + step - h, tint);
            }
        }
        else if (choice == Choice.Settings)
        {
            for (int i = -1; i <= 1; i++)
            {
                var knob = P(i == 0 ? 10 : -9, i * 16);
                DrawLineEx(P(-24, i * 16), P(24, i * 16), 5, tint);
                DrawCircleV(knob, 7, tint);
            }
        }
        else if (choice == Choice.Controls)
        {
            DrawRectangleRounded(new(P(-25, -16), new Vector2(50, 28)), 0.72f, 6, tint);
            DrawLineEx(P(-16, -4), P(-22, 17), 17, tint);
            DrawLineEx(P(16, -4), P(22, 17), 17, tint);
            DrawLineEx(P(-21, -3), P(-5, -3), 5, cut);
            DrawLineEx(P(-13, -11), P(-13, 5), 5, cut);
            DrawCircleV(P(9, 1), 3.5f, cut);
            DrawCircleV(P(17, -7), 3.5f, cut);
        }
        else if (choice == Choice.Quit)
        {
            DrawRing(at, 16, 23, -58, 238, 36, tint);
            DrawLineEx(P(0, -25), P(0, 1), 7, tint);
        }
        else if (choice == Choice.Roll || choice == Choice.Shuffle)
        {
            DrawRectangleRounded(new(P(-21, -21), new Vector2(42, 42)), 0.28f, 4, tint);
            for (int i = -1; i <= 1; i++)
            {
                DrawCircleV(P(11 * i, 11 * i), 4, cut);
                if (i != 0) DrawCircleV(P(11 * i, -11 * i), 4, cut);
            }
        }
        else if (choice == Choice.Seed)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                DrawLineEx(P(-23, i * 9), P(23, i * 9), 6, tint);
                DrawLineEx(P(i * 9 + 5, -23), P(i * 9 - 5, 23), 6, tint);
            }
        }
        else if (choice == Choice.Audio)
        {
            DrawRectangleV(P(-25, -9), new(17, 18), tint);
            DrawTriangle(P(0, -23), P(-24, 0), P(0, 23), tint);
            DrawRing(at, 8, 14, -54, 54, 12, tint);
            DrawRing(at, 20, 26, -54, 54, 15, tint);
        }
        else if (choice == Choice.Window)
        {
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
            {
                DrawLineEx(P(i * 7, j * 18), P(i * 26, j * 18), 7, tint);
                DrawLineEx(P(i * 22, j * 3), P(i * 22, j * 18), 7, tint);
            }
        }
        else if (choice == Choice.Original || choice == Choice.Reset || choice == Choice.Restart || choice == Choice.Rematch)
        {
            DrawRing(at, 15, 22, -165, 144, 36, tint);
            DrawTriangle(P(-27, -20), P(-25, 1), P(-6, -8), tint);
        }
        else if (choice == Choice.Done)
        {
            DrawLineEx(P(-22, -2), P(-5, 16), 9, tint);
            DrawLineEx(P(-11, 16), P(22, -18), 9, tint);
        }
        else if (choice == Choice.Resume) DrawTriangle(P(-16, -23), P(-16, 23), P(24, 0), tint);
        else if (choice == Choice.Picks)
        {
            Courier(P(-12, -4), Cyan, 0.8f);
            Courier(P(12, 4), Pink, 0.8f, game.Opponent != null);
        }
        else if (choice == Choice.Home)
        {
            DrawTriangle(P(0, -25), P(-28, -1), P(28, -1), tint);
            DrawRectangleV(P(-19, -3), new(38, 24), tint);
            DrawRectangleV(P(-6, 4), new(12, 17), cut);
        }
        else if (choice == Choice.Rival) Courier(at, Pink, 0.94f, true);
    }

    private static void DifficultyBars(Vector2 at, int level, Color tint)
    {
        for (int i = 0; i < Cpu.All.Length; i++)
        {
            float height = 16 + i * 14;
            DrawRectangleV(at + new Vector2(-24 + i * 18, 22 - height), new(12, height),
                i <= level ? tint : Fade(tint, 0.27f));
        }
    }

    private static void Trophy(Vector2 at, Color tint)
    {
        DrawRing(at - new Vector2(0, 13), 18, 24, 0, 180, 24, tint);
        DrawRectangleV(at - new Vector2(24, 16), new(48, 6), tint);
        DrawRectangleV(at - new Vector2(14, 21), new(28, 17), tint);
        DrawCircleV(at - new Vector2(0, 5), 14, tint);
        DrawRectangleV(at + new Vector2(-4, 6), new(8, 14), tint);
        DrawRectangleV(at + new Vector2(-15, 16), new(30, 7), tint);
    }

    private static void Heart(Vector2 at, Color tint)
    {
        DrawCircleV(at + new Vector2(-10, -6), 13, tint);
        DrawCircleV(at + new Vector2(10, -6), 13, tint);
        DrawTriangle(at + new Vector2(-22, -1), at + new Vector2(0, 22), at + new Vector2(22, -1), tint);
    }
}
