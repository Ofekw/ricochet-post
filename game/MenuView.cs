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
        var font = headline ? display : small;
        float Measure() => MeasureTextEx(font, text, height, headline ? height * 0.025f : 0.8f).X;
        float w = Measure();
        if (w > width)
        {
            height = (int)(height * width / w);
            w = Measure();
        }
        Text(text, center ? x : x + (right ? -w : w) / 2, y, height, color, headline);
    }

    private void Paragraph(string text, float x, float y, float width, int height, Color color)
    {
        var lines = new List<string>();
        string line = "";
        foreach (var word in text.Split(' '))
        {
            string candidate = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && MeasureTextEx(small, candidate, height, 0.8f).X > width)
            {
                lines.Add(line);
                line = word;
            }
            else line = candidate;
        }
        lines.Add(line);
        for (int i = 0; i < lines.Count; i++)
            Text(lines[i], x, y + (i - (lines.Count - 1) / 2f) * (height + 5), height, color);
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
            bool cpu = menu.Selected.Choice == Choice.Solo && seat == Seat.Two;
            float x = at.X, y = at.Y - 52;
            DrawTriangle(new(x - 32, y + 26), at + new Vector2(0, 10), new(x + 32, y + 26), Ink);
            DrawRectangleRounded(new(x - 57, y - 42, 114, 82), 0.35f, 6, Ink);
            DrawTriangle(new(x - 26, y + 25), at, new(x + 26, y + 25), tint);
            DrawRectangleRounded(new(x - 50, y - 35, 100, 68), 0.25f, 6, tint);
            Line(cpu ? "CPU" : seat.Label, x, y - 1, 55, 96, Ink, true, center: true);
        }
        foreach (var item in Pickup.All)
        {
            if (menu.Settings.PickupFor(item, arena.Seed).Respawn == 0) continue;
            var at = World(arena.Bonus(item));
            DrawCircleV(at, 31, Ink);
            DrawRing(at, 29, 33, 0, 360, 32, item == Pickup.Ammo ? Bonus : Paper);
            stage.Sprite(bank.Get(item.Icon).At(menuClock), at, item.Size * 1.35f, centered: true);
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
        else OtherMenus();
        Prompts(pad);
        if (!audio.Available || menu.Muted)
            Line(audio.Available ? "MUTED" : "NO AUDIO", 1545, 32, 24, 190, Steel, right: true);
    }

    private void OtherMenus()
    {
        var (section, title) = menu.Page switch
        {
            MenuPage.Settings => ("SETTINGS   /   BOTH FIGHTERS", "House rules"),
            MenuPage.Rules => ("SETTINGS   /   HOUSE RULES", menu.Section.Name),
            MenuPage.Pause => (menu.MapName, "Paused"),
            MenuPage.Finish when game.Winner is { } winner => (menu.MapName, $"{Label(winner)} wins"),
            MenuPage.Help => ("CONTROLS   /   ONE SCREEN", "How to play"),
            MenuPage.Reset => ("SETTINGS   /   HOUSE RULES", "Reset rules?"),
            MenuPage.Quit => (Size.Title.ToUpperInvariant(), "Quit game?"),
            _ => throw new InvalidOperationException($"No menu for {menu.Page}.")
        };
        Color accent = menu.Page == MenuPage.Finish ? GetColor(game.Winner!.Seat.Tint) : Cyan;
        Line(section, 96, 46, 27, 645, accent);
        Line(title.ToUpperInvariant(), 98, 119, 112, 648, Fade(accent, 0.31f), true);
        Line(title.ToUpperInvariant(), 94, 113, 112, 648, Paper, true);

        for (int i = 0; i < menu.Items.Count; i++) DrawOption(i);
        switch (menu.Page)
        {
            case MenuPage.Settings:
                SettingsPreview();
                break;
            case MenuPage.Rules:
                RulePreview();
                break;
            case MenuPage.Pause:
            case MenuPage.Finish:
                MatchSummary();
                break;
            case MenuPage.Help:
                Help();
                break;
            case MenuPage.Quit:
            case MenuPage.Reset:
                Paragraph(menu.Page == MenuPage.Quit ? "Close the game and return to the desktop?"
                    : $"Restore all {Dial.All.Length} rules? Your arena, sound and display stay as they are.",
                    1154, 450, 570, 36, Paper);
                break;
        }
        if (menu.Page != MenuPage.Help)
            Paragraph(menu.Selected.Hint, 800, 765, 1440, 25, Paper);
    }

    private void Ribbon(Rectangle box, bool focus)
    {
        if (focus)
        {
            // The streak settles behind the new focus without moving the label or hit target.
            float trail = Math.Clamp(1 - (menuClock - focusAt) / 0.16f, 0, 1);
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
        float x = box.X + box.Width - ValueWidth / 2, y = box.Y + box.Height / 2;
        Chevron(new(Arrow(box, false).X + 30, y), -Vector2.UnitX, 11, tint);
        Chevron(new(Arrow(box, true).X + 30, y), Vector2.UnitX, 11, tint);
        if (row.Choice == Choice.Solo)
        {
            Text("VS CPU", x, y - 19, 25, tint);
            y += 15;
        }
        Line(row.Value.ToUpperInvariant(), x, y, row.Dial == null ? 41 : 34, 148, tint, true, center: true);
    }

    private void Prompts(bool pad)
    {
        string action = menu.Page switch
        {
            MenuPage.Home when menu.Selected.Choice == Choice.Solo => "Next",
            MenuPage.Rules => "Reset one",
            MenuPage.Map when menu.Selected.Choice == Choice.Seed => "Keep map",
            MenuPage.Cpu => menu.Selected.Adjustable ? "Switch" : "Pick P1",
            _ => "Select"
        };
        string back = menu.Page switch
        {
            MenuPage.Home => "Quit",
            MenuPage.Pause => "Resume",
            MenuPage.Finish => "Home",
            _ => "Back"
        };
        float y = Prompt(menu, MenuKey.Back).Y + 34;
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
        Pair(MenuKey.Up, MenuKey.Down, "Move");
        if (menu.Selected.Adjustable)
            Pair(MenuKey.Left, MenuKey.Right, menu.Selected.Choice == Choice.Solo ? "CPU level" : "Change");
        float start = Prompt(menu, MenuKey.Accept).X + 58;
        if (pad) Keycap(start, y, 48, Button(Buttons.Jump), true);
        else
        {
            Keycap(start, y, 106, Key(Seat.Two.Fire));
            Keycap(start + 87, y, 46, Key(Seat.One.Fire));
        }
        Line(action, start + (pad ? 42 : 126), y, 34, 197, Paper);
        if (menu.CanShuffle)
        {
            float x = Prompt(menu, MenuKey.Shuffle).X + 30;
            Keycap(x, y, 46, pad ? Button(Navigation.Couch.PadShuffle) : Key(Navigation.Couch.Shuffle), pad);
            Line("New map", x + 40, y, 34, 158, Paper);
        }
        else if (menu.Page is MenuPage.Settings or MenuPage.Rules && game.Paused)
            Line("On restart", 1025, y, 32, 289, Gold);
        float backX = Prompt(menu, MenuKey.Back).X + 44;
        Keycap(backX, y, 78, pad ? Button(Buttons.Back) : Key(Keys.Pause), pad);
        Line(back, backX + 55, y, 34, 119, Paper);
    }

    private void DrawOption(int index)
    {
        var row = menu.Items[index];
        var bounds = MenuLayout.Row(menu, index);
        float x = bounds.X, y = bounds.Y, h = bounds.Height, w = bounds.Width;
        float cy = y + h / 2, right = x + w;
        bool focus = index == menu.Cursor;
        bool edited = row.Dial is { } dial && menu.Settings[dial] != dial.Initial;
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
        if (edited) DrawCircleV(new(x + 13, cy), 5, focus ? Ink : Gold);
        var value = row.Value;
        float labelWidth = value.Length > 0 ? w - ValueWidth - 36 : w - 54;
        Line(row.Name.ToUpperInvariant(), x + 30, cy, (int)Math.Min(46, h * 0.74f), labelWidth, focus ? Ink : Paper, true);
        var tint = focus ? Ink : edited ? Gold : Cyan;
        if (row.Adjustable)
        {
            Adjuster(row, bounds, tint);
        }
        else if (value.Length > 0) Line(value, right - 28, cy, 28, ValueWidth, tint, right: true);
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

    private void SettingsPreview()
    {
        if (menu.Selected.Group is not { } group)
        {
            Text(menu.Selected.Name.ToUpperInvariant(), 1158, 365, 72, Paper, true);
            Text(menu.Selected.Adjustable ? menu.Selected.Value : $"{menu.Settings.Changed} changed",
                1158, 471, 60, Gold, true);
            return;
        }
        Line(group.Name.ToUpperInvariant(), 854, 155, 65, 630, Cyan, true);
        int i = 0;
        foreach (var dial in Dial.All.Where(d => d.Group == group))
        {
            float y = 244 + 54 * i++;
            float value = menu.Settings[dial];
            Line(dial.Label, 858, y, 28, 339, Steel);
            Line(GameSettings.Format(dial, value), 1500, y, 29, 290, value == dial.Initial ? Paper : Gold, right: true);
        }
    }

    private void RulePreview()
    {
        if (menu.Selected.Dial is not { } dial) throw new InvalidOperationException("Missing rule for menu row.");
        float value = menu.Settings[dial];
        Text(menu.Selected.Name.ToUpperInvariant(), 1158, 238, 52, Paper, true);
        Text(menu.Selected.Value, 1158, 362, 112, value == dial.Initial ? Cyan : Gold, true);
        const int left = 878, width = 560, y = 493;
        float Mark(float v) => left + (v - dial.Min) / (dial.Max - dial.Min) * width;
        DrawRectangle(left, y - 3, width, 6, Steel);
        int steps = (int)Math.Round((dial.Max - dial.Min) / dial.Step);
        for (int i = 0; i <= steps; i++)
            DrawRectangle(left + i * width / steps - 2, y - 10, 4, 20, Steel);
        float start = Mark(dial.Initial);
        DrawTriangle(new(start - 10, y - 31), new(start, y - 17), new(start + 10, y - 31), Cyan);
        DrawCircleV(new(Mark(value), y), 16, Ink);
        DrawCircleV(new(Mark(value), y), 12, Gold);
        Line(GameSettings.Format(dial, dial.Min), left, y + 45, 25, 230, Steel);
        Line(GameSettings.Format(dial, dial.Max), left + width, y + 45, 25, 230, Steel, right: true);
        Text($"DEFAULT   {GameSettings.Format(dial, dial.Initial)}", 1158, 647, 29, Cyan);
    }

    private void MatchSummary()
    {
        Text(game.Opponent is { } cpu ? $"P1   VS   CPU / {cpu.Name.ToUpperInvariant()}" : "P1   VS   P2",
            1158, 228, 36, Paper);
        Text($"{game.One.Score}", 1000, 395, 162, Cyan, true);
        Text(":", 1158, 395, 96, Paper, true);
        Text($"{game.Two.Score}", 1316, 395, 162, Pink, true);
        Text(Trick(), 1158, 547, 52, Gold, true);
        Text($"FIRST TO {game.Round.Target}    /    {menu.MapName}", 1158, 643, 28, Paper);
    }

    private void Help()
    {
        var p1 = Seat.One;
        var p2 = Seat.Two;
        void Row(int y, string action, string one, string two, string pad)
        {
            Line(action, 105, y, 26, 154, Steel);
            Text(one, 335, y, 25, Cyan);
            Text(two, 492, y, 25, Pink);
            Text(pad, 660, y, 25, Paper);
        }
        Row(223, "", p1.Label, p2.Label, "PAD");
        Row(273, "MOVE", $"{Key(p1.Left)} / {Key(p1.Right)}", "ARROWS", "L STICK");
        Row(323, "READY", Key(p1.Fire), Key(p2.Fire), Button(Buttons.Jump));
        Row(373, "FIRE", Key(p1.Fire), Key(p2.Fire), $"{Button(Buttons.Fire)} / {Button(Buttons.Trigger)}");
        Row(423, "AIM", $"{Key(p1.Up)} / {Key(p1.Down)}", "UP / DOWN", "R STICK");
        Row(473, "JUMP", Key(p1.Jump), Key(p2.Jump), $"{Button(Buttons.Jump)} / {Button(Buttons.AltJump)}");
        Row(523, "DASH", Key(p1.Dash), Key(p2.Dash), Button(Buttons.Dash));
        Paragraph("One pad controls P1 in solo or P2 in a local duel. Esc or Start pauses the match.", 410, 608, 624, 25, Paper);
        int y = 116;
        foreach (var tip in Guide.All)
        {
            Text(tip.Name, 1160, y, 36, Gold, true);
            Paragraph(tip.Hint, 1160, y + 60, 675, 25, Paper);
            y += 139;
        }
    }
}
