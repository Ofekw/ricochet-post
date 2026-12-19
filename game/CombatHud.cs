using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;
using static RicochetPost.StageView;

namespace RicochetPost;

internal sealed partial class MatchView
{
    private readonly Dictionary<Player, (int Health, int Restored, float Born)> health = [];

    private void TrackHealth(Player player, bool collecting = false)
    {
        int previous = health.GetValueOrDefault(player).Health;
        if (previous == player.Health) return;
        int restored = collecting && previous > 0 ? Math.Max(0, player.Health - previous) : 0;
        health[player] = (player.Health, restored, clock);
    }

    private int Restored(Player player)
    {
        var change = health.GetValueOrDefault(player);
        return clock - change.Born < 0.36f ? change.Restored : 0;
    }

    private void SeatStamp(Player player, float x, float y, bool compact = false)
    {
        var tint = GetColor(player.Seat.Tint);
        float width = compact ? 34 : 54;
        Strip(x - width / 2 - 3, y - 16, width, 32, 6, tint);
        Line(Label(player), x, y - 1, 34, width - 4, Ink, true, center: true);
    }

    private static void Express(Vector2 center, Color color, int direction = 1)
    {
        for (int i = 0; i < 2; i++)
        {
            var tip = center + new Vector2((i * 10 - 1) * direction, 0);
            DrawLineEx(tip - new Vector2(7 * direction, 10), tip, 5, color);
            DrawLineEx(tip, tip - new Vector2(7 * direction, -10), 5, color);
        }
    }

    private static void ReturnArrow(Vector2 center, Vector2 heading, bool option = false)
    {
        // Only a completed return gets a filled stamp.
        if (!option) Strip(center.X - 16, center.Y - 16, 28, 32, 5, Gold);
        var color = option ? Gold : Ink;
        float scale = option ? 0.8f : 1;
        heading *= scale;
        var side = new Vector2(-heading.Y, heading.X);
        var bend = center - heading * 4 - side * 2;
        float angle = MathF.Atan2(heading.Y, heading.X) * 180 / MathF.PI;
        DrawRing(bend, 4 * scale, 10 * scale, angle + 90, angle + 270, 12, color);
        DrawLineEx(bend - side * 7, bend - side * 7 + heading * 11, 6 * scale, color);
        var neck = center + side * 5;
        DrawLineEx(bend + side * 7, neck + heading, 6 * scale, color);
        DrawTriangle(neck + heading * 13, neck - side * 8, neck + side * 8, color);
    }

    private void PlayerTags()
    {
        var a = TagAnchor(game.One, game.Two);
        var b = TagAnchor(game.Two, game.One);
        var gap = b - a;
        if (game.One.Health > 0 && game.Two.Health > 0 && CloseTags(gap))
        {
            // Keep the outer edges clear for damage marks, including during a dash over a seam.
            float split = MathF.CopySign(Math.Max(51, Math.Abs(gap.X) / 2), game.Two.Position.X - game.One.Position.X);
            float margin = 98 + Math.Abs(split);
            float middle = Math.Clamp((a.X + b.X) / 2, margin, Size.Width - margin);
            a.X = middle - split;
            b.X = middle + split;
        }
        PlayerTag(game.One, a, b);
        PlayerTag(game.Two, b, a);
    }

    private static bool CloseTags(Vector2 gap) => Math.Abs(gap.X) < 140 && Math.Abs(gap.Y) < 64;

    private Vector2 TagAnchor(Player player, Player rival)
    {
        var pos = World(player.Position);
        var other = World(rival.Position);
        bool crowded = rival.Health > 0 && Math.Abs(pos.X - other.X) < 88 && pos.Y - other.Y is > 35 and < 152;
        bool below = pos.Y < 194 || (pos.Y < Size.Height - 100 && (crowded || ShardsOverhead(player, rival)));
        float y = pos.Y + (below ? 71 : -86);
        float x = pos.X;
        if (FiringAim(player).Y * (below ? 1 : -1) > 0.86f) x += pos.X < Size.Width / 2 ? 70 : -70;
        if (rival.Health > 0 && Math.Abs(x - other.X) < 88 && Math.Abs(y - other.Y) < 64)
        {
            float offset = MathF.CopySign(92, pos.X - other.X);
            x = other.X + offset;
            if (x < 49 || x > Size.Width - 49) x = other.X - offset;
        }
        return new(MathF.Round(Math.Clamp(x, 49, Size.Width - 49)), MathF.Round(y));
    }

    private bool ShardsOverhead(Player player, Player rival)
    {
        if (flights.Count == 0) return false;
        // Knockback can lift one courier less than a pixel off a shared landing.
        var offset = Arena.Delta(player.Position, rival.Position);
        bool paired = rival.Health > 0 && CloseTags(offset)
            && (player.Grounded && rival.Grounded || Math.Abs(offset.Y) < 1);
        if (!player.Grounded && !(paired && rival.Grounded)) return false;
        var origin = paired ? player.Position + offset / 2 : player.Position;
        foreach (var shot in flights.Keys)
        {
            if (!shot.Fragment) continue;
            var gap = Arena.Delta(origin, shot.Position);
            if (Math.Abs(gap.X) < 200 && gap.Y is > -150 and < -30) return true;
        }
        return false;
    }

    private void PlayerTag(Player player, Vector2 at, Vector2 other)
    {
        if (player.Health == 0) return;
        var pos = World(player.Position);
        var tint = GetColor(player.Seat.Tint);
        float x = at.X, y = at.Y;
        var tip = pos + new Vector2(Shoulder(player), y > pos.Y ? 35 : -49);
        DrawLineEx(at, tip, 9, Ink);
        DrawLineEx(at, tip, 5, tint);
        Strip(x - 48, y - 21, 88, 47, 8, Ink);
        bool ready = player.DashCooldown == 0;
        float charge = 1 - player.DashCooldown / player.DashRules.Cooldown;
        Strip(x - 44, y + 18, 80, 6, 1, Fade(Paper, 0.2f));
        Strip(x - 44, y + 18, 80 * charge, 6, 1, ready ? Gold : tint);
        var heading = Vector2.Zero;
        float hurt = 0;
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            var spark = sparks[i];
            if (spark.Player != player) continue;
            if (spark.Kind == ImpactKind.Return)
            {
                if (clock - spark.Born < 0.15f) heading = spark.Stroke.Heading;
                break;
            }
            if (spark.Kind != ImpactKind.Hit) continue;
            hurt = 1 - (clock - spark.Born) / Size.Trail;
            break;
        }
        int counter = player == game.One ? fuseSide.One : fuseSide.Two;
        if (heading != Vector2.Zero) counter = 0;
        SeatStamp(player, counter == 0 ? x - 13 : x, y - 1, compact: counter != 0);
        if (heading != Vector2.Zero) ReturnArrow(new(x + 27, y - 1), heading);
        else if (counter != 0)
        {
            ReturnArrow(new(x + counter * 32, y - 1), Vector2.UnitX * counter, option: true);
            Express(new(x - counter * 31, y), Gold, -counter);
        }
        else if (ready) Express(new(x + 27, y), Gold);

        float side = player == game.One ? -72 : 72;
        if (Math.Abs(y - other.Y) < 64) side = MathF.CopySign(72, x - other.X);
        if (x + side < 25 || x + side > Size.Width - 25) side = -side;
        var mark = at + Vector2.UnitX * side;
        if (Restored(player) > 0)
        {
            Heart((int)mark.X, (int)y, 7, Ink);
            Heart((int)mark.X, (int)y, 6, Bonus);
            PickupGlyph(Pickup.Patch.Id, mark - Vector2.UnitY * 3, 12, Ink);
        }
        else if (hurt > 0)
        {
            int hx = (int)mark.X, hy = (int)(y - 17 * (1 - hurt));
            Heart(hx, hy, 6, Ink);
            Heart(hx, hy, 5, Paper);
            DrawLineEx(new(hx + 2, hy - 12), new(hx - 3, hy), 5, Ink);
            DrawLineEx(new(hx - 5, hy), new(hx + 4, hy), 5, Ink);
            DrawLineEx(new(hx + 3, hy), new(hx - 3, hy + 15), 5, Ink);
        }
        else if (player.Power is { } power)
        {
            // Keep the star inboard when the shorter firing lane crosses the seam.
            if (power == Pickup.Surge && Math.Abs(x - other.X) > Size.Width / 2)
                mark.X = x + MathF.CopySign(72, other.X - x);
            PowerSeal(mark, player, power);
        }
    }

    private static void PowerSeal(Vector2 at, Player player, PickupRow power)
    {
        float remaining = player.PowerTime / player.PowerDuration;
        DrawCircleV(at, 25, Ink);
        DrawRing(at, 18, 23, -90, 270, 32, Fade(Paper, 0.2f));
        DrawRing(at, 18, 23, -90, -90 + 360 * remaining, 32, Bonus);
        PickupGlyph(power.Id, at, 15, Paper);
        for (int i = 0; i < player.Armor; i++)
        {
            float x = at.X - 19 + 19 * i;
            Strip(x - 2, at.Y + 17, 21, 11, 3, Ink);
            Strip(x, at.Y + 19, 16, 7, 2, Paper);
        }
    }

    private void Score()
    {
        Vitals(game.One, 1);
        Vitals(game.Two, -1);
        if (!game.Paused && game.Phase == Phase.Point && game.Winner != null && PostmarkAge >= 0) return;
        Strip(674, 0, 236, 76, 16, Ink);
        Text($"{game.One.Score}", 733, 36, 68, GetColor(Seat.One.Tint), true);
        Text($"{game.Two.Score}", 867, 36, 68, GetColor(Seat.Two.Tint), true);
        ScoreFlag(800, 36);
        if (!game.Paused && game.Phase == Phase.Countdown)
            Text($"{Key(Keys.Pause)} / {Button(Buttons.Start)}   pause", 800, 870, 22, Paper);
    }

    private void ScoreFlag(int x, int y)
    {
        DrawRectangle(x - 12, y - 26, 4, 23, Gold);
        Strip(x - 8, y - 25, 21, 14, 3, Gold);
        Text($"{game.Round.Target}", x, y + 16, 29, Paper);
    }

    private void Vitals(Player player, int direction)
    {
        TrackHealth(player);
        int restored = Restored(player);
        int edge = direction > 0 ? 0 : Size.Width;
        int X(int inset) => edge + inset * direction;
        var tint = GetColor(player.Seat.Tint);
        int hearts = game.Round.Hearts;
        int columns = Math.Min(hearts, 6);
        // Leave the roof passage arrows clear even with lives and a full magazine.
        int pitch = hearts > 6 || (hearts == 6 && game.Round.Lives > 1) ? 32 : 40;
        int end = 96 + columns * pitch;
        int stock = end + (game.Round.Lives > 1 ? 62 : 0);
        bool equipped = player.Health > 0;
        int width = stock + (equipped ? 88 : 0);
        Strip(direction > 0 ? -16 : Size.Width - width, 0, width + 16, 76, 16 * direction, Ink);
        SeatStamp(player, X(48), 38);
        for (int i = 0; i < hearts; i++)
        {
            int x = X(84 + pitch / 2 + i % columns * pitch);
            int y = hearts > 6 ? 21 + i / columns * 33 : 38;
            bool patched = i < player.Health && i >= player.Health - restored;
            Heart(x, y, pitch / 8, patched ? Bonus : i < player.Health ? tint : Fade(Paper, 0.2f));
            if (patched) PickupGlyph(Pickup.Patch.Id, new(x, y - 2), pitch / 4, Ink);
        }
        if (game.Round.Lives > 1)
        {
            var frame = bank.Get(player.Character, Pose.Stand).Frames[0];
            stage.Sprite(frame, new(X(end + 7), 38), 45f / frame.Height, direction < 0, centered: true);
            Text($"x{player.Lives}", X(end + 38), 38, 26, Paper);
        }
        if (!equipped) return;
        var weapon = player.CurrentWeapon.Id;
        // The Blaster points right on both seats. Keep its tip clear of the left seat's loop.
        int inset = direction > 0 && weapon == nameof(Weapon.Blaster) ? 13 : 20;
        PickupGlyph(weapon, new(X(stock + inset), 38), 21, Bonus);
        int count = X(stock + 62);
        if (player.Ammo > 0) Text($"{player.Ammo}", count, 37, 38, Paper, true);
        else Unlimited(new(count, 38));

        if (game.Paused || game.Phase != Phase.Fight || player.Charge > 0) return;
        float dash = player.DashCooldown - (player.DashRules.Cooldown - player.DashRules.Duration);
        float wait = Math.Max(player.ShotCooldown, dash);
        // Use one scale across weapon swaps. Widen short waits and keep a visible gap through the last locked tick.
        const int track = 80;
        float gap = wait > 0 ? Math.Min(track, 8 + 68 * MathF.Sqrt(wait)) : 0;
        int left = X(stock + 44) - track / 2;
        Strip(left, 63, track, 6, 1, Fade(Paper, 0.3f));
        Strip(left, 63, track - gap, 6, 1, dash > player.ShotCooldown ? Steel : Bonus);
    }

    private static void Unlimited(Vector2 at)
    {
        DrawRing(at - Vector2.UnitX * 12, 5, 12, 45, 315, 20, Paper);
        DrawRing(at + Vector2.UnitX * 12, 5, 12, 225, 495, 20, Paper);
        DrawLineEx(at - new Vector2(6, 6), at + new Vector2(6, 6), 7, Paper);
        DrawLineEx(at - new Vector2(6, -6), at + new Vector2(6, -6), 7, Paper);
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
