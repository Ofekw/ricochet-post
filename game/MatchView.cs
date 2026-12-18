using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;
using static RicochetPost.StageView;

namespace RicochetPost;

internal sealed partial class MatchView : IDisposable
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
    private readonly Arena arena;
    private readonly StageView stage;
    private readonly JazzBank bank;
    private readonly GameMenu menu;
    private readonly Duel game;
    private float clock;
    private float savedUntil;

    public MatchView(Arena arena, JazzBank bank, GameMenu menu)
    {
        this.arena = arena;
        this.bank = bank;
        this.menu = menu;
        game = menu.Match;
        stage = new StageView(arena);
        SetTextureFilter(surface.Texture, TextureFilter.Bilinear);
        SetTextureFilter(preview.Texture, TextureFilter.Bilinear);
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
        if (menu.Items.Count != 0) menuClock += dt;
        if (game.Phase is Phase.Select or Phase.Countdown)
        {
            sparks.Clear();
            flights.Clear();
            crossings.Clear();
        }
        else sparks.RemoveAll(spark => clock - spark.Born >= Size.Trail);
        if (menu.Page is MenuPage.Home or MenuPage.Map) DrawPreview();
        BeginTextureMode(surface);
        ClearBackground(Ink);
        stage.DrawMap(clock, game.Phase == Phase.Select && menu.Page != MenuPage.Fighters);
        if (menu.Page == MenuPage.Fighters) Selection(couch);
        else if (game.Phase != Phase.Select)
        {
            DrawRectangle(0, 0, Size.Width, Size.Height, Fade(Ink, 0.13f));
            Score();
            foreach (var item in Pickup.All)
                if (game.Available(item)) Reward(item);
            Effects();
            ShotTrails();
            DrawPlayer(game.One);
            DrawPlayer(game.Two);
            PlayerTags();
            ShotHeads();
            if (!game.Paused && game.Phase == Phase.Countdown)
            {
                int n = (int)MathF.Ceiling(game.Timer * 3 / game.CountIn);
                float remaining = game.Timer * 3 / game.CountIn - n + 1;
                DrawCircle(800, 470, 58, Fade(Ink, 0.91f));
                DrawRing(new(800, 470), 53, 58, -90, -90 + 360 * remaining, 64, Paper);
                Text($"{n}", 800, 467, 82, Paper, true);
            }
            else if (!game.Paused && game.Phase == Phase.Point) Result();
            else if (!game.Paused && game.Phase == Phase.Respawn)
            {
                string who = game.One.Health > 0 ? Label(game.Two) : game.Two.Health > 0 ? Label(game.One) : "BOTH";
                Banner("NEXT LIFE", $"{who}   /   Back in {game.Timer:0.0} s", Gold);
            }
        }
        if (menu.Items.Count != 0) DrawMenu(couch, audio);
        else if (!audio.Available || menu.Muted)
            Text(audio.Available ? "MUTED" : "NO AUDIO", 1490, 866, 23, Paper);
        if (clock < savedUntil && menu.Page == MenuPage.Play)
            Text("Saved to captures", 147, 866, 23, Paper);
        EndTextureMode();
        BeginDrawing();
        ClearBackground(Color.Black);
        Blit(surface, Viewport);
        EndDrawing();
    }

    private string Label(Player player) => player == game.Two && game.Opponent != null ? "CPU" : player.Seat.Label;

    private string Trick() => game.Finisher switch
    {
        { Returned: true } => "RETURN TO SENDER",
        { Wrapped: true, Bounces: > 0 } => "WRAP + BANK",
        { Wrapped: true } => "WRAP SHOT",
        { Bounces: > 0 } => "BANK SHOT",
        _ => ""
    };

    private void Result()
    {
        if (game.Winner is not { } winner)
        {
            string type = game.Trades == 1 ? "Roof replay" : "Split starts: try a wrap shot";
            string ammo = game.Round.Arsenal == (int)Loadout.Mixed
                ? $"   /   {game.Round.BonusWeapon.Name} x{game.Round.TradeAmmo} each" : "";
            Banner("TRADE", type + ammo, Paper);
            return;
        }
        string trick = Trick();
        string score = $"{game.One.Score}  :  {game.Two.Score}";
        Banner($"{Label(winner)} SCORES", (trick.Length == 0 ? "" : $"{trick}     ") + $"{score}     Swap sides",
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
        Text($"{menu.MapName}    /    FIRST TO {game.Round.Target}    /    {game.Round.Lives} {(game.Round.Lives == 1 ? "LIFE" : "LIVES")}    /    {game.Round.Hearts} HP",
            800, 165, 28, Paper);
        SelectSeat(game.One, 401, couch.FirstPad);
        SelectSeat(game.Two, 1199, couch.SecondPad);
        Strip(737, 340, 102, 92, 24, Paper);
        Text("VS", 800, 385, 70, Ink, true);
        Text("Hold fire to track your rival across the edge. Dash into a shot to send it back.", 800, 811, 26, Gold);
        string back = couch.FirstPad >= 0 || couch.SecondPad >= 0 ? $"{Key(Keys.Pause)} / {Button(Buttons.Back)}" : Key(Keys.Pause);
        Text($"{Key(Keys.Fullscreen)}  fullscreen      {Key(Keys.Mute)}  sound      {Key(Keys.Capture)}  screenshot      {back}  back",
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
        bool cpu = left && game.Opponent != null;
        if (cpu) device = menu.Difficulty.Name.ToUpperInvariant();
        Text($"{Label(player)}   /   {device}", x, 229, 32, tint);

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
        if (!cpu && !player.Ready)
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
        Strip(x - 317, 649, 620, 62, 14, cpu || player.Ready ? tint : Fade(tint, 0.17f));
        if (cpu)
        {
            Text("CPU READY", x, 680, 32, Ink);
            Paragraph(menu.Difficulty.Hint, x, 746, 590, 25, Paper);
            return;
        }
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
    private static ReadOnlySpan<Vector2> Copies(Vector2 p, float margin, Span<Vector2> copies)
    {
        copies[0] = p;
        int count = 1;
        float x = p.X < margin ? Size.Width : p.X > Size.Width - margin ? -Size.Width : 0;
        float y = p.Y < margin ? Size.Height : p.Y > Size.Height - margin ? -Size.Height : 0;
        if (x != 0) copies[count++] = p + new Vector2(x, 0);
        if (y != 0) copies[count++] = p + new Vector2(0, y);
        if (x != 0 && y != 0) copies[count++] = p + new Vector2(x, y);
        return copies[..count];
    }

    private void DrawPlayer(Player player)
    {
        if (player.Health == 0) return;
        var pos = World(player.Position);
        var tint = GetColor(player.Seat.Tint);
        var pose = player.HitTime > game.Round.HitGrace * 0.55f ? Pose.Hurt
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
        foreach (var copy in Copies(pos, 110, stackalloc Vector2[4])) Body(player, copy, frame, tint, lift);
    }

    private void Body(Player player, Vector2 pos, SpriteFrame frame, Color tint, float lift)
    {
        if (player.Grounded) DrawEllipse((int)pos.X, (int)(pos.Y + Motion.Arena.Radius), 23, 5, Fade(Ink, 0.72f));
        if (player.Dashing)
        {
            float elapsed = player.DashRules.Cooldown - player.DashCooldown;
            float length = Math.Min(98, 28 + elapsed * player.DashRules.Speed);
            var wing = new Vector2(-player.Aim.Y, player.Aim.X);
            for (int i = -1; i <= 1; i += 2)
            {
                var end = pos + wing * i * 15;
                DrawTriangle(end - player.Aim * length, end + wing * 6, end - wing * 6, tint);
            }
            bool returned = false;
            foreach (var spark in sparks)
                if (spark.Kind == ImpactKind.Return && spark.Tint.Equals(tint) && clock - spark.Born <= elapsed + 0.025f)
                    returned = true;
            if (!returned)
            {
                var tip = pos + player.Aim * 38;
                DrawLineEx(tip - player.Aim * 14 - wing * 29, tip, 7, Gold);
                DrawLineEx(tip, tip - player.Aim * 14 + wing * 29, 7, Gold);
            }
        }
        if (player.Shield > 0)
        {
            DrawCircleV(pos, 39, Fade(tint, 0.2f));
            DrawRing(pos, 36, 39, -90, -90 + 360 * player.Shield / player.ShieldDuration, 56, tint);
            for (int i = 0; i < 4; i++)
            {
                float angle = 4 * clock + MathF.PI / 2 * i;
                var bubble = pos + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 37;
                stage.Sprite(bank.Get(Art.Bubble).At(clock), bubble, 1.35f, centered: true, shadow: false);
            }
        }
        float flash = Math.Clamp((player.HitTime / game.Round.HitGrace - 0.55f) * 2, 0, 1);
        float kick = player.Dashing ? 0 : player.Flash / Size.Flash;
        var recoil = player.Aim * (4 * kick * kick);
        stage.Sprite(frame, pos - Vector2.UnitY * lift - recoil, Size.SpriteScale, player.Aim.X < 0, rim: tint, flash: flash);
        if (!player.Dashing) Muzzle(pos + (player.Muzzle - player.Position), player.Aim, tint, kick);
    }

    private void Reward(PickupRow pickup)
    {
        var pos = World(arena.Bonus(pickup));
        var tint = pickup == Pickup.Shield ? Paper : Bonus;
        pos.Y += 4 * MathF.Sin(clock * 3.8f);
        DrawCircleV(pos, 25, Fade(Ink, 0.72f));
        DrawRing(pos, 22, 25, clock * 110, clock * 110 + 270, 32, tint);
        stage.Sprite(bank.Get(pickup.Icon).At(clock), pos, pickup.Size, centered: true);
        if (game.Phase is not (Phase.Fight or Phase.Countdown)) return;
        var label = pos - new Vector2(0, 43);
        float nearest = Math.Min(Vector2.Distance(label, World(game.One.Position)),
            Vector2.Distance(label, World(game.Two.Position)));
        float opacity = Math.Clamp((nearest - 80) / 30, 0, 1);
        Strip(label.X - 61, label.Y - 13, 116, 26, 6, Fade(Ink, opacity));
        Text(pickup.Name, label.X, label.Y, 21, Fade(tint, opacity));
    }

    private void Effects()
    {
        Span<Vector2> copies = stackalloc Vector2[4];
        foreach (var (at, color, born, kind) in sparks)
        {
            float t = (clock - born) / Size.Trail;
            foreach (var pos in Copies(at, 70, copies))
            {
                if (kind == ImpactKind.AirJump)
                    DrawEllipseLines((int)pos.X, (int)pos.Y + 22, 18 + t * 23, 5 + t * 6, Fade(color, 1 - t));
                else if (kind == ImpactKind.Collect)
                {
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var start = pos + new Vector2(i * (27 + 23 * t), -8 - t * 32);
                        DrawLineEx(start, start + new Vector2(i * 8, -16), 5, Fade(Bonus, 1 - t));
                    }
                }
                else if (kind is ImpactKind.Block or ImpactKind.Wrap)
                    DrawRing(pos, 14 + t * 47, 21 + t * 47, 0, 360, 40, Fade(color, 1 - t));
                else
                    Burst(pos, color, born, kind, t);
            }
            if (kind == ImpactKind.Return) ReturnStamp(at, color, t);
        }
    }

    private void ReturnStamp(Vector2 at, Color tint, float t)
    {
        float x = Math.Clamp(at.X, 85, Size.Width - 85);
        float y = at.Y + (at.Y < 240 ? 152 : -152) + 10 * MathF.Sin(t * MathF.Tau) * (1 - t);
        Strip(x - 82, y - 24, 154, 52, 10, Ink);
        Strip(x - 77, y - 20, 146, 40, 8, Gold);
        Strip(x - 78, y + 20, 146, 5, 1, tint);
        DrawRing(new(x - 43, y), 7, 12, -90, 90, 12, Ink);
        DrawLineEx(new(x - 58, y + 9), new(x - 42, y + 9), 5, Ink);
        DrawLineEx(new(x - 55, y - 9), new(x - 42, y - 9), 5, Ink);
        DrawTriangle(new(x - 63, y - 9), new(x - 51, y - 1), new(x - 51, y - 17), Ink);
        Text("RETURN", x + 17, y - 1, 33, Ink, true);
    }

    private static void Burst(Vector2 pos, Color tint, float born, ImpactKind kind, float t)
    {
        int count = kind is ImpactKind.Hit or ImpactKind.Return ? 6 : 4;
        for (int i = 0; i < count; i++)
        {
            float angle = i * MathF.Tau / count + born;
            var ray = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            if (kind == ImpactKind.Chip)
            {
                var chip = pos + ray * (14 + t * 44) + Vector2.UnitY * t * t * 36;
                DrawRectangleV(chip, new(7, 7), Fade(i % 2 == 0 ? Gold : tint, 1 - t));
                continue;
            }
            var color = kind == ImpactKind.Return ? Gold : i % 2 == 0 ? Paper : tint;
            float distance = kind == ImpactKind.Bank ? 25 : 48;
            var start = pos + ray * (9 + t * distance);
            DrawLineEx(start, start + ray * (distance * 0.65f * (1 - t)), 6, Fade(color, 1 - t));
        }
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
        UnloadRenderTexture(preview);
        if (small.Texture.Id != GetFontDefault().Texture.Id) UnloadFont(small);
        if (display.Texture.Id != GetFontDefault().Texture.Id) UnloadFont(display);
        UnloadRenderTexture(surface);
    }
}
