using Raylib_cs;

namespace RicochetPost;

// All targets live in the same 1600 x 900 surface as the renderer, after letterboxing.
internal static class MenuLayout
{
    public const int ValueWidth = 254;
    public static readonly Rectangle Postcard = new(701, 155, 856, 498);

    public static Rectangle Row(GameMenu menu, int index)
    {
        if (menu.Page == MenuPage.Home) return index < 2
            ? new(56, 182 + index * 122, 595, 103)
            : new(56, 436 + (index - 2) * 83, 595, 74);
        if (menu.Page is MenuPage.Map or MenuPage.Cpu)
            return new(56, 182 + index * 111 + (index == menu.Items.Count - 1 ? 30 : 0), 595, 92);
        if (menu.Page == MenuPage.Help) return index == menu.Cursor ? new(998, 435, 548, 86) : default;
        float step = Math.Min(84, 550f / menu.Items.Count);
        float top = 464 - step * menu.Items.Count / 2;
        return new(88, top + index * step + 3, 642, step - 6);
    }

    public static Rectangle Arrow(GameMenu menu, Rectangle row, bool right)
    {
        float left = menu.Page == MenuPage.Help ? row.X : row.X + row.Width - ValueWidth;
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
        MenuKey.Accept => new(menu.Selected.Adjustable ? 601 : 450, 812, 355, 68),
        MenuKey.Shuffle when menu.CanShuffle => new(1000, 812, 232, 68),
        MenuKey.Back => new(1345, 812, 218, 68),
        _ => default
    };
}
