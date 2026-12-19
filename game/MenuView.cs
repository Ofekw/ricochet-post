using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.MenuLayout;
using static RicochetPost.Sheets;
using static RicochetPost.StageView;

namespace RicochetPost;

internal sealed partial class MatchView
{
    private readonly RenderTexture2D preview = NewTarget();
    private static readonly Color Cyan = GetColor(Seat.One.Tint);
    private static readonly Color Pink = GetColor(Seat.Two.Tint);
    private static readonly Color Steel = GetColor(Style.Arena.Steel);
    private float menuClock;
    private (MenuPage Page, int Cursor) lastFocus;
    private float focusAt = -1;

    private void Line(string text, float x, float y, int height, float width, Color color,
        bool headline = false, bool right = false, bool center = false)
    {
        float Measure() => MeasureTextEx(font, text, height, LetterSpacing(height, headline)).X;
        float w = Measure();
        if (w > width)
        {
            height = (int)(height * width / w);
            w = Measure();
        }
        Text(text, center ? x : x + (right ? -w : w) / 2, y, height, color, headline);
    }

    private void Paragraph(string text, float x, float y, float width, int height, Color color, int maxHeight = 0)
    {
        var lines = new List<string>();
        string line = "";
        foreach (var word in text.Split(' '))
        {
            string candidate = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && MeasureTextEx(font, candidate, height, LetterSpacing(height)).X > width)
            {
                lines.Add(line);
                line = word;
            }
            else line = candidate;
        }
        lines.Add(line);
        if (maxHeight > 0) height = Math.Min(height, maxHeight / lines.Count - 5);
        for (int i = 0; i < lines.Count; i++)
            Line(lines[i], x, y + (i - (lines.Count - 1) / 2f) * (height + 5), height, width, color, center: true);
    }

    private void DrawPreview()
    {
        BeginTextureMode(preview);
        ClearBackground(Ink);
        stage.DrawMap(menuClock, false);
        foreach (var seat in Seat.All)
        {
            var at = World(arena.Start(seat));
            var tint = GetColor(seat.Tint);
            bool rival = seat == Seat.Two;
            bool cpu = rival && menu.Selected.Choice == Choice.Solo;
            float x = at.X, y = at.Y - 52;
            DrawTriangle(new(x - 32, y + 26), at + new Vector2(0, 10), new(x + 32, y + 26), Ink);
            DrawRectangleRounded(new(x - 84, y - 42, 168, 82), 0.35f, 6, Ink);
            DrawTriangle(new(x - 26, y + 25), at, new(x + 26, y + 25), tint);
            DrawRectangleRounded(new(x - 77, y - 35, 154, 68), 0.25f, 6, tint);
            Courier(new(x - 42, y), tint, 1, cpu);
            if (rival && !cpu && menu.Selected.Choice != Choice.Local)
            {
                DrawLineEx(new(x - 7, y + 23), new(x + 7, y - 23), 6, Ink);
                Courier(new(x + 42, y), tint, 1, true);
            }
            else Line(cpu ? "CPU" : seat.Label, x + 30, y - 1, 55, 84, Ink, true, center: true);
        }
        foreach (var item in Pickup.All)
        {
            if (menu.Settings.PickupFor(item, arena.Seed).Respawn == 0) continue;
            // Keep the larger postcard mark resting on the pickup's ledge.
            var at = World(arena.Bonus(item)) - new Vector2(0, 16);
            var tint = item == Pickup.Shield ? Paper : Bonus;
            DrawCircleV(at, 48, Ink);
            DrawRing(at, 43, 48, 0, 360, 32, tint);
            PickupGlyph(item.Id, at, 36, tint);
        }
        EndTextureMode();
    }

    private void DrawMenu(Couch couch, MatchAudio audio)
    {
        bool pad = couch.FirstPad >= 0 || couch.SecondPad >= 0;
        if (lastFocus != (menu.Page, menu.Cursor))
        {
            lastFocus = (menu.Page, menu.Cursor);
            focusAt = menuClock;
        }
        DrawRectangle(0, 0, Size.Width, Size.Height, Fade(Ink, 0.89f));
        if (menu.Page is MenuPage.Home or MenuPage.Cpu or MenuPage.Map) Setup();
        else if (menu.Page == MenuPage.Help) Help();
        else if (menu.Page is MenuPage.Settings or MenuPage.Rules) Rulebook();
        else if (menu.Page is MenuPage.Pause or MenuPage.Finish) MatchMenu();
        else Confirmation();
        Prompts(pad);
        if (!audio.Available || menu.Muted)
            Line(audio.Available ? "MUTED" : "NO AUDIO", 1545, 32, 24, 190, Steel, right: true);
    }

    private void Confirmation()
    {
        var (section, title) = menu.Page switch
        {
            MenuPage.Reset => ("SETTINGS   /   HOUSE RULES", "Reset rules?"),
            MenuPage.Quit => (Size.Title.ToUpperInvariant(), "Quit game?"),
            _ => throw new InvalidOperationException($"No menu for {menu.Page}.")
        };
        Line(section, 96, 46, 27, 645, Cyan);
        Line(title.ToUpperInvariant(), 98, 119, 112, 648, Fade(Cyan, 0.31f), true);
        Line(title.ToUpperInvariant(), 94, 113, 112, 648, Paper, true);

        for (int i = 0; i < menu.Items.Count; i++) DrawOption(i);
        Paragraph(menu.Page == MenuPage.Quit ? "Close the game and return to the desktop?"
            : $"Restore all {Dial.All.Length} rules? Your arena, sound and display stay as they are.",
            1154, 450, 570, 36, Paper);
        Paragraph(menu.Selected.Hint, 800, 765, 1440, 25, Paper);
    }

    private void Ribbon(Rectangle box, bool focus)
    {
        if (focus)
        {
            // The streak settles behind the new focus without moving the label or hit target.
            float trail = menu.Page == MenuPage.Fighters ? 1 : Math.Clamp(1 - (menuClock - focusAt) / 0.16f, 0, 1);
            float x = box.X - 72 * trail * trail;
            Strip(x, box.Y + box.Height / 2 - 16, box.X + 20 - x, 11, 4, Fade(Gold, trail));
            Strip(x - 20, box.Y + box.Height / 2 + 6, box.X + 36 - x, 8, 4, Fade(Gold, trail));
        }
        Strip(box.X, box.Y + 8, box.Width - 18, box.Height, 18, focus ? Fade(Gold, 0.38f) : Ink);
        Strip(box.X, box.Y, box.Width - 18, box.Height, 18, focus ? Gold : new Color(33, 62, 105, 255));
        Strip(box.X + 17, box.Y, box.Width - 19, 5, 1, Fade(Paper, focus ? 0.56f : 0.17f));
    }

    private void Setup()
    {
        string title = menu.Page switch
        {
            MenuPage.Cpu => "DIFFICULTY",
            MenuPage.Map => "CHOOSE MAP",
            _ => Size.Title.ToUpperInvariant()
        };
        if (menu.Page == MenuPage.Cpu) Courier(new(117, 100), Pink, 1.75f, true);
        else MailMark(123, 99);
        Line(title, 192, 107, 100, 466, Fade(Cyan, 0.36f), true);
        Line(title, 187, 100, 100, 466, Paper, true);
        for (int i = 0; i < menu.Items.Count; i++)
        {
            var row = menu.Items[i];
            var box = Row(menu, i);
            float cy = box.Y + box.Height / 2;
            bool focus = i == menu.Cursor;
            bool play = row.Choice == Choice.Solo || row.Choice == Choice.Local;
            var color = focus ? Ink : Paper;
            if (play || focus) Ribbon(box, focus);
            if (play)
            {
                Courier(new(125, cy), Cyan, 1.12f);
                Courier(new(185, cy), Pink, 1.12f, row.Choice == Choice.Solo);
            }
            else if (menu.Page == MenuPage.Cpu && row.Choice == null)
                DifficultyBars(new(119, cy), i, focus ? Ink : Pink);
            else ChoiceIcon(row.Choice, new(119, cy), focus ? Ink : Steel);
            Line(row.Name.ToUpperInvariant(), play ? 240 : 173, cy, play ? 65 : 49,
                row.Choice == Choice.Solo ? 150 : play ? 315 : row.Adjustable ? 215 : 365, color, true);
            if (row.Adjustable)
                Adjuster(row, box, focus ? Ink : row.Choice == Choice.Solo ? Pink : Cyan);
            else if (row.Choice == Choice.Settings && menu.Settings.Changed > 0)
                Line($"{menu.Settings.Changed} changed", 548, cy, 29, 192, focus ? Ink : Gold, right: true);
            if ((play || focus) && !row.Adjustable)
            {
                float tip = 595 + (focus ? 5 * MathF.Sin(menuClock * 6) : 0);
                Chevron(new(tip, cy), Vector2.UnitX, 15, focus ? Ink : Steel);
                if (focus) Chevron(new(tip - 19, cy), Vector2.UnitX, 15, Ink);
            }
        }
        if (menu.Page != MenuPage.Home)
            Paragraph(menu.Selected.Hint, 354, 715, 594, 29, Paper);
        if (menu.Page == MenuPage.Cpu) RivalPreview();
        else MapPreview();
    }

    private void MapPreview()
    {
        Line(menu.MapName, 715, 100, 75, 374, Paper, true);
        var settings = menu.Settings;
        Line(GameSettings.Format(Dial.Loadout, settings[Dial.Loadout]).ToUpperInvariant(),
            1545, 104, 43, 428, Cyan, true, right: true);
        DrawRectangle(697, 161, 864, 506, Ink);
        DrawRectangleRec(Postcard, Paper);
        for (int i = 0; i < 20; i++)
        {
            var tint = i % 2 == 0 ? Pink : Cyan;
            Strip(707 + 42 * i, 155, 24, 15, 9, tint);
            Strip(707 + 42 * i, 638, 24, 15, 9, tint);
        }
        Blit(preview, new(713, 170, 832, 468));
        if (menu.Page == MenuPage.Map)
        {
            Chevron(new(768, 721), Vector2.UnitX, 14, Gold);
            Chevron(new(787, 721), Vector2.UnitX, 14, Gold);
            Line("WRAP", 808, 721, 43, 149, Paper, true);
            DrawRectangle(996, 709, 60, 24, Steel);
            for (int i = 0; i < 3; i++) DrawCircle(1006 + 20 * i, 721, 4, Ink);
            Line("SOLID", 1076, 721, 43, 132, Paper, true);
            for (int i = 0; i < 4; i++) Strip(1265 + i * 16, 709, 8, 24, 10, Gold);
            Line("DIG DOWN", 1350, 721, 43, 198, Paper, true);
            return;
        }
        Trophy(new(756, 720), Gold);
        Line($"FIRST TO {settings[Dial.Target]}", 801, 721, 44, 224, Paper, true);
        Courier(new(1088, 720), Cyan, 0.9f);
        float lives = settings[Dial.Lives];
        Line($"{lives} {(lives == 1 ? "LIFE" : "LIVES")}", 1127, 721, 44, 171, Paper, true);
        Heart(new(1373, 720), Pink);
        Line($"{settings[Dial.Hearts]} HP", 1410, 721, 44, 140, Paper, true);
    }

    private void Adjuster(MenuItem row, Rectangle box, Color tint)
    {
        int span = ValueWidth(menu);
        float x = box.X + box.Width - span / 2, y = box.Y + box.Height / 2;
        Chevron(new(Arrow(menu, box, false).X + 30, y), -Vector2.UnitX, 11, tint);
        Chevron(new(Arrow(menu, box, true).X + 30, y), Vector2.UnitX, 11, tint);
        if (row.Choice == Choice.Solo)
        {
            Text("VS CPU", x, y - 19, 25, tint);
            y += 15;
        }
        Line(row.Value.ToUpperInvariant(), x, y, row.Dial == null ? 41 : 38, span - 106, tint, true, center: true);
    }

    private void Prompts(bool pad)
    {
        string action = menu.Page switch
        {
            MenuPage.Home when menu.Selected.Choice == Choice.Solo => "Next",
            MenuPage.Help => "Next tip",
            MenuPage.Settings when menu.Selected.Adjustable => "Toggle",
            MenuPage.Settings when menu.Selected.Group != null => "Open",
            MenuPage.Rules => "Keep edits",
            MenuPage.Map when menu.Selected.Choice == Choice.Seed => "Keep map",
            MenuPage.Cpu => menu.Selected.Adjustable ? "Switch" : "Confirm",
            MenuPage.Pause when menu.Selected.Choice == Choice.Restart => "Restart",
            MenuPage.Pause when menu.Selected.Choice == Choice.Resume => "Resume",
            MenuPage.Finish when menu.Selected.Choice == Choice.Rematch => Choice.Rematch.Name,
            MenuPage.Finish when menu.Selected.Choice == Choice.Shuffle => Choice.Roll.Name,
            _ => "Select"
        };
        string back = menu.Page switch
        {
            MenuPage.Home => "Quit",
            MenuPage.Pause => "Resume",
            MenuPage.Finish => "Home",
            _ => "Back"
        };
        float y = Prompt(menu, MenuKey.Accept).Y + 34;
        DrawRectangle(0, 795, Size.Width, 105, Ink);
        DrawRectangle(0, 795, Size.Width, 3, Fade(Steel, 0.32f));
        void Pair(MenuKey first, MenuKey second, string label)
        {
            var axis = first == MenuKey.Left ? Vector2.UnitX : Vector2.UnitY;
            for (int d = -1; d <= 1; d += 2)
            {
                float cx = Prompt(menu, d < 0 ? first : second).X + 28;
                Keycap(cx, y, 46, "", pad);
                Chevron(new Vector2(cx, y) + axis * (d * 5), axis * d, 11, Ink);
            }
            Line(label, Prompt(menu, second).X + 68, y, 34, 139, Paper);
        }
        if (menu.Page != MenuPage.Help) Pair(MenuKey.Up, MenuKey.Down, "Move");
        if (menu.Page == MenuPage.Help) Pair(MenuKey.Left, MenuKey.Right, "Tips");
        else if (menu.Selected.Adjustable)
            Pair(MenuKey.Left, MenuKey.Right, menu.Selected.Choice == Choice.Solo ? "CPU level" : "Change");
        float start = Prompt(menu, MenuKey.Accept).X + 58;
        if (pad) Keycap(start, y, 48, Button(Buttons.Jump), true);
        else
        {
            Keycap(start, y, 106, Key(Seat.Two.Fire));
            Keycap(start + 87, y, 46, Key(Seat.One.Fire));
        }
        Line(action, start + (pad ? 42 : 126), y, 34, 197, Paper);
        if (menu.SecondaryKey is { } secondary)
        {
            var box = Prompt(menu, secondary);
            Keycap(box.X + 30, y, 46, pad ? Button(Navigation.Couch.PadShuffle) : Key(Navigation.Couch.Shuffle), pad);
            Line(secondary == MenuKey.ResetRule ? "Reset one" : Choice.Roll.Name, box.X + 70, y, 34, box.Width - 74, Paper);
        }
        else if (game.Paused && menu.Page == MenuPage.Settings && !menu.Selected.Adjustable)
            Line("On restart", 1025, y, 32, 289, Gold);
        if (!menu.CanBack) return;
        float backX = Prompt(menu, MenuKey.Back).X + 44;
        Keycap(backX, y, 78, pad ? Button(Buttons.Back) : Key(Keys.Pause), pad);
        Line(back, backX + 55, y, 34, 119, Paper);
    }

    private void DrawOption(int index)
    {
        var row = menu.Items[index];
        var bounds = MenuLayout.Row(menu, index);
        if (bounds.Width == 0) return;
        float x = bounds.X, y = bounds.Y, h = bounds.Height, w = bounds.Width;
        float cy = y + h / 2, right = x + w;
        bool focus = index == menu.Cursor;
        if (focus)
        {
            Strip(-18, y + 6, right + 9, h, 14, Fade(Gold, 0.25f));
            Strip(-18, y, right + 12, h, 14, Gold);
            float tip = 79 + 5 * MathF.Sin(menuClock * 7);
            DrawLineEx(new(tip - 12, cy - 12), new(tip, cy), 6, Ink);
            DrawLineEx(new(tip - 12, cy + 12), new(tip, cy), 6, Ink);
        }
        else
        {
            DrawRectangleV(new(x + 15, y + h + 2), new(w - 15, 2), Fade(Steel, 0.18f));
        }
        Line(row.Name.ToUpperInvariant(), x + 30, cy, 46, w - 54, focus ? Ink : Paper, true);
    }

    private void RivalPreview()
    {
        var fighter = menu.Rival;
        var at = new Vector2(1158, 373 + MathF.Sin(menuClock * 3) * 9);
        Arc(at, 165, Pink);
        stage.Sprite(bank.Get(fighter, Pose.Stand).At(menuClock), at, 5.5f, true, centered: true);
        Text(menu.MapName, 1158, 119, 28, Gold);
        Text($"CPU   /   {fighter.Name.ToUpperInvariant()}", 1158, 604, 68, Paper, true);
        Text(fighter.Ability, 1158, 667, 30, Pink);
    }

    private void Arc(Vector2 at, float radius, Color color)
    {
        float angle = menuClock * 44;
        for (int i = 0; i < 3; i++, angle += 120)
        {
            DrawRing(at, radius, radius + 4, angle, angle + 94, 56, Fade(color, 0.48f));
            DrawRing(at, radius - 2, radius + 6, angle + 94, angle + 98, 8, color);
        }
    }

    private void MatchMenu()
    {
        bool paused = menu.Page == MenuPage.Pause;
        var winner = paused ? null : game.Winner ?? throw new InvalidOperationException("Missing match winner.");
        var accent = winner == null ? Cyan : GetColor(winner.Seat.Tint);
        if (winner == null)
        {
            Strip(77, 68, 24, 73, 14, accent);
            Strip(115, 68, 24, 73, 14, accent);
        }
        else
        {
            DrawCircle(114, 104, 42, Gold);
            Trophy(new(114, 104), Ink);
        }
        string title = winner == null ? "PAUSED" : $"{Label(winner)} WINS";
        Line(title, 196, 111, 111, 533, Fade(accent, 0.38f), true);
        Line(title, 191, 104, 111, 533, Paper, true);

        for (int i = 0; i < menu.Items.Count; i++)
        {
            var row = menu.Items[i];
            var box = Row(menu, i);
            float y = box.Y + box.Height / 2;
            bool focus = i == menu.Cursor;
            if (focus || row.Choice == Choice.Rematch || row.Choice == Choice.Shuffle) Ribbon(box, focus);
            ChoiceIcon(row.Choice, new(box.X + 58, y), focus ? Ink : Steel);
            Line(row.Name.ToUpperInvariant(), box.X + 111, y, 51, box.Width - 196, focus ? Ink : Paper, true);
            if (focus) Chevron(new(box.X + box.Width - 45, y), Vector2.UnitX, 16, Ink);
        }
        var choice = menu.Selected.Choice;
        string hint = menu.Selected.Hint;
        if (choice == Choice.Settings)
            hint = paused ? "Rule edits apply on restart." : "Rule edits apply next match.";
        Line(hint, 409, 749, 34, 681, Paper, center: true);

        ChoiceIcon(Choice.Layout, new(845, 106), Steel);
        Line(menu.MapName, 893, 106, 54, 269, Paper, true);
        MatchTarget(game.Round.Target, 106);
        float next = menu.Settings[Dial.Target];
        if (next != game.Round.Target && (choice == Choice.Restart || choice == Choice.Rematch || choice == Choice.Shuffle))
        {
            Line(paused ? "ON RESTART" : "NEXT MATCH", 1198, 749, 48, 353, Gold, true, right: true);
            MatchTarget(next, 749);
        }
        ScoreSeat(game.One, 966, Cyan);
        ScoreSeat(game.Two, 1350, Pink);
        Text(":", 1158, 414, 101, Paper, true);
        if (game.Winner is { } scorer && game.Finisher?.Owner == scorer && Trick() is { Length: > 0 } play)
            Line($"{Label(scorer)} SCORED: {play}", 1158, 643, 53, 702, Gold, true, center: true);
    }

    private void MatchTarget(float points, int y)
    {
        Trophy(new(1246, y), Gold);
        Line($"FIRST TO {points}", 1290, y, 50, 253, Paper, true);
    }

    private void ScoreSeat(Player player, int x, Color tint)
    {
        var cpu = player == game.Two ? game.Opponent : null;
        Courier(new(x - 51, 245), tint, 1.22f, cpu != null);
        Line(Label(player), x + 34, 245, 64, 113, tint, true, center: true);
        string name = cpu is { } level ? $"{player.Character.Name} / {level.Name}" : player.Character.Name;
        Line(name, x, 304, 36, 310, Paper, center: true);
        Line($"{player.Score}", x, 422, 193, 272, tint, true, center: true);
        int count = game.Round.Target;
        float step = Math.Min(67, 292f / count);
        for (int i = 0; i < count; i++)
            Strip(x + (i - count / 2f) * step, 535, step - 8, 18, 7, i < player.Score ? tint : Fade(tint, 0.23f));
    }

}
