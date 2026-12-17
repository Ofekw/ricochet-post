using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;
using static RicochetPost.StageView;

namespace RicochetPost;

internal sealed class MatchView : IDisposable
{
    private static readonly ScreenRow Size = Screen.Shared;
    private static readonly HotkeyRow Keys = Hotkey.Shared;
    private static readonly PadRow Buttons = Pad.Standard;
    private static readonly Color Ink = GetColor(Style.Arena.Ink);
    private static readonly Color Paper = GetColor(Style.Arena.Paper);
    private static readonly Color Bonus = GetColor(Style.Arena.Bonus);
    private static readonly Color Gold = GetColor(Style.Arena.Route);
    private readonly Font display = Typeface(Style.Arena.DisplayFont, 132);
    private readonly Font small = Typeface(Style.Arena.TextFont, 40);
    private readonly RenderTexture2D surface = NewTarget();
    private readonly List<(Vector2 At, Color Tint, float Born, ImpactKind Kind)> sparks = [];
    private readonly List<(Vector2 At, Color Tint, float Born)> trails = [];
    private readonly Arena arena;
    private readonly StageView stage;
    private readonly JazzBank bank;
    private readonly Duel game;
    private float clock;
    private float savedUntil;

    public MatchView(Arena arena, JazzBank bank, Duel game)
    {
        this.arena = arena;
        this.bank = bank;
        this.game = game;
        stage = new StageView(arena);
        SetTextureFilter(surface.Texture, TextureFilter.Bilinear);
        game.Impact += (position, seat, kind) => sparks.Add((World(position), GetColor(seat.Tint), clock, kind));
    }

    public static Rectangle Viewport
    {
        get
        {
            int w = GetScreenWidth(), h = GetScreenHeight();
            float scale = Math.Max(0.001f, Math.Min((float)w / Size.Width, (float)h / Size.Height));
            float width = Size.Width * scale, height = Size.Height * scale;
            return new((w - width) / 2, (h - height) / 2, width, height);
        }
    }

    private static Font Typeface(string file, int size)
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), file);
        if (File.Exists(path))
        {
            var characters = Enumerable.Range(32, 'z' - 31).ToArray();
            var font = LoadFontEx(path, size, characters, characters.Length);
            if (IsFontValid(font) && font.Texture.Id != GetFontDefault().Texture.Id)
            {
                SetTextureFilter(font.Texture, TextureFilter.Bilinear);
                return font;
            }
        }
        Console.Error.WriteLine($"Optional Windows font {file} unavailable; using the built-in pixel font.");
        return GetFontDefault();
    }

    private void Text(string text, float x, float y, int height, Color color, bool headline = false)
    {
        var font = headline ? display : small;
        float spacing = headline ? height * 0.025f : 0.8f;
        var extent = MeasureTextEx(font, text, height, spacing);
        DrawTextEx(font, text, new Vector2(x, y) - extent * 0.5f, height, spacing, color);
    }

    private static void Strip(float x, float y, float width, float height, float tilt, Color color)
    {
        var tl = new Vector2(x + tilt, y);
        var tr = new Vector2(x + width + tilt, y);
        var bl = new Vector2(x, y + height);
        var br = new Vector2(x + width, y + height);
        DrawTriangle(tl, bl, br, color);
        DrawTriangle(tl, br, tr, color);
    }

    private static string Key(KeyboardKey key) => key switch
    {
        KeyboardKey.Escape => "ESC",
        KeyboardKey.LeftShift => "L SHIFT",
        KeyboardKey.RightShift => "R SHIFT",
        KeyboardKey.RightControl => "R CTRL",
        _ => key.ToString().ToUpperInvariant()
    };

    private static string Button(GamepadButton button) => button switch
    {
        GamepadButton.RightFaceDown => "A",
        GamepadButton.RightFaceLeft => "X",
        GamepadButton.RightFaceRight => "B",
        GamepadButton.RightFaceUp => "Y",
        GamepadButton.LeftTrigger1 => "LB",
        GamepadButton.LeftTrigger2 => "LT",
        GamepadButton.RightTrigger1 => "RB",
        GamepadButton.RightTrigger2 => "RT",
        GamepadButton.MiddleRight => "START",
        _ => throw new ArgumentOutOfRangeException(nameof(button))
    };

    public void Draw(float dt, Couch couch, MatchAudio audio)
    {
        if (!game.Paused) clock += dt;
        sparks.RemoveAll(spark => clock - spark.Born >= Size.Trail);
        trails.RemoveAll(dot => clock - dot.Born >= Size.Trail);
        BeginTextureMode(surface);
        ClearBackground(Ink);
        stage.DrawMap(clock, game.Phase == Phase.Select);
        if (game.Phase == Phase.Select) Selection(couch);
        else
        {
            DrawRectangle(0, 0, Size.Width, Size.Height, Fade(Ink, 0.13f));
            Score();
            foreach (var item in Pickup.All)
                if (game.Available(item)) Reward(item);
            foreach (var (at, color, born) in trails)
            {
                float strength = 1 - (clock - born) / Size.Trail;
                DrawCircleV(at, 2 + 3 * strength, Fade(color, strength));
            }
            foreach (var shot in game.Shots) Projectile(shot);
            Effects();
            var gap = game.Two.Position - game.One.Position;
            int split = gap.LengthSquared() < 82 * 82 ? (gap.X >= 0 ? 32 : -32) : 0;
            DrawPlayer(game.One, -split);
            DrawPlayer(game.Two, split);
            if (game.Paused) Banner("PAUSED",
                $"{Key(Keys.Pause)} / {Button(Buttons.Start)}   resume       {Key(Keys.Lobby)} / {Button(Buttons.Back)}   choose again", Paper);
            else if (game.Phase == Phase.Countdown)
            {
                int n = (int)MathF.Ceiling(game.Timer * 3 / game.CountIn);
                float remaining = game.Timer * 3 / game.CountIn - n + 1;
                DrawCircle(800, 470, 58, Fade(Ink, 0.91f));
                DrawRing(new(800, 470), 53, 58, -90, -90 + 360 * remaining, 64, Paper);
                Text($"{n}", 800, 467, 82, Paper, true);
            }
            else if (game.Phase is Phase.Point or Phase.Won)
                Result();
        }
        if (!audio.Available || audio.Muted)
            Text(audio.Available ? "MUTED" : "NO AUDIO", 1490, 866, 23, Paper);
        if (clock < savedUntil)
            Text("Saved to captures", 147, 866, 23, Paper);
        EndTextureMode();
        BeginDrawing();
        ClearBackground(Color.Black);
        Blit(surface, Viewport);
        EndDrawing();
    }

    private void Result()
    {
        if (game.Winner is not { } winner)
        {
            Banner("TRADE", $"Roof replay   /   {Rules.Duel.BonusWeapon.Name} x{Rules.Duel.TradeAmmo} each", Paper);
            return;
        }
        string trick = game.Finisher switch
        {
            { Returned: true } => "RETURN TO SENDER",
            { Wrapped: true, Bounces: > 0 } => "WRAP + BANK",
            { Wrapped: true } => "WRAP SHOT",
            { Bounces: > 0 } => "BANK SHOT",
            _ => ""
        };
        bool won = game.Phase == Phase.Won;
        string title = $"{winner.Seat.Label} {(won ? "WINS" : "SCORES")}";
        string next = won ? "Press fire to pick again" : "Swap sides";
        string score = $"{game.One.Score}  :  {game.Two.Score}";
        Banner(title, trick.Length == 0 ? $"{score}     {next}" : $"{trick}     {score}     {next}",
            GetColor(winner.Seat.Tint));
    }

    private void Selection(Couch couch)
    {
        DrawRectangle(0, 0, Size.Width, Size.Height, Fade(Ink, 0.83f));
        var one = GetColor(Seat.One.Tint);
        var two = GetColor(Seat.Two.Tint);
        Strip(-70, 83, 539, 7, 7, one);
        Strip(1130, 83, 540, 7, 7, two);
        Text(Size.Title.ToUpperInvariant(), 800, 85, 116, Paper, true);
        Text($"SOLDAT   /   {Rules.Duel.Stage.Name}     +     JJ2     /     FIRST TO {Rules.Duel.Target}",
            800, 165, 28, Paper);
        SelectSeat(game.One, 401, couch.FirstPad);
        SelectSeat(game.Two, 1199, couch.SecondPad);
        Strip(737, 340, 102, 92, 24, Paper);
        Text("VS", 800, 385, 70, Ink, true);
        Text("Shots wrap too. Dash into one to send it back, or fire down to dig.", 800, 811, 26, Gold);
        Text($"{Key(Keys.Fullscreen)}  fullscreen      {Key(Keys.Mute)}  sound      {Key(Keys.Capture)}  screenshot      {Key(Keys.Pause)}  quit",
            800, 860, 23, Fade(Paper, 0.78f));
    }

    private void SelectSeat(Player player, int x, int controller)
    {
        var seat = player.Seat;
        var fighter = player.Character;
        var tint = GetColor(seat.Tint);
        bool left = player == game.Two;
        string jump = Key(seat.Jump);
        string fire = Key(seat.Fire);
        string move = $"{Key(seat.Left)} / {Key(seat.Right)}";
        string device = controller >= 0 ? $"PAD {controller + 1}" : seat.Mouse ? "KEYS + MOUSE" : "KEYS";
        Text($"{seat.Label}   /   {device}", x, 229, 32, tint);

        // A dotted flight path previews the selected airborne move before either player locks in.
        for (int i = 0; i <= 30; i++)
        {
            float u = i / 30f;
            float h = fighter.GlideLimit > 0 ? MathF.Sin(u * 2.2f) : Math.Abs(MathF.Sin(u * MathF.PI * 2));
            float y = 439 - 112 * h;
            float px = x + (left ? -1 : 1) * (u - 0.5f) * 386;
            DrawCircleV(new(px, y), i == (int)(clock * 16) % 31 ? 7 : 3, Fade(tint, 0.7f));
        }
        DrawEllipse(x, 467, 115, 13, Fade(Ink, 0.9f));
        var sprite = bank.Get(fighter, Pose.Stand).At(clock);
        stage.Sprite(sprite, new(x, 368 + 3 * MathF.Sin(clock * 3 + (left ? 2 : 0))), 4.2f, left);
        if (!player.Ready)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                var arrow = new Vector2(x + d * (246 + MathF.Sin(clock * 5) * 4), 374);
                DrawLineEx(arrow, arrow + new Vector2(-d * 20, -20), 8, tint);
                DrawLineEx(arrow, arrow + new Vector2(-d * 20, 20), 8, tint);
            }
        }
        Text(fighter.Name.ToUpperInvariant(), x, 518, 83, Paper, true);
        Text(fighter.Ability, x, 579, 34, tint);
        Text(fighter.Hint, x, 613, 27, Paper);
        Strip(x - 286, 649, 558, 62, 14, player.Ready ? tint : Fade(tint, 0.17f));
        if (player.Ready)
            Text("READY   /   " + (controller >= 0 ? Button(Buttons.Back) : jump) + " to change", x, 680, 29, Ink);
        else
            Text(controller >= 0 ? $"D-PAD  switch     {Button(Buttons.Jump)}  ready" : $"{move}  switch     {fire}  ready",
                x, 680, 28, tint);
        string motion = controller >= 0
            ? $"{Button(Buttons.Jump)} / {Button(Buttons.AltJump)}  jump    {Button(Buttons.Dash)}  dash"
            : $"{jump}  jump    {Key(seat.Dash)}  dash";
        string aim = controller >= 0
            ? $"{Button(Buttons.Fire)} / {Button(Buttons.Trigger)}  fire    R stick  aim"
            : $"{fire}  fire    {Key(seat.Up)} / {Key(seat.Down)}  aim" + (seat.Mouse ? "    Click  free aim" : "");
        Text(motion, x, 735, 25, Paper);
        Text(aim, x, 766, 25, Paper);
    }

    // A sprite crossing a seam is visible on both sides, but has only one name tag.
    private static IEnumerable<Vector2> Copies(Vector2 p, float margin)
    {
        yield return p;
        float x = p.X < margin ? Size.Width : p.X > Size.Width - margin ? -Size.Width : 0;
        float y = p.Y < margin ? Size.Height : p.Y > Size.Height - margin ? -Size.Height : 0;
        if (x != 0) yield return p + new Vector2(x, 0);
        if (y != 0) yield return p + new Vector2(0, y);
        if (x != 0 && y != 0) yield return p + new Vector2(x, y);
    }

    private void DrawPlayer(Player player, int shift)
    {
        if (player.Health == 0) return;
        var pos = World(player.Position);
        var tint = GetColor(player.Seat.Tint);
        var pose = player.HitTime > Rules.Duel.HitGrace * 0.55f ? Pose.Hurt
            : player.Gliding || (player.AirJumped && player.Velocity.Y < 0) ? player.Character.AirPose
            : player.Flash > 0 ? (player.Grounded ? Pose.Fire : Pose.AirFire)
            : !player.Grounded ? (player.Velocity.Y < 0 ? Pose.Rise : Pose.Fall)
            : Math.Abs(player.Velocity.X) > 40 ? Pose.Run : Pose.Stand;
        var frame = bank.Get(player.Character, pose).At(clock * pose.Rate);
        float lift = 0;
        if (player.Grounded)
        {
            // Align the boots to the floor without cancelling the run cycle's vertical motion.
            var idle = bank.Get(player.Character, Pose.Stand).Frames[0];
            lift = (idle.Height + idle.OffsetY) * Size.SpriteScale - Motion.Arena.Radius;
        }
        foreach (var copy in Copies(pos, 100)) Body(player, copy, frame, tint, lift);

        int side = pos.Y < 190 ? 1 : -1;
        if (shift == 0 && player.Aim.Y * side > 0.9f) shift = player.Aim.X > 0 ? -48 : 48;
        int margin = 31 + Math.Abs(shift);
        float tagX = Math.Clamp(pos.X, margin, Size.Width - margin) + shift;
        float tagY = pos.Y + (side > 0 ? 69 : -Math.Max(69, 24 + lift - frame.OffsetY * Size.SpriteScale));
        DrawLineEx(new(tagX, tagY - side * 14), new(pos.X, pos.Y + side * 39), 4, tint);
        Strip(tagX - 28, tagY - 15, 52, 34, 5, Ink);
        Strip(tagX - 25, tagY - 12, 46, 25, 4, tint);
        Text(player.Seat.Label, tagX, tagY, 23, Ink);
        float ready = 1 - player.DashCooldown / Dash.Return.Cooldown;
        Strip(tagX - 25, tagY + 15, 46 * ready, 4, 1, player.DashCooldown == 0 ? Gold : tint);
    }

    private void Body(Player player, Vector2 pos, SpriteFrame frame, Color tint, float lift)
    {
        if (player.Grounded) DrawEllipse((int)pos.X, (int)(pos.Y + Motion.Arena.Radius), 23, 5, Fade(Ink, 0.72f));
        if (player.Dashing)
        {
            var tail = -player.Aim * 76;
            for (int i = -1; i <= 1; i++)
            {
                var end = pos + Vector2.UnitY * i * 14;
                DrawLineEx(end + tail * (i == 0 ? 1.2f : 0.85f), end, 7, Fade(tint, 0.78f));
            }
            DrawRing(pos, 33, 38, player.Aim.X < 0 ? 100 : -80, player.Aim.X < 0 ? 260 : 80, 24, Gold);
        }
        if (player.Shield > 0)
        {
            DrawCircleV(pos, 39, Fade(tint, 0.2f));
            DrawRing(pos, 36, 39, -90, -90 + 360 * player.Shield / Rules.Duel.ShieldTime, 56, tint);
            for (int i = 0; i < 4; i++)
            {
                float angle = 4 * clock + MathF.PI / 2 * i;
                var bubble = pos + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 37;
                stage.Sprite(bank.Get(Art.Bubble).At(clock), bubble, 1.35f, centered: true, shadow: false);
            }
        }
        float flash = Math.Clamp((player.HitTime / Rules.Duel.HitGrace - 0.55f) * 2, 0, 1);
        stage.Sprite(frame, pos - Vector2.UnitY * lift, Size.SpriteScale, player.Aim.X < 0, rim: tint, flash: flash);
        var origin = pos + (player.Muzzle - player.Position);
        DrawLineEx(origin + player.Aim * 37, origin + player.Aim * 46, 3.5f, tint);
        if (player.Flash > 0) DrawCircleV(origin + player.Aim * 28, 8 * player.Flash / Size.Flash, Paper);
    }

    private void Reward(PickupRow pickup)
    {
        var pos = World(arena.Bonus(pickup));
        var tint = pickup == Pickup.Shield ? Paper : Bonus;
        pos.Y += 4 * MathF.Sin(clock * 3.8f);
        DrawCircleV(pos, 25, Fade(Ink, 0.72f));
        DrawRing(pos, 22, 25, clock * 110, clock * 110 + 270, 32, tint);
        stage.Sprite(bank.Get(pickup.Icon).At(clock), pos, pickup.Size, centered: true);
        Strip(pos.X - 61, pos.Y - 56, 116, 26, 6, Ink);
        Text(pickup.Name, pos.X, pos.Y - 43, 21, tint);
    }

    private void Projectile(Shot shot)
    {
        var position = World(shot.Position);
        var velocity = shot.Velocity;
        var tint = GetColor(shot.Owner.Seat.Tint);
        bool trace = shot.Returned || shot.Weapon.Bounces > 0;
        if (!game.Paused && trace) trails.Add((position, tint, clock));
        var frame = bank.Get(shot.Weapon.Sprite).At(shot.Age);
        foreach (var p in Copies(position, 48))
        {
            if (!trace) DrawLineEx(p - velocity * Math.Min(0.036f, shot.Age), p, 5, tint);
            DrawCircleV(p, shot.Weapon.Radius + 5, Fade(tint, 0.55f));
            if (shot.Returned) DrawRing(p, 12, 15, 0, 360, 24, Gold);
            stage.Sprite(frame, p, 1.9f, degrees: MathF.Atan2(velocity.Y, velocity.X) * 180 / MathF.PI,
                centered: true, shadow: false);
        }
    }

    private void Effects()
    {
        foreach (var (at, color, born, kind) in sparks)
        {
            float t = (clock - born) / Size.Trail;
            foreach (var pos in Copies(at, 70))
            {
                if (kind == ImpactKind.AirJump)
                    DrawEllipseLines((int)pos.X, (int)pos.Y + 22, 18 + t * 23, 5 + t * 6, Fade(color, 1 - t));
                else if (kind is ImpactKind.Block or ImpactKind.Wrap or ImpactKind.Collect)
                    DrawRing(pos, 14 + t * 47, 21 + t * 47, 0, 360, 40, Fade(color, 1 - t));
                else
                    Burst(pos, color, born, kind, t);
            }
            if (kind == ImpactKind.Return)
            {
                float x = Math.Clamp(at.X, 75, Size.Width - 75);
                float y = at.Y < 210 ? at.Y + 99 : at.Y - 99;
                Strip(x - 69, y - 17, 130, 34, 8, Ink);
                Text("RETURN!", x, y, 30, Gold, true);
            }
        }
    }

    private static void Burst(Vector2 pos, Color tint, float born, ImpactKind kind, float t)
    {
        if (kind is ImpactKind.Bank or ImpactKind.Return)
            DrawRing(pos, 6 + t * 42, 11 + t * 42, 0, 360, 32, Fade(Gold, 1 - t));
        for (int i = 0; i < 8; i++)
        {
            float angle = i * MathF.PI / 4 + born;
            var ray = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            if (kind == ImpactKind.Chip)
            {
                var chip = pos + ray * (14 + t * 44) + Vector2.UnitY * t * t * 36;
                DrawRectangleV(chip, new(7, 7), Fade(i % 2 == 0 ? Gold : tint, 1 - t));
                continue;
            }
            var color = i % 2 == 0 ? Paper : tint;
            DrawLineEx(pos + ray * (6 + t * 38), pos + ray * (33 + t * 24), 5, Fade(color, 1 - t));
        }
    }

    private void Score()
    {
        Strip(665, 0, 250, 86, 20, Fade(Ink, 0.94f));
        Text($"{game.One.Score}", 743, 38, 65, GetColor(Seat.One.Tint), true);
        Text(":", 800, 37, 50, Paper, true);
        Text($"{game.Two.Score}", 857, 38, 65, GetColor(Seat.Two.Tint), true);
        Text($"FIRST TO {Rules.Duel.Target}", 800, 108, 22, Paper);
        foreach (var player in new[] { game.One, game.Two })
        {
            var tint = GetColor(player.Seat.Tint);
            bool left = player == game.One;
            int x = left ? 170 : Size.Width - 170;
            Strip(x - 173, 0, 342, 90, left ? 22 : -22, Fade(Ink, 0.94f));
            Text($"{player.Seat.Label}  /  {player.Character.Name.ToUpperInvariant()}", x, 26, 36, Paper, true);
            for (int i = 0; i < Rules.Duel.Hearts; i++)
                Strip(x - 126 + (left ? i : Rules.Duel.Hearts - 1 - i) * 62, 56, 55, 16, 6,
                    i < player.Health ? tint : Fade(Paper, 0.18f));
            if (player.Ammo > 0)
                Text($"{Rules.Duel.BonusWeapon.Name} x{player.Ammo}", x, 111, 25, Bonus);
        }
        if (!game.Paused && game.Phase != Phase.Won)
            Text($"{Key(Keys.Pause)} / {Button(Buttons.Start)}   pause", 800, 870, 22, Paper);
    }

    private void Banner(string title, string hint, Color tint)
    {
        DrawRectangle(0, 0, Size.Width, Size.Height, Fade(Ink, 0.38f));
        Strip(308, 343, 930, 200, 54, Ink);
        Strip(308, 543, 930, 7, 2, tint);
        Text(title, 800, 412, 106, tint, true);
        Text(hint, 800, 497, 29, Paper);
    }

    public void Capture(string file, bool notify = false)
    {
        var image = LoadImageFromTexture(surface.Texture);
        try
        {
            if (!IsImageValid(image)) throw new InvalidOperationException("No game surface for capture.");
            ImageFlipVertical(ref image);
            if (!ExportImage(image, file)) throw new IOException($"Could not save game-only capture: {file}");
            if (notify) savedUntil = clock + 2;
        }
        finally { UnloadImage(image); }
    }

    public void Dispose()
    {
        stage.Dispose();
        if (small.Texture.Id != GetFontDefault().Texture.Id) UnloadFont(small);
        if (display.Texture.Id != GetFontDefault().Texture.Id) UnloadFont(display);
        UnloadRenderTexture(surface);
    }
}
