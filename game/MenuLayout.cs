using System.Numerics;
using Raylib_cs;

namespace RicochetPost;

// All targets live in the same 1600 x 900 surface as the renderer, after letterboxing.
internal static class MenuLayout
{
    public static int ValueWidth(GameMenu menu) => menu.Page == MenuPage.Rules ? 312 : 254;
    public static readonly Rectangle Postcard = new(701, 155, 856, 498);
    public const int RuleCenter = 1213;
    public const int WheelY = 312, WheelRadiusX = 274, WheelRadiusY = 194;
    public static int LoadoutCount => Sheets.Weapon.All.Length + 1;

    public static (int Choice, Vector2 At, int Radius) LoadoutMark(int selected, int slot)
    {
        // Mixed precedes the weapons. Rotate their order to put the current choice at the top.
        var (sin, cos) = MathF.SinCos(MathF.Tau * slot / LoadoutCount);
        var at = new Vector2(RuleCenter + WheelRadiusX * sin, WheelY - WheelRadiusY * cos);
        return ((selected + slot) % LoadoutCount, at, slot == 0 ? 55 : 37);
    }

    public static (int Count, int Slots) ScrollList(GameMenu menu) => menu.Page switch
    {
        MenuPage.Settings => (Sheets.Category.All.Length, 5),
        MenuPage.Rules => (menu.Items.Count, 8),
        _ => default
    };

    public static (Rectangle Bounds, int Target) ScrollButton(GameMenu menu, bool down)
    {
        var (count, slots) = ScrollList(menu);
        int target = menu.FirstVisible + (down ? slots : -1);
        if (target < 0 || target >= count) return default;
        var edge = Row(menu, target + (down ? -1 : 1));
        return (new(782, edge.Y, 62, edge.Height), target);
    }

    public static Rectangle Row(GameMenu menu, int index)
    {
        if (menu.Page == MenuPage.Home) return index < 2
            ? new(56, 182 + index * 122, 595, 103)
            : new(56, 436 + (index - 2) * 83, 595, 74);
        if (menu.Page is MenuPage.Map or MenuPage.Cpu)
            return new(56, 182 + index * 111 + (index == menu.Items.Count - 1 ? 30 : 0), 595, 92);
        if (menu.Page == MenuPage.Help) return index == menu.Cursor ? new(998, 435, 548, 86) : default;
        if (menu.Page is MenuPage.Settings or MenuPage.Rules)
        {
            var (count, slots) = ScrollList(menu);
            if (index >= count) return new(56, 545 + (index - count) * 74, 716, 64);
            int slot = index - menu.FirstVisible;
            if (slot < 0 || slot >= slots) return default;
            int spacing = menu.Page == MenuPage.Settings ? 74 : 78;
            return new(56, 148 + slot * spacing, 716, spacing - 10);
        }
        float step = Math.Min(84, 550f / menu.Items.Count);
        float top = 464 - step * menu.Items.Count / 2;
        return new(88, top + index * step + 3, 642, step - 6);
    }

    public static Rectangle Arrow(GameMenu menu, Rectangle row, bool right)
    {
        float left = menu.Page == MenuPage.Help ? row.X : row.X + row.Width - ValueWidth(menu);
        return new(right ? row.X + row.Width - 60 : left, row.Y, 60, row.Height);
    }

    public static Rectangle Prompt(GameMenu menu, MenuKey key) => key switch
    {
        MenuKey.Up or MenuKey.Down when menu.Page == MenuPage.Help => default,
        MenuKey.Up => new(55, 812, 56, 68),
        MenuKey.Down => new(111, 812, 56, 68),
        MenuKey.Left when menu.Page == MenuPage.Help => new(55, 812, 56, 68),
        MenuKey.Right when menu.Page == MenuPage.Help => new(111, 812, 56, 68),
        MenuKey.Left when menu.Selected.Adjustable => new(324, 812, 56, 68),
        MenuKey.Right when menu.Selected.Adjustable => new(380, 812, 56, 68),
        MenuKey.Accept => new(menu.Selected.Adjustable ? 601 : 450, 812, menu.Page == MenuPage.Rules ? 381 : 355, 68),
        MenuKey.Shuffle or MenuKey.ResetRule when key == menu.SecondaryKey =>
            new(1000, 812, key == MenuKey.ResetRule ? 262 : 232, 68),
        MenuKey.Back when menu.CanBack => new(1345, 812, 218, 68),
        _ => default
    };
}
