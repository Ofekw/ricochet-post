using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed partial class MatchView
{
    private void Help()
    {
        const int p1 = 340, p2 = 574, pad = 813;
        const int move = 230, ready = 300, fire = 370, aim = 440, jump = 510, dash = 580, pause = 650;
        Line(Choice.Controls.Name.ToUpperInvariant(), 60, 74, 86, 800, Paper, true);
        Courier(new(p1 - 32, 157), Cyan, 0.84f);
        Courier(new(p2 - 32, 157), Pink, 0.84f);
        Text(Seat.One.Label, p1 + 27, 157, 46, Cyan, true);
        Text(Seat.Two.Label, p2 + 27, 157, 46, Pink, true);
        ChoiceIcon(Choice.Controls, new(pad - 41, 157), Paper);
        Text("PAD", pad + 34, 157, 46, Paper, true);

        void Action(string name, int y)
        {
            DrawRectangle(60, y - 35, 858, 2, Fade(Steel, 0.17f));
            Line(name, 64, y, 38, 150, Paper, true);
        }
        Action("MOVE", move);
        Action("READY", ready);
        Action("FIRE", fire);
        Action("AIM", aim);
        Action("JUMP", jump);
        Action("DASH", dash);
        Action("PAUSE", pause);

        void Bindings(SeatRow seat, int x, Color tint)
        {
            void Cap(int offset, int y, KeyboardKey key)
            {
                var axis = key switch
                {
                    KeyboardKey.Left => -Vector2.UnitX,
                    KeyboardKey.Right => Vector2.UnitX,
                    KeyboardKey.Up => -Vector2.UnitY,
                    KeyboardKey.Down => Vector2.UnitY,
                    _ => Vector2.Zero
                };
                string label = axis == Vector2.Zero ? Key(key) : "";
                Keycap(x + offset, y, Math.Max(49, 18 + 17 * label.Length), label, tint: tint);
                if (axis != Vector2.Zero) Chevron(new Vector2(x + offset, y) + axis * 5, axis, 11, Ink);
            }
            Cap(-30, move, seat.Left);
            Cap(30, move, seat.Right);
            Cap(0, ready, seat.Fire);
            Cap(0, fire, seat.Fire);
            Cap(-30, aim, seat.Up);
            Cap(30, aim, seat.Down);
            Cap(0, jump, seat.Jump);
            Cap(0, dash, seat.Dash);
            Cap(0, pause, Keys.Pause);
            if (!seat.Mouse) return;
            MouseButtonIcon(x + 99, fire, false);
            MouseButtonIcon(x + 99, aim, false);
            MouseButtonIcon(x + 99, dash, true);
        }
        Bindings(Seat.One, p1, Cyan);
        Bindings(Seat.Two, p2, Pink);
        DrawRectangle(pad - 81, move - 8, 44, 16, Paper);
        DrawRectangle(pad - 67, move - 22, 16, 44, Paper);
        Text("L stick", pad + 38, move, 31, Paper);
        Keycap(pad, ready, 50, Button(Buttons.Jump), true);
        Keycap(pad - 39, fire, 50, Button(Buttons.Fire), true);
        Keycap(pad + 36, fire, 69, Button(Buttons.Trigger));
        Text("R stick", pad, aim, 31, Paper);
        Keycap(pad - 39, jump, 50, Button(Buttons.Jump), true);
        Keycap(pad + 36, jump, 69, Button(Buttons.AltJump));
        Keycap(pad, dash, 50, Button(Buttons.Dash), true);
        Keycap(pad, pause, 112, Button(Buttons.Start));

        Text("One pad", 149, 739, 33, Steel);
        Text("Solo", 333, 739, 33, Paper);
        Chevron(new(407, 739), Vector2.UnitX, 12, Steel);
        Text(Seat.One.Label, 464, 739, 42, Cyan, true);
        Text("Local", 649, 739, 33, Paper);
        Chevron(new(736, 739), Vector2.UnitX, 12, Steel);
        Text(Seat.Two.Label, 794, 739, 42, Pink, true);

        var box = MenuLayout.Row(menu, menu.Cursor);
        float center = box.X + box.Width / 2, y = box.Y + box.Height / 2;
        Text($"TIP {menu.Cursor + 1} / {menu.Items.Count}", center, 78, 33, Steel);
        TipPicture(Guide.All[menu.Cursor], center);
        Ribbon(box, true);
        Chevron(new(MenuLayout.Arrow(menu, box, false).X + 31, y), -Vector2.UnitX, 14, Ink);
        Chevron(new(MenuLayout.Arrow(menu, box, true).X + 29, y), Vector2.UnitX, 14, Ink);
        Line(menu.Selected.Name, center, y, 51, box.Width - 127, Ink, true, center: true);
        Paragraph(menu.Selected.Hint, center, 639, box.Width - 12, 32, Paper);
    }

    private static void MouseButtonIcon(int x, int y, bool right)
    {
        DrawRectangleRounded(new(x - 16, y - 22, 32, 46), 0.82f, 6, Steel);
        DrawRectangleRounded(new(x - 13, y - 19, 26, 40), 0.79f, 6, Ink);
        DrawRectangleRounded(new(x + (right ? 1 : -15), y - 21, 14, 21), 0.6f, 4, Cyan);
        DrawRectangle(x - 15, y, 30, 3, Steel);
    }

    private void TipPicture(GuideRow tip, float x)
    {
        float t = (menuClock - focusAt) * 0.74f % 1;
        Vector2 At(float dx, float dy = 0) => new(x + dx, 272 + dy);
        void Shot(Vector2 at, Vector2 direction, Color color)
        {
            DrawLineEx(at - direction * 41, at, 9, Fade(color, 0.74f));
            DrawCircleV(at, 13, color);
            DrawCircleV(at, 6, Paper);
        }
        if (tip == Guide.Aim)
        {
            var start = At(-148, 32);
            var target = At(152, MathF.Sin(t * 2 * MathF.PI) * 44 - 13);
            var path = target - start;
            for (int i = 3; i < 14; i++) DrawCircleV(start + path * (i / 16f), 4, Steel);
            Shot(start + path * (0.25f + t * 0.58f), Vector2.Normalize(path), Cyan);
            Courier(start, Cyan, 1.55f);
            Courier(target, Pink, 1.55f);
            for (int angle = 0; angle < 360; angle += 90)
                DrawRing(target, 65, 73, angle + 10, angle + 80, 12, Gold);
        }
        else if (tip == Guide.Wrap)
        {
            Courier(At(-106), Cyan, 1.48f);
            Courier(At(106), Pink, 1.48f);
            for (int i = -1; i <= 1; i += 2)
            {
                Chevron(At(i * 234), -Vector2.UnitX, 20, Gold);
                Chevron(At(i * 234 + 23), -Vector2.UnitX, 20, Gold);
            }
            Shot(At(t < 0.5f ? -155 - 195 * t : 246 - 195 * (t - 0.5f)), -Vector2.UnitX, Cyan);
        }
        else if (tip == Guide.Return)
        {
            float dash = Math.Max(0, 1 - Math.Abs(t - 0.5f) * 4);
            var at = At(-163 + 66 * dash);
            for (int i = -1; i <= 1; i++)
                DrawLineEx(at + new Vector2(-89, i * 15), at, 7, Fade(Cyan, 0.55f));
            Courier(at, Cyan, 1.5f);
            DrawLineEx(at + new Vector2(-39, 54), at + new Vector2(39, 54), 8, Gold);
            DrawRing(at, 55, 64, -60, 60, 22, Gold);
            Courier(At(169), Pink, 1.5f);
            Shot(At(-24 + 300 * Math.Abs(t - 0.5f)), t < 0.5f ? -Vector2.UnitX : Vector2.UnitX,
                t < 0.5f ? Pink : Cyan);
        }
        else if (tip == Guide.Dig)
        {
            Courier(At(0, -67), Cyan, 1.35f);
            for (int i = -8; i < 8; i++)
                if (i is < -2 or >= 2) Strip(x + i * 23, 288, 13, 26, 11, Gold);
            DrawRectangleV(At(-178, 99), new(356, 22), Steel);
            for (int i = -4; i <= 4; i++) DrawCircleV(At(i * 38, 110), 4, Ink);
            Shot(At(0, 2 + t * 83), Vector2.UnitY, Cyan);
        }
        else if (tip == Guide.Score)
        {
            Courier(At(-140), Cyan, 1.56f);
            Text("+1", x - 58, 220, 63, Cyan, true);
            Trophy(At(7), Gold);
            Courier(At(155), Pink, 1.56f);
            Heart(At(155, 81), Pink);
            DrawLineEx(At(130, 105), At(179, 57), 8, Ink);
        }
    }
}
