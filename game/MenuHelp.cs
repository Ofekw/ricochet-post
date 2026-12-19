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
            Cap(0, dash, seat.DashKey);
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
        float elapsed = menuClock - focusAt;
        float t = elapsed * 0.74f % 1;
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
        else if (tip == Guide.Return) ReturnTip(x, elapsed);
        else if (tip == Guide.Dig)
        {
            Courier(At(0, -67), Cyan, 1.35f);
            for (int i = -8; i < 8; i++)
                if (i is < -2 or >= 2) Strip(x + i * 23, 288, 13, 26, 11, Gold);
            DrawRectangleV(At(-178, 99), new(356, 22), Steel);
            for (int i = -4; i <= 4; i++) DrawCircleV(At(i * 38, 110), 4, Ink);
            Shot(At(0, 2 + t * 83), Vector2.UnitY, Cyan);
        }
        else if (tip == Guide.Score) ScoreTip(x, elapsed);
    }

    private void ReturnTip(float x, float elapsed)
    {
        // Slow down one dash. Its refill starts on launch, not when the shot turns.
        const float approach = 1.2f, lunge = 0.3f;
        float time = elapsed % 3.5f;
        float sinceTurn = time - approach, sinceDash = sinceTurn + lunge;
        float charge = sinceDash < 0 ? 1 : Math.Min(1, sinceDash / 2);
        float advance = Math.Clamp(sinceDash / lunge, 0, 1) - Math.Clamp((sinceTurn - 1) / 0.7f, 0, 1);
        var at = new Vector2(-80 + 42 * advance, 0);
        var contact = new Vector2(-10, 0);
        var muzzle = new Vector2(70, 0);

        Rlgl.PushMatrix();
        Rlgl.Translatef(x, 323, 0);
        Rlgl.Scalef(2, 2, 1);
        if (sinceTurn is >= 0 and < 1) Burst(contact, Cyan, 0.5f, ImpactKind.Return, sinceTurn);
        else if (sinceTurn is >= 1 and < 1.3f) Burst(new(85, 0), Pink, 0, ImpactKind.Hit, (sinceTurn - 1) / 0.3f);

        DrawLineEx(at - new Vector2(0, 50), at - new Vector2(0, 20), 5, Cyan);
        Strip(at.X - 48, -88, 88, 47, 8, Ink);
        SeatStamp(game.One, at.X - 13, -68);
        Strip(at.X - 44, -49, 80, 6, 1, Fade(Paper, 0.2f));
        Strip(at.X - 44, -49, 80 * charge, 6, 1, charge == 1 ? Gold : Cyan);
        if (sinceTurn is >= 0 and < 0.7f) ReturnArrow(new(at.X + 27, -68), Vector2.UnitX);
        else if (charge == 1) Express(new(at.X + 27, -67), Gold);

        if (sinceDash >= 0 && sinceTurn < 0)
        {
            for (int i = -1; i <= 1; i += 2)
                Strip(at.X - 43, i * 10 - 2, 34, 5, 4, Cyan);
            Chevron(at + new Vector2(32, 0), Vector2.UnitX, 16, Gold);
        }
        Courier(at, Cyan, 0.86f);
        Courier(new(106, 0), Pink, 0.86f);
        if (sinceTurn < 0) AirMail(Vector2.Lerp(muzzle, contact, time / approach), -Vector2.UnitX, Pink, false);
        else if (sinceTurn < 1) AirMail(Vector2.Lerp(contact, muzzle, sinceTurn), Vector2.UnitX, Cyan, true);
        Rlgl.PopMatrix();
    }

    private void ScoreTip(float x, float elapsed)
    {
        const int hearts = 2;
        const float shot = 0.85f, life = hearts * shot + 0.8f;
        float time = elapsed % (2 * life);
        float age = time % life;
        int hits = Math.Min(hearts, (int)(age / shot));
        float sinceHit = age - hits * shot;
        int lives = time < life ? 2 : 1;
        if (hits == hearts) lives--;

        Strip(x - 264, 142, 190, 90, 15, Ink);
        Text(lives == 0 ? "1" : "0", x - 222, 184, 72, Cyan, true);
        Trophy(new(x - 162, 185), Gold);
        Text("0", x - 102, 184, 72, Pink, true);
        Strip(x + 4, 142, 250, 90, 15, Ink);
        Text($"x{lives}", x + 51, 185, 54, Paper);
        var portrait = bank.Get(game.Two.Character, Pose.Stand).Frames[0];
        stage.Sprite(portrait, new(x + 114, 185), 62f / portrait.Height, left: true, centered: true);
        for (int i = 0; i < hearts; i++)
            Heart((int)x + 226 - i * 56, 185, 7, i < hearts - hits ? Pink : Fade(Paper, 0.2f));

        Courier(new(x - 162, 323), Cyan, 1.75f);
        var rival = new Vector2(x + 151, 323);
        if (hits < hearts)
        {
            Courier(rival, Pink, 1.75f);
            AirMail(new(x - 86 + 185 * sinceHit / shot, 323), Vector2.UnitX * 1.6f, Cyan, false);
        }
        if (hits > 0 && sinceHit < 0.4f) Burst(rival, Pink, 0, ImpactKind.Hit, sinceHit / 0.4f);
        if (lives == 0) Text("+1", x - 61, 294, 75, Cyan, true);
    }
}
