using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;
using static RicochetPost.StageView;

namespace RicochetPost;

internal sealed partial class MatchView
{
    private void SeatStamp(Player player, float x, float y)
    {
        var tint = GetColor(player.Seat.Tint);
        Strip(x - 30, y - 16, 54, 32, 6, tint);
        string label = Label(player);
        Text(label, x, y - 1, label.Length > 2 ? 28 : 34, Ink, true);
    }

    private static void Express(Vector2 center, Color color)
    {
        for (int i = 0; i < 2; i++)
        {
            var tip = center + new Vector2(i * 10 - 1, 0);
            DrawLineEx(tip - new Vector2(7, 10), tip, 5, color);
            DrawLineEx(tip, tip - new Vector2(7, -10), 5, color);
        }
    }

    private void PlayerTags()
    {
        var a = TagAnchor(game.One, game.Two);
        var b = TagAnchor(game.Two, game.One);
        var gap = Vector2.Abs(b - a);
        if (game.One.Health > 0 && game.Two.Health > 0 && gap.X < 140 && gap.Y < 64)
        {
            // Keep the outer edges clear for damage marks, including during a dash over a seam.
            float split = MathF.CopySign(Math.Max(51, gap.X / 2), game.Two.Position.X - game.One.Position.X);
            float margin = 90 + Math.Abs(split);
            float middle = Math.Clamp((a.X + b.X) / 2, margin, Size.Width - margin);
            a.X = middle - split;
            b.X = middle + split;
        }
        PlayerTag(game.One, a, b);
        PlayerTag(game.Two, b, a);
    }

    private static Vector2 TagAnchor(Player player, Player rival)
    {
        var pos = World(player.Position);
        var other = World(rival.Position);
        bool below = pos.Y < 194 || (rival.Health > 0 && Math.Abs(pos.X - other.X) < 88
            && pos.Y - other.Y is > 35 and < 152 && pos.Y < Size.Height - 100);
        float y = pos.Y + (below ? 71 : -86);
        float x = pos.X;
        if (player.Aim.Y * (below ? 1 : -1) > 0.86f) x += pos.X < Size.Width / 2 ? 70 : -70;
        if (rival.Health > 0 && Math.Abs(x - other.X) < 88 && Math.Abs(y - other.Y) < 64)
        {
            float offset = MathF.CopySign(92, pos.X - other.X);
            x = other.X + offset;
            if (x < 49 || x > Size.Width - 49) x = other.X - offset;
        }
        return new(MathF.Round(Math.Clamp(x, 49, Size.Width - 49)), MathF.Round(y));
    }

    private void PlayerTag(Player player, Vector2 at, Vector2 other)
    {
        if (player.Health == 0) return;
        var pos = World(player.Position);
        var tint = GetColor(player.Seat.Tint);
        float x = at.X, y = at.Y;
        var tip = pos + new Vector2(0, y > pos.Y ? 35 : -49);
        DrawLineEx(at, tip, 9, Ink);
        DrawLineEx(at, tip, 5, tint);
        Strip(x - 48, y - 21, 88, 47, 8, Ink);
        SeatStamp(player, x - 13, y - 1);
        bool ready = player.DashCooldown == 0;
        if (ready) Express(new(x + 27, y), Gold);
        float charge = 1 - player.DashCooldown / player.DashRules.Cooldown;
        Strip(x - 44, y + 18, 80, 6, 1, Fade(Paper, 0.2f));
        Strip(x - 44, y + 18, 80 * charge, 6, 1, ready ? Gold : tint);
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            var spark = sparks[i];
            if (spark.Player != player || spark.Kind != ImpactKind.Hit) continue;
            // A hit can land during a successful return. Keep the lost heart off the shot path.
            float side = player == game.One ? -68 : 68;
            if (Math.Abs(y - other.Y) < 64) side = MathF.CopySign(68, x - other.X);
            if (x + side < 22 || x + side > Size.Width - 22) side = -side;
            int hx = (int)(x + side), hy = (int)(y - 17 * (clock - spark.Born) / Size.Trail);
            Heart(hx, hy, 6, Ink);
            Heart(hx, hy, 5, Paper);
            DrawLineEx(new(hx + 2, hy - 12), new(hx - 3, hy), 5, Ink);
            DrawLineEx(new(hx - 5, hy), new(hx + 4, hy), 5, Ink);
            DrawLineEx(new(hx + 3, hy), new(hx - 3, hy + 15), 5, Ink);
            break;
        }
    }

    private void Score()
    {
        Vitals(game.One, 1);
        Vitals(game.Two, -1);
        Strip(674, 0, 236, 76, 16, Ink);
        Text($"{game.One.Score}", 733, 36, 68, GetColor(Seat.One.Tint), true);
        Text($"{game.Two.Score}", 867, 36, 68, GetColor(Seat.Two.Tint), true);
        DrawRectangle(788, 10, 4, 23, Gold);
        Strip(792, 11, 21, 14, 3, Gold);
        Text($"{game.Round.Target}", 800, 52, 29, Paper);
        if (!game.Paused && game.Phase == Phase.Countdown)
            Text($"{Key(Keys.Pause)} / {Button(Buttons.Start)}   pause", 800, 870, 22, Paper);
    }

    private void Vitals(Player player, int direction)
    {
        int edge = direction > 0 ? 0 : Size.Width;
        int X(int inset) => edge + inset * direction;
        var tint = GetColor(player.Seat.Tint);
        int hearts = game.Round.Hearts;
        int columns = Math.Min(hearts, 6);
        int pitch = hearts > 6 ? 32 : 40;
        int end = 96 + columns * pitch;
        int width = end + (game.Round.Lives > 1 ? 62 : 0);
        Strip(direction > 0 ? -16 : Size.Width - width, 0, width + 16, 76, 16 * direction, Ink);
        SeatStamp(player, X(48), 38);
        for (int i = 0; i < hearts; i++)
        {
            int x = X(84 + pitch / 2 + i % columns * pitch);
            int y = hearts > 6 ? 21 + i / columns * 33 : 38;
            Heart(x, y, hearts > 6 ? 4 : 5, i < player.Health ? tint : Fade(Paper, 0.2f));
        }
        if (game.Round.Lives > 1)
        {
            var frame = bank.Get(player.Character, Pose.Stand).Frames[0];
            stage.Sprite(frame, new(X(end + 7), 38), 45f / frame.Height, direction < 0, centered: true);
            Text($"x{player.Lives}", X(end + 38), 38, 26, Paper);
        }
        if (player.Ammo > 0)
            Text($"{player.CurrentWeapon.Name} x{player.Ammo}", X(166), 100, 26, Bonus);
        else if (game.Round.Arsenal != (int)Loadout.Mixed)
            Text($"{player.CurrentWeapon.Name} ONLY", X(166), 100, 26, Bonus);
    }

    private static void Heart(int x, int y, int unit, Color tint)
    {
        int left = x - 7 * unit / 2;
        DrawRectangle(left + unit, y - 3 * unit, 2 * unit, unit, tint);
        DrawRectangle(left + 4 * unit, y - 3 * unit, 2 * unit, unit, tint);
        DrawRectangle(left, y - 2 * unit, 7 * unit, 2 * unit, tint);
        for (int row = 1; row <= 3; row++)
            DrawRectangle(left + row * unit, y + (row - 1) * unit, (7 - 2 * row) * unit, unit, tint);
    }
}
