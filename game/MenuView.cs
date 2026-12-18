using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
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
    internal const float ValueWidth = 254;

    internal static Rectangle MenuBounds(GameMenu menu, int index)
    {
        if (menu.Page == MenuPage.Help) return new(88, 680, 642, 60);
        float step = Math.Min(84, 550f / menu.Items.Count);
        float top = 464 - step * menu.Items.Count / 2;
        return new(88, top + index * step + 3, 642, step - 6);
    }

    private void Line(string text, float x, float y, int height, float width, Color color,
        bool headline = false, bool right = false)
    {
        var font = headline ? display : small;
        float Measure() => MeasureTextEx(font, text, height, headline ? height * 0.025f : 0.8f).X;
        float w = Measure();
        if (w > width)
        {
            height = (int)(height * width / w);
            w = Measure();
        }
        Text(text, x + (right ? -w : w) / 2, y, height, color, headline);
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
            var at = World(arena.Start(seat)) - new Vector2(0, 19);
            var tint = GetColor(seat.Tint);
            DrawCircleV(at, 39, Ink);
            DrawCircleV(at, 33, tint);
            Text(seat.Label, at.X, at.Y, 40, Ink, true);
        }
        foreach (var item in Pickup.All)
        {
            if (menu.Settings.PickupFor(item).Respawn == 0) continue;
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
        DrawRectangle(0, 0, Size.Width, Size.Height, Fade(Ink, 0.89f));
        var (section, title) = menu.Page switch
        {
            MenuPage.Home => ("SOLDAT  +  JJ2     /     ALPHA", Size.Title),
            MenuPage.Cpu => ("SOLO   /   CPU DIFFICULTY", "Pick a rival"),
            MenuPage.Map => ("ARENA 3   /   GENERATOR", "Choose a map"),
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
            case MenuPage.Home:
            case MenuPage.Map:
                MapPreview();
                break;
            case MenuPage.Cpu:
                RivalPreview();
                break;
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
            Paragraph(menu.Selected.Hint, 800, 779, 1440, 28, Paper);
        DrawRail();
        string move = pad ? "D-PAD  move" : "W S / UP DOWN  move";
        string accept = pad ? Button(Buttons.Jump) : "ENTER / F";
        string back = pad ? Button(Buttons.Back) : Key(Keys.Pause);
        string change = pad ? "LEFT RIGHT" : "A D / LEFT RIGHT";
        string shortcut = menu.Page switch
        {
            MenuPage.Home or MenuPage.Map or MenuPage.Cpu =>
                $"{(pad ? Button(Navigation.Couch.PadShuffle) : Key(Navigation.Couch.Shuffle))}  new map",
            MenuPage.Settings or MenuPage.Rules when game.Paused => "Rules apply on restart",
            MenuPage.Rules => "New match rules",
            _ => ""
        };
        string hint = menu.Selected.Adjustable ? $"{change}  adjust" : "";
        string action = menu.Page == MenuPage.Rules ? "reset one" : "select";
        Line($"{move}     {hint}     {accept}  {action}     {back}  {(menu.Page == MenuPage.Home ? "quit" : "back")}",
            95, 858, 24, 1020, Steel);
        Line(shortcut, 1505, 858, 24, 370, Gold, right: true);
        if (!audio.Available || menu.Muted)
            Line(audio.Available ? "MUTED" : "NO AUDIO", 1510, 43, 22, 190, Steel, right: true);
    }

    private void DrawRail()
    {
        const int y = 820;
        DrawRectangle(0, y - 1, Size.Width, 3, Fade(Steel, 0.35f));
        float lead = menuClock * 540 % Size.Width;
        for (int i = 0; i < 12; i++)
        {
            float x = (lead - 15 * i + Size.Width) % Size.Width;
            DrawCircleV(new(x, y), 8 - 0.48f * i, Fade(Gold, 1 - i / 12f));
        }
    }

    private void DrawOption(int index)
    {
        var row = menu.Items[index];
        var bounds = MenuBounds(menu, index);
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
            Text("<", right - ValueWidth + 21, cy, 28, tint);
            Text(">", right - 23, cy, 28, tint);
            Text(value, right - ValueWidth / 2, cy, 26, tint);
        }
        else if (value.Length > 0) Line(value, right - 28, cy, 28, ValueWidth, tint, right: true);
    }

    private void MapPreview()
    {
        Line(menu.MapName, 806, 143, 70, 420, Paper, true);
        Line($"SEED {arena.Seed:0000}", 1508, 148, 28, 230, Gold, right: true);
        for (int y = 185; y <= 601; y += 416)
        {
            DrawRectangle(802, y, 712, 13, Steel);
            for (int x = 816; x < 1513; x += 31) DrawCircle(x, y + 6, 3, Ink);
        }
        Blit(preview, new(806, 201, 704, 396));
        var settings = menu.Settings;
        float lives = settings[Dial.Lives];
        string summary = $"FIRST TO {settings[Dial.Target]}    /    {lives} {(lives == 1 ? "LIFE" : "LIVES")}    /    {settings[Dial.Hearts]} HP";
        Text(summary, 1158, 658, 31, Paper);
        Text(menu.Page == MenuPage.Map ? "GOLD  wraps      BLUE STEEL  holds"
            : $"{GameSettings.Format(Dial.Loadout, settings[Dial.Loadout]).ToUpperInvariant()}    /    {(settings.Changed == 0 ? "STANDARD RULES" : "CUSTOM RULES")}",
            1158, 705, 25, Cyan);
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
