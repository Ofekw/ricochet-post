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
    private readonly List<(Vector2 At, Player Player, float Born, ImpactKind Kind, ContactStroke Stroke, float Blast)> sparks = [];
    private readonly Arena arena;
    private readonly StageView stage;
    private readonly JazzBank bank;
    private readonly GameMenu menu;
    private readonly Duel game;
    private float clock;
    private float savedUntil;
    private bool oneStartedLeft;

    public MatchView(Arena arena, JazzBank bank, GameMenu menu)
    {
        this.arena = arena;
        this.bank = bank;
        this.menu = menu;
        game = menu.Match;
        stage = new StageView(arena);
        SetTextureFilter(surface.Texture, TextureFilter.Bilinear);
        SetTextureFilter(preview.Texture, TextureFilter.Bilinear);
        game.Impact += OnImpact;
    }

    private void OnImpact(Vector2 position, SeatRow seat, ImpactKind kind)
    {
        var player = seat == Seat.One ? game.One : game.Two;
        // A hit and a Patch can both resolve before the next draw.
        if (kind is ImpactKind.Hit or ImpactKind.Collect) TrackHealth(player, kind == ImpactKind.Collect);
        var stroke = kind is ImpactKind.Return or ImpactKind.Hit
            ? Contact(position, player, kind == ImpactKind.Return) : default;
        float blast = kind == ImpactKind.Chip ? BlastRadius(position, player) : 0;
        sparks.Add((World(position), player, clock, kind, stroke, blast));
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
            previousFlights.Clear();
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
            ContactLanes();
            PlayerTags();
            ShotHeads();
            if (!game.Paused && game.Phase == Phase.Countdown)
            {
                // Rematches keep the swapped ends, but roof and split replays don't change them.
                if (game.Trades == 0) oneStartedLeft = game.One.Position.X < game.Two.Position.X;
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

    // Keep the live tally through the initial hit burst. Short breaks give up only 15% to it.
    private float PostmarkAge => game.Round.Break - game.Timer - Math.Min(0.15f, game.Round.Break * 0.15f);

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
        float age = PostmarkAge;
        if (age < 0) return;
        // On a simultaneous knockout the last hit can belong to the player out of lives.
        var shot = game.Finisher?.Owner == winner ? game.Finisher : null;
        string play = shot == null ? "LAST LIFE" : Trick() is { Length: > 0 } trick ? trick : shot.Weapon.Name;
        int y = PointLane(winner, shot);

        var tint = GetColor(winner.Seat.Tint);
        Strip(366, y - 76, 836, 152, 32, Ink);
        Strip(374, y - 69, 299, 138, 29, tint);
        Line(Label(winner), 476, y - 23, 103, 126, Ink, true, center: true);
        Line(play, 531, y + 42, 47, 267, Ink, true, center: true);
        float press = Math.Min(1, age / 0.08f);
        var seal = new Vector2(605, y - 22 - 18 * (1 - press) * (1 - press));
        for (int i = -1; i <= 1; i++)
            Strip(seal.X, seal.Y + i * 14 - 3, (96 - i * 3) * press, 6, 1, Ink);
        DrawCircleV(seal, 44, Ink);
        DrawRing(seal, 35, 40, -90, -90 + 360 * game.Timer / game.Round.Break, 48, Gold);
        Text("+1", seal.X, seal.Y - 2, 61, Paper, true);

        Line($"{game.One.Score}", 754, y - 4, 132, 82, Cyan, true, center: true);
        ScoreFlag(814, y - 2);
        Line($"{game.Two.Score}", 874, y - 4, 132, 82, Pink, true, center: true);
        Text("NEXT", 1061, y - 36, 49, Paper, true);
        NextSide(oneStartedLeft ? game.Two : game.One, 1061, y + 24, -1);
        NextSide(oneStartedLeft ? game.One : game.Two, 1061, y + 24, 1);
    }

    private int PointLane(Player winner, Shot? shot)
    {
        var other = winner == game.One ? game.Two : game.One;
        float focus = World(winner.Position).Y;
        if (winner.Health > 0) focus = (focus + TagAnchor(winner, other).Y) / 2;
        float impact = World(shot?.Position ?? other.Position).Y;
        float Gap(int lane) => Math.Min(Math.Abs(lane - focus), Math.Abs(lane - impact));
        int y = Gap(166) > Gap(734) ? 166 : 734;
        return Gap(450) > Gap(y) ? 450 : y;
    }

    private void NextSide(Player player, float x, float y, int side)
    {
        var tint = GetColor(player.Seat.Tint);
        var tip = new Vector2(x + side * 124, y);
        var axis = Vector2.UnitX * side;
        DrawLineEx(tip - axis * 29, tip, 8, tint);
        Chevron(tip, axis, 16, tint);
        Line(Label(player), x + side * 46, y - 2, 64, 75, tint, true, center: true);
    }

    private void Selection(Couch couch)
    {
        DrawRectangle(0, 0, Size.Width, Size.Height, Fade(Ink, 0.91f));
        bool solo = game.Opponent != null;
        Strip(-20, 78, 424, 9, 7, Cyan);
        Strip(1189, 78, 424, 9, 7, Pink);
        Line(solo ? "PICK YOUR FIGHTER" : "PICK FIGHTERS", 800, 82, 94, 706, Paper, true, center: true);
        SelectSeat(game.One, 400, couch.FirstPad);
        SelectSeat(game.Two, 1200, couch.SecondPad);
        Strip(738, 301, 102, 85, 22, Paper);
        Text("VS", 800, 344, 72, Ink, true);

        DrawRectangle(0, 795, Size.Width, 105, Ink);
        DrawRectangle(0, 795, Size.Width, 3, Fade(Steel, 0.32f));
        ChoiceIcon(Choice.Layout, new(88, 846), Steel);
        Line(menu.MapName, 135, 846, 46, 210, Paper, true);
        Trophy(new(401, 846), Gold);
        Line($"FIRST TO {game.Round.Target}", 445, 846, 43, 226, Paper, true);
        Courier(new(743, 846), Cyan, 0.86f);
        int lives = game.Round.Lives;
        Line($"{lives} {(lives == 1 ? "LIFE" : "LIVES")}", 783, 846, 43, 175, Paper, true);
        Heart(new(1020, 846), Pink);
        Line($"{game.Round.Hearts} HP", 1063, 846, 43, 140, Paper, true);
        // B releases a ready player before it can back out of the lobby.
        bool padBack = (couch.FirstPad >= 0 || couch.SecondPad >= 0) && !game.One.Ready && (solo || !game.Two.Ready);
        Keycap(1389, 846, 78, padBack ? Button(Buttons.Back) : Key(Keys.Pause), padBack);
        Line("Back", 1444, 846, 34, 119, Paper);
    }

    private void SelectSeat(Player player, int x, int controller)
    {
        var seat = player.Seat;
        var fighter = player.Character;
        var tint = GetColor(seat.Tint);
        bool left = player == game.Two;
        bool cpu = left && game.Opponent != null;
        bool pad = controller >= 0;
        bool choosing = !cpu && !player.Ready;
        var center = new Vector2(x, 340);
        DrawCircleV(center, 158, Fade(tint, 0.13f));
        DrawRing(center, 151, 158, -90, 270, 80, Fade(tint, cpu || choosing ? 0.34f : 0.9f));

        // A dotted flight path previews the selected airborne move before either player locks in.
        for (int i = 0; i <= 30; i++)
        {
            float u = i / 30f;
            float h = fighter.GlideLimit > 0 ? MathF.Sin(u * 2.2f) : Math.Abs(MathF.Sin(u * MathF.PI * 2));
            float y = 425 - 143 * h;
            float px = x + (left ? -1 : 1) * (u - 0.5f) * 400;
            DrawCircleV(new(px, y), i == (int)(clock * 16) % 31 ? 8 : 3, Fade(tint, 0.75f));
        }
        DrawEllipse(x, 462, 117, 15, Fade(Ink, 0.9f));
        var sprite = bank.Get(fighter, Pose.Stand).At(clock);
        stage.Sprite(sprite, new(x, 335 + 4 * MathF.Sin(clock * 3 + (left ? 2 : 0))), 5.1f, left, centered: true);
        int tag = x + (left ? 157 : -157);
        Strip(tag - 84, 176, 153, 69, 15, Ink);
        Strip(tag - 79, 171, 143, 64, 15, tint);
        Courier(new(tag - 36, 203), tint, 0.91f, cpu);
        Line(Label(player), tag + 25, 203, 53, 72, Ink, true, center: true);
        if (choosing && pad) PadDirections(x, tint);
        else if (choosing)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                int at = x + d * 248;
                var key = d < 0 ? seat.Left : seat.Right;
                bool arrow = key is KeyboardKey.Left or KeyboardKey.Right;
                Keycap(at, 340, 58, arrow ? "" : Key(key), tint: tint);
                if (arrow) Chevron(new(at + d * 5, 340), d * Vector2.UnitX, 12, Ink);
                else Chevron(new(at + d * 62, 340), d * Vector2.UnitX, 16, tint);
            }
        }
        Line(fighter.Name.ToUpperInvariant(), x, 534, 89, 520, Paper, true, center: true);
        Line(fighter.Hint, x, 599, 34, 600, tint, center: true);
        if (cpu)
        {
            DifficultyBars(new(x - 140, 706), Array.IndexOf(Cpu.All, menu.Difficulty), tint);
            Line(menu.Difficulty.Name.ToUpperInvariant(), x, 706, 53, 192, Paper, true, center: true);
            ChoiceIcon(Choice.Done, new(x + 144, 706), tint);
            return;
        }
        if (choosing) Ribbon(new(x - 290, 649, 580, 106), true);
        if (pad)
        {
            Strip(x - 268, 666, 77, 72, 12, Ink);
            Strip(x - 262, 672, 67, 60, 10, tint);
            Line(Label(player), x - 224, 702, 46, 59, Ink, true, center: true);
            Line($"PAD {controller + 1}", x - 166, 702, 43, 84, choosing ? Ink : Paper, true);
        }
        else if (choosing)
        {
            Courier(new(x - 226, 702), tint, 1.04f);
            Line(Label(player), x - 185, 703, 43, 90, Ink, true);
        }
        if (choosing)
        {
            string ready = pad ? Button(Buttons.Jump) : Key(seat.Fire);
            Keycap(x - 35, 702, ready.Length > 1 ? 108 : 49, ready, pad, Ink, 1.35f);
            Line("LOCK IN", x + 55, 702, 69, 159, Ink, true);
            Chevron(new(x + 240, 702), Vector2.UnitX, 16, Ink);
        }
        else
        {
            ChoiceIcon(Choice.Done, new(x - (pad ? 40 : 232), 702), tint);
            Line("READY", x - (pad ? 6 : 185), 702, 54, pad ? 103 : 165, tint, true);
            Keycap(x + (pad ? 137 : 25), 702, 145, pad ? Button(Buttons.Back) : Key(seat.Jump), pad);
            Line("Change", x + (pad ? 178 : 116), 702, 34, 137, Paper);
        }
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

    private float Shoulder(Player player)
    {
        // Lean the silhouettes apart inside the two hit circles. Shadows, contacts and aim stay put.
        if (game.One.Health == 0 || game.Two.Health == 0) return 0;
        var gap = Arena.Delta(game.One.Position, game.Two.Position);
        float shift = Math.Max(0, 19 - Math.Abs(gap.X) * 0.5f) * Math.Clamp((62 - Math.Abs(gap.Y)) / 40, 0, 1);
        return MathF.CopySign(shift, player == game.One ? -gap.X : gap.X);
    }

    private void Body(Player player, Vector2 pos, SpriteFrame frame, Color tint, float lift)
    {
        if (player.Grounded) DrawEllipse((int)pos.X, (int)(pos.Y + Motion.Arena.Radius), 23, 5, Fade(Ink, 0.72f));
        if (player.Dashing)
        {
            float elapsed = player.DashRules.Cooldown - player.DashCooldown;
            float length = Math.Min(98, 28 + elapsed * player.DashRules.Speed);
            var wing = new Vector2(-player.Aim.Y, player.Aim.X);
            bool returned = false;
            foreach (var spark in sparks)
                if (spark.Kind == ImpactKind.Return && spark.Player == player && clock - spark.Born <= elapsed + 0.025f)
                    returned = true;
            for (int i = -1; i <= 1; i += 2)
            {
                var end = pos + wing * i * 17;
                var flare = wing * (returned ? 2 : 6);
                DrawTriangle(end - player.Aim * length, end + flare, end - flare, tint);
            }
            if (!returned)
            {
                var tip = pos + player.Aim * 38;
                DrawLineEx(tip - player.Aim * 14 - wing * 29, tip, 7, Gold);
                DrawLineEx(tip, tip - player.Aim * 14 + wing * 29, 7, Gold);
            }
        }
        float lean = Shoulder(player);
        if (player.Shield > 0)
        {
            var center = pos + Vector2.UnitX * lean;
            float radius = 39 - 0.4f * Math.Abs(lean);
            DrawCircleV(center, radius, Fade(tint, 0.2f));
            DrawRing(center, radius - 4, radius, -90, -90 + 360 * player.Shield / player.ShieldDuration, 56, tint);
            for (int i = 0; i < 4; i++)
            {
                float angle = 4 * clock + MathF.PI / 2 * i;
                var orbit = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                if (lean * orbit.X < 0) continue;
                var bubble = center + orbit * (radius - 2);
                stage.Sprite(bank.Get(Art.Bubble).At(clock), bubble, 1.35f, centered: true, shadow: false);
            }
        }
        float flash = Math.Clamp((player.HitTime / game.Round.HitGrace - 0.55f) * 2, 0, 1);
        float kick = player.Dashing ? 0 : player.Flash / Size.Flash;
        var aim = FiringAim(player);
        var recoil = aim * (4 * kick * kick) - Vector2.UnitX * lean;
        stage.Sprite(frame, pos - Vector2.UnitY * lift - recoil, Size.SpriteScale, aim.X < 0, rim: tint, flash: flash);
        if (player.Chill > 0)
        {
            for (int d = -1; d <= 1; d += 2)
                Crystal(pos + new Vector2(21 * d, 13 - 18 * flash), new(6 * d, -15), new(9, 4 * d), tint, Paper);
        }
        if (player.Dashing) return;
        var muzzle = pos + (player.Muzzle - player.Position);
        if (player.Charge > 0) PinSight(muzzle, aim, tint, player.Charge);
        else Muzzle(muzzle, aim, tint, kick);
    }

    private void Reward(PickupRow pickup)
    {
        var pos = World(arena.Bonus(pickup));
        var tint = pickup == Pickup.Shield ? Paper : Bonus;
        pos.Y += 4 * MathF.Sin(clock * 3.8f);
        DrawCircleV(pos, 25, Fade(Ink, 0.72f));
        DrawRing(pos, 22, 25, clock * 110, clock * 110 + 270, 32, tint);
        PickupGlyph(pickup.Id, pos, 18, tint);
        if (game.Phase is not (Phase.Fight or Phase.Countdown)) return;
        var label = pos - new Vector2(0, 43);
        float nearest = Math.Min(Vector2.Distance(label, World(game.One.Position)),
            Vector2.Distance(label, World(game.Two.Position)));
        float opacity = Math.Clamp((nearest - 80) / 30, 0, 1);
        string name = GameMenu.PickupLabel(pickup.Id, pickup.Name);
        float width = Math.Max(116, MeasureTextEx(small, name, 21, 0.8f).X + 16);
        Strip(label.X - width / 2 - 3, label.Y - 13, width, 26, 6, Fade(Ink, opacity));
        Text(name, label.X, label.Y, 21, Fade(tint, opacity));
    }

    private void Effects()
    {
        Span<Vector2> copies = stackalloc Vector2[4];
        foreach (var (at, player, born, kind, stroke, blast) in sparks)
        {
            float t = (clock - born) / Size.Trail;
            var color = GetColor(player.Seat.Tint);
            foreach (var pos in Copies(at, 110, copies))
            {
                if (stroke.Back != Vector2.Zero) ContactTail(pos, stroke, t);
                if (blast > 0)
                    Detonate(pos, color, blast, t);
                else if (kind == ImpactKind.AirJump)
                    DrawEllipseLines((int)pos.X, (int)pos.Y + 22, 18 + t * 23, 5 + t * 6, Fade(color, 1 - t));
                else if (kind == ImpactKind.Collect)
                {
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var start = pos + new Vector2(i * (27 + 23 * t), -8 - t * 32);
                        DrawLineEx(start, start + new Vector2(i * 8, -16), 5, Fade(Bonus, 1 - t));
                    }
                }
                else if (kind == ImpactKind.Block)
                {
                    if (t < 0.5f)
                        DrawRing(pos, 9 + t * 38, 14 + t * 38, 0, 360, 24, Fade(color, 1 - t * 2));
                }
                else if (kind == ImpactKind.Wrap)
                    DrawRing(pos, 14 + t * 47, 21 + t * 47, 0, 360, 40, Fade(color, 1 - t));
                else
                    Burst(pos, color, born, kind, t);
            }
        }
    }

    private static void Burst(Vector2 pos, Color tint, float born, ImpactKind kind, float t)
    {
        if (kind == ImpactKind.Return)
        {
            t *= 2.7f;
            if (t >= 1) return;
        }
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
        game.Impact -= OnImpact;
        stage.Dispose();
        UnloadRenderTexture(preview);
        if (small.Texture.Id != GetFontDefault().Texture.Id) UnloadFont(small);
        if (display.Texture.Id != GetFontDefault().Texture.Id) UnloadFont(display);
        UnloadRenderTexture(surface);
    }
}
