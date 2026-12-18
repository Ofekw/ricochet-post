using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.MenuLayout;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed partial class MatchView
{
    private void Rulebook()
    {
        bool groups = menu.Page == MenuPage.Settings;
        string title = (groups ? Choice.Settings.Name : menu.Section.Name).ToUpperInvariant();
        ChoiceIcon(Choice.Settings, new(110, 82), Cyan);
        Line(title, 166, 85, 87, 444, Fade(Cyan, 0.34f), true);
        Line(title, 161, 80, 87, 444, Paper, true);
        var (count, slots) = ScrollList(menu);
        int end = Math.Min(count, menu.FirstVisible + slots);
        if (count > slots)
        {
            Line($"{menu.FirstVisible + 1}-{end} / {count}", 837, 83, 32, 214, Steel, right: true);
            ScrollRail(count, slots);
        }
        for (int i = menu.FirstVisible; i < end; i++) RuleRow(i);
        if (groups)
        {
            for (int i = 0; i < 17; i++)
                Strip(74 + 40 * i, 525, 24, 6, 5, Fade(i % 2 == 0 ? Cyan : Pink, 0.68f));
            for (int i = count; i < menu.Items.Count; i++) RuleRow(i);
            SettingsPreview();
        }
        else RulePreview();
    }

    private void ScrollRail(int count, int slots)
    {
        var first = Row(menu, menu.FirstVisible);
        var last = Row(menu, menu.FirstVisible + slots - 1);
        float top = first.Y + first.Height + 5;
        float height = last.Y - top - 5;
        float thumb = Math.Max(32, height * slots / count);
        float y = top + (height - thumb) * menu.FirstVisible / (count - slots);
        DrawRectangleV(new(810, top), new(6, height), Fade(Steel, 0.35f));
        DrawRectangleV(new(806, y), new(14, thumb), Steel);
        for (int d = -1; d <= 1; d += 2)
        {
            var (box, _) = ScrollButton(menu, d > 0);
            if (box.Width == 0) continue;
            Chevron(new(box.X + box.Width / 2, box.Y + box.Height / 2 + d * 8), d * Vector2.UnitY, 17, Paper);
        }
    }

    private void RuleRow(int index)
    {
        var row = menu.Items[index];
        var box = Row(menu, index);
        float cy = box.Y + box.Height / 2, right = box.X + box.Width;
        bool focus = index == menu.Cursor;
        var color = focus ? Ink : Paper;
        if (focus) Ribbon(box, true);
        if (row.Group != null)
        {
            Line(row.Name.ToUpperInvariant(), box.X + 41, cy, 47, 423, color, true);
            string changed = row.Value;
            if (changed.Length > 0) Line(changed, right - 85, cy, 30, 165, focus ? Ink : Gold, right: true);
            Chevron(new(right - 43, cy), Vector2.UnitX, 14, focus ? Ink : Steel);
            if (focus) Chevron(new(right - 60, cy), Vector2.UnitX, 14, Ink);
            return;
        }
        bool edited = row.Dial is { } dial && menu.Settings[dial] != dial.Initial;
        if (edited) DrawCircleV(new(box.X + 24, cy), 7, focus ? Ink : Gold);
        if (row.Choice != null) ChoiceIcon(row.Choice, new(box.X + 60, cy), focus ? Ink : Steel);
        float x = box.X + (row.Choice != null ? 113 : 41);
        Line(row.Name.ToUpperInvariant(), x, cy, 42, right - x - ValueWidth(menu), color, true);
        if (row.Adjustable) Adjuster(row, box, focus ? Ink : edited ? Gold : Cyan);
    }

    private void SettingsPreview()
    {
        var item = menu.Selected;
        const int center = 1213, width = 638;
        if (item.Group is not { } group)
        {
            ChoiceIcon(item.Choice, new(center, 172), Cyan);
            Line(item.Name.ToUpperInvariant(), center, 284, 68, width, Paper, true, center: true);
            string value = item.Adjustable ? item.Value : $"{menu.Settings.Changed} changed";
            Line(value.ToUpperInvariant(), center, 408, 109, width, Gold, true, center: true);
            if (item.Adjustable)
            {
                Keycap(center, 552, 104, Key(item.Choice == Choice.Audio ? Keys.Mute : Keys.Fullscreen));
                Line("Toggle in game", center, 625, 34, width, Steel, center: true);
            }
            else Paragraph(item.Hint, center, 609, width, 32, Paper, 206);
            return;
        }

        Line(group.Name.ToUpperInvariant(), center, 88, 69, width, Cyan, true, center: true);
        Paragraph(group.Hint, center, 205, width, 32, Steel, 138);
        var rules = Dial.All.Where(d => d.Group == group)
            .OrderByDescending(d => menu.Settings[d] != d.Initial).ToArray();
        const int previewSlots = 6;
        for (int i = 0; i < Math.Min(previewSlots, rules.Length); i++)
        {
            var dial = rules[i];
            float value = menu.Settings[dial];
            int y = 322 + 62 * i;
            DrawRectangle(891, y - 31, width, 2, Fade(Steel, 0.18f));
            Line(dial.Label, 897, y, 32, 369, Paper);
            Line(GameSettings.Format(dial, value).ToUpperInvariant(), 1528, y, 40, 248,
                value == dial.Initial ? Cyan : Gold, true, right: true);
        }
        if (rules.Length > previewSlots)
            Text($"+ {rules.Length - previewSlots} more", center, 721, 33, Steel);
    }

    private void RulePreview()
    {
        if (menu.Selected.Dial is not { } dial) throw new InvalidOperationException("Missing rule for menu row.");
        float value = menu.Settings[dial];
        const int center = 1213, left = 917, width = 592, y = 352;
        Line(menu.Selected.Name.ToUpperInvariant(), center, 100, 62, 645, Paper, true, center: true);
        Line(menu.Selected.Value.ToUpperInvariant(), center, 233, 113, 645,
            value == dial.Initial ? Cyan : Gold, true, center: true);
        float Mark(float v) => left + (v - dial.Min) / (dial.Max - dial.Min) * width;
        DrawRectangle(left, y - 4, width, 8, Steel);
        int steps = (int)Math.Round((dial.Max - dial.Min) / dial.Step);
        for (int i = 0; i <= steps; i++)
            DrawRectangle(left + i * width / steps - 2, y - 12, 4, 24, Steel);
        DrawCircleV(new(Mark(value), y), 22, Ink);
        DrawCircleV(new(Mark(value), y), 17, Gold);
        float start = Mark(dial.Initial);
        DrawTriangle(new(start - 12, y - 44), new(start, y - 26), new(start + 12, y - 44), Cyan);
        Line(GameSettings.Format(dial, dial.Min), left, y + 58, 31, 272, Steel);
        Line(GameSettings.Format(dial, dial.Max), left + width, y + 58, 31, 272, Steel, right: true);
        Line($"Default: {GameSettings.Format(dial, dial.Initial)}", center, 505, 34, width, Cyan, center: true);
        Paragraph(menu.Selected.Hint, center, 651, 641, 33, Paper, 214);
    }
}
