using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed partial class StageView
{
    private const int SkyWidth = 400;
    private const int SkyHeight = 225;
    private static int SkyTop => ScreenSize.Height + TrimHeight + Lip * TerrainGrid.Rows;

    private readonly record struct Light(Color High, Color Haze, Color Disc, Color Peaks, Color Town, Color Dock);

    private void PaintDistricts()
    {
        // Three small panoramas and a transparent sheet of moving parts.
        // The preview and the fight use the same atlas, even when rerolling.
        for (int page = 0; page < 4; page++)
        {
            int x = page * SkyWidth;
            BeginScissorMode(x, SkyTop, SkyWidth, SkyHeight);
            Rlgl.PushMatrix();
            Rlgl.Translatef(x, SkyTop, 0);
            Rlgl.DisableBackfaceCulling();
            if (page == 3)
            {
                PaintAirship();
                PaintHoists();
            }
            else
            {
                BeginBlendMode(BlendMode.AlphaPremultiply);
                PaintSky(page);
                EndBlendMode();
            }
            Rlgl.PopMatrix();
            EndScissorMode();
            Rlgl.EnableBackfaceCulling();
        }
    }

    private void PaintSky(int page)
    {
        var light = page switch
        {
            0 => new Light(new(45, 35, 102), new(207, 111, 96), new(246, 174, 121),
                new(112, 73, 121), new(62, 52, 99), new(28, 29, 64)),
            1 => new Light(new(20, 38, 80), new(84, 157, 149), new(167, 206, 174),
                new(55, 99, 120), new(36, 69, 95), new(18, 37, 65)),
            _ => new Light(new(38, 30, 89), new(138, 113, 175), new(206, 180, 204),
                new(82, 71, 135), new(48, 50, 98), new(22, 29, 66))
        };
        var random = new Random(173 + page);
        var high = ColorLerp(light.High, arena.SkyTop, 0.08f);
        var deep = ColorLerp(light.Dock, arena.SkyBottom, 0.22f);
        DrawRectangleGradientV(0, 0, SkyWidth, 105, high, light.Haze);
        DrawRectangleGradientV(0, 105, SkyWidth, 120, light.Haze, deep);

        for (int i = 0; i < 70; i++)
            DrawPixel(random.Next(SkyWidth), random.Next(59), ColorLerp(high, light.Disc, 0.52f));
        bool sortingHall = page == 2 && arena.IsStandalone;
        int sun = sortingHall ? 301 : page == 1 ? 116 : 269;
        int horizon = page == 2 ? 65 : 70;
        var air = ColorLerp(high, light.Haze, horizon / 105f);
        var disc = ColorLerp(air, light.Disc, 0.54f);
        var glow = ColorLerp(Color.Blank, disc, 0.03f);
        for (int r = 46; r > 22; r -= 4) DrawCircle(sun, horizon, r, glow);
        for (int y = -22; y <= 22; y++)
        {
            int half = (int)MathF.Sqrt(22 * 22 - y * y);
            int end = half;
            if (page == 2 && Math.Abs(y + 6) <= 20)
                end = Math.Min(half, 9 - (int)MathF.Sqrt(400 - (y + 6) * (y + 6)));
            if (end >= -half)
                DrawRectangle(sun - half, horizon + y, half + end + 1, 1, ColorLerp(disc, air, (y + 22) / 66f));
        }
        // The low sun doubles as a cancellation stamp.
        for (int x = -32; x <= 30; x++)
        for (int line = 0; line < 3; line++)
        {
            int y = horizon + 5 + 4 * line + (int)MathF.Round(2 * MathF.Sin(x * 0.19f));
            DrawRectangle(sun + x, y, 1, 2, ColorLerp(light.Peaks, light.Haze, 0.62f));
        }

        Span<int> bank = stackalloc int[80];
        for (int i = 0; i < 13; i++)
        {
            int x = random.Next(-50, 375), y = random.Next(30, 78);
            if (x < sun + 30 && x + 90 > sun - 22 && y > horizon - 30) y = horizon - random.Next(25, 35);
            var sky = ColorLerp(high, light.Haze, y / 105f);
            var cloud = ColorLerp(sky, light.Peaks, 0.47f);
            var rim = ColorLerp(sky, light.Disc, 0.25f);
            int length = random.Next(30, 76);
            bank.Clear();
            for (int j = 0; j < 5; j++)
            {
                int middle = random.Next(6, length - 5), r = random.Next(3, 11);
                for (int k = -r; k <= r; k++)
                {
                    int at = middle + k;
                    if (at >= 0 && at < length)
                        bank[at] = Math.Max(bank[at], (int)MathF.Sqrt(r * r - k * k));
                }
            }
            for (int j = 0; j < length; j++)
            {
                int top = y - bank[j];
                DrawRectangle(x + j, top, 1, y + 2 - top, cloud);
                if (bank[j] > 2) DrawPixel(x + j, top, rim);
            }
            DrawRectangle(x - 7, y + 1, length + 18, 1, cloud);
            DrawRectangle(x + 3, y + 4, length / 3, 1, rim);
        }

        for (int layer = 0; layer < 2; layer++)
        {
            var rock = ColorLerp(light.Peaks, light.Haze, layer == 0 ? 0.36f : 0);
            var snow = ColorLerp(rock, light.Disc, 0.28f);
            for (int x = -16; x < SkyWidth + 40; x += random.Next(31, 69))
            {
                int y = random.Next(66, 104) + layer * 18;
                if (Math.Abs(x - sun) < 34) y = Math.Max(y, horizon + 20);
                if (Math.Abs(x - SkyWidth / 2) < 43) y = Math.Max(y, 107);
                int size = random.Next(53, 98);
                int slope = page == 1 ? size / 2 : size;
                DrawTriangle(new(x, y), new(x - slope, 160), new(x + size, 160), rock);
                DrawTriangle(new(x, y), new(x + 7, y + 26), new(x + size, 160),
                    ColorLerp(rock, light.Town, 0.29f));
                for (int j = 1; j < 28; j += 3)
                {
                    int edge = x - slope * j / (160 - y);
                    DrawTriangle(new(edge, y + j), new(edge - random.Next(1, 5), y + j + 4),
                        new(edge + random.Next(2, 11), y + j + random.Next(2, 8)), j < 12 ? snow : rock);
                }
            }
        }

        var distant = ColorLerp(light.Peaks, light.Town, 0.53f);
        for (int x = -4; x < SkyWidth;)
        {
            int w = random.Next(6, 17), y = random.Next(102, 139);
            if (Math.Abs(x - SkyWidth / 2) < 38) y = Math.Max(y, 124);
            DrawRectangle(x, y, w, 167 - y, distant);
            DrawRectangle(x + 2, y - random.Next(2, 10), 2, 11, distant);
            DrawTriangle(new(x - 1, y), new(x + w + 1, y), new(x + w / 2, y - w / 2), distant);
            for (int i = 0; i < 5; i++)
                DrawRectangle(x + random.Next(1, w - 1), y + random.Next(1, 17), 1, 2, light.Peaks);
            x += w - 1;
        }
        DrawRectangleGradientV(0, 115, SkyWidth, 110, Color.Blank, deep);
        var iron = ColorLerp(light.Dock, light.Town, 0.48f);
        if (sortingHall)
        {
            // One continuous falloff across the open climbs, without a sill of dock windows.
            DrawRectangleGradientV(0, 121, SkyWidth, 42, Color.Blank, iron);
            DrawRectangleGradientV(0, 163, SkyWidth, SkyHeight - 163, iron, light.Dock);
        }
        else
        {
            Tower(page == 1 ? 270 : 76, 88, light);
            Tower(page == 1 ? 61 : 327, page == 2 ? 75 : 82, light);
            PaintDocks(light, random, iron);
        }
        PaintWinches(light, iron);
        if (sortingHall) PaintSortingHall(light);
        else PaintExchange(light, page != 0);
    }

    private static void PaintSortingHall(Light light)
    {
        const int center = SkyWidth / 2, throat = 37, bay = 49, outer = center - throat - 2 * bay;
        const int spring = 57, fade = 90;
        var wall = ColorLerp(light.Dock, light.Town, 0.64f);
        var shade = ColorLerp(light.Dock, light.Town, 0.24f);
        var rib = ColorLerp(light.Town, light.Peaks, 0.55f);
        var edge = ColorLerp(light.Peaks, light.Haze, 0.24f);
        var bronze = new Color(126, 88, 119);

        // All three circular segments end at the same spring line, above the highest roof.
        void Crown(int x, int halfSpan, int rise)
        {
            float radius = (halfSpan * halfSpan + rise * rise) / (2f * rise);
            float sweep = MathF.Atan2(halfSpan, radius - rise) * 180 / MathF.PI;
            var pivot = new Vector2(x, spring + radius - rise);
            for (int i = -halfSpan; i < halfSpan; i++)
            {
                float dx = i + 0.5f;
                int bottom = (int)(pivot.Y - MathF.Sqrt(radius * radius - dx * dx));
                DrawRectangle(x + i, 0, 1, bottom, wall);
            }
            DrawRing(pivot, radius - 1, radius + 2, 270 - sweep, 270 + sweep, 32, shade);
            DrawRing(pivot, radius + 2, radius + 5, 270 - sweep, 270 + sweep, 32, rib);
            DrawRing(pivot, radius + 5, radius + 6, 270 - sweep, 270 + sweep, 32, edge);
        }

        Crown(center, throat, 11);
        for (int side = -1; side <= 1; side += 2)
        {
            int end = side < 0 ? 0 : SkyWidth - outer;
            DrawRectangle(end, 0, outer, spring, wall);
            DrawRectangleGradientV(end, spring, outer, fade, wall, Color.Blank);
            DrawRectangleGradientV(side < 0 ? outer - 5 : SkyWidth - outer, spring - 2,
                5, fade, rib, Color.Blank);
            Crown(center + side * (throat + bay), bay, 34);

            // End the press at its rollers. The gaps below can open all the way to the basin.
            var axle = new Vector2(center + side * throat, spring - 6);
            var drive = new Vector2(center + side * 12, 34);
            DrawLineEx(drive, axle, 7, shade);
            DrawLineEx(drive, axle, 3, rib);
            DrawCircleV(axle, 10, shade);
            DrawCircleV(axle, 8, rib);
            for (int i = 0; i < 3; i++)
                DrawRectanglePro(new(axle.X, axle.Y, 15, 3), new(7.5f, 1.5f), i * 60 + side * 12, wall);
            DrawCircleV(axle, 4, shade);

            // Partly loaded pockets ride the two outer chains.
            int rail = center + side * 156;
            DrawRectangle(rail - 14, 0, 28, spring, light.Dock);
            DrawRectangleGradientV(rail - 14, spring, 28, fade, light.Dock, Color.Blank);
            for (int j = -1; j <= 1; j += 2)
                DrawRectangleGradientV(rail + j * 9 - 1, 0, 3, spring + fade, rib, Color.Blank);
            for (int i = 0; i < 3; i++)
            {
                int y = 54 + 24 * i;
                Rlgl.PushMatrix();
                Rlgl.Translatef(rail, y, 0);
                Rlgl.Rotatef(side * 10, 0, 0, 1);
                if (i != (side < 0 ? 2 : 1))
                {
                    DrawRectangle(-10, 0, 20, 13, rib);
                    DrawTriangle(new(-10, 0), new(10, 0), new(0, 9), wall);
                    DrawTriangle(new(-10, 0), new(10, 0), new(0, 7), edge);
                }
                DrawRectangle(-13, 10, 26, 8, wall);
                DrawRectangle(-13, 10, 26, 2, light.Town);
                DrawRectangle(-4, 12, 8, 2, light.Dock);
                Rlgl.PopMatrix();
            }

            // A winged letter cast into the lintel, above even the highest feed.
            for (int i = 0; i < 3; i++)
            {
                int root = center + side * 15, tip = center + side * (45 - i * 6), y = 23 + i * 6;
                DrawTriangle(new(root, y), new(tip, y - 4), new(root, y + 6), bronze);
                DrawTriangle(new(root, y + 2), new(tip, y - 4), new(root, y + 6), rib);
            }
        }
        PaintLetter(center, 29, light.Dock, light.Town, bronze, new Color(163, 119, 142));
    }

    private static void PaintExchange(Light light, bool remix)
    {
        const int x = SkyWidth / 2;
        int y = remix ? 168 : 149;
        float contrast = remix ? 0.13f : 0.30f;
        var wall = ColorLerp(light.Dock, light.Town, 0.64f);
        var brass = ColorLerp(wall, light.Peaks, contrast);
        var glint = ColorLerp(wall, light.Haze, contrast);
        var shadow = ColorLerp(wall, light.Dock, contrast);
        DrawRectangle(x - 29, y, 58, SkyHeight - y, shadow);
        DrawRectangle(x - 22, y, 44, SkyHeight - y, wall);
        DrawCircle(x, y + 53, 16, light.Town);
        DrawRectangle(x - 16, y + 53, 32, SkyHeight - y - 53, light.Town);
        for (int i = -3; i <= 3; i++)
        {
            int top = y + 41 + i * i;
            DrawRectangle(x + i * 4 - 1, top, 2, SkyHeight - top, wall);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            int pillar = x + side * 29;
            DrawRectangle(pillar - 6, y - 3, 12, SkyHeight - y + 3, shadow);
            DrawRectangle(pillar - 3, y, 6, SkyHeight - y, light.Town);
            DrawRectangle(pillar - 1, y, 2, SkyHeight - y, wall);
            for (int j = y + 24; j < SkyHeight; j += 11)
            {
                DrawRectangle(pillar - 5, j, 10, 3, wall);
                DrawRectangle(pillar - 5, j, 10, 1, light.Town);
            }
            // Remix shelves can meet the wings and look like a continuous ramp.
            if (remix) continue;
            for (int i = 0; i < 3; i++)
            {
                int near = x + side * 18, tip = x + side * (58 - 8 * i);
                int top = y - 23 + i * 10;
                DrawTriangle(new(near, top + 10), new(tip - side * 3, top + 2), new(near, top + 19), brass);
                DrawTriangle(new(near, top + 13), new(tip - side * 9, top + 5), new(near, top + 18), light.Town);
            }
        }

        if (!remix)
        {
            DrawCircle(x, y, 30, brass);
            DrawCircle(x, y, 29, light.Town);
            for (int i = 0; i < 32; i++)
                DrawRectanglePro(new(x, y, 4, 2), new(-25, 1), i * 11.25f, i % 4 == 0 ? brass : wall);
        }
        DrawCircle(x, y, 25, shadow);
        DrawCircle(x, y, 23, wall);
        DrawCircle(x, y, 21, light.Town);
        DrawCircle(x, y - 2, 20, wall);
        PaintLetter(x, y, shadow, wall, brass, glint);
    }

    private static void PaintLetter(int x, int y, Color shadow, Color wall, Color brass, Color glint)
    {
        DrawRectangle(x - 17, y - 10, 34, 23, shadow);
        DrawRectangle(x - 16, y - 9, 32, 20, brass);
        DrawTriangle(new(x - 16, y + 11), new(x + 16, y + 11), new(x, y - 3), wall);
        DrawTriangle(new(x - 14, y + 11), new(x + 14, y + 11), new(x, y), brass);
        DrawTriangle(new(x - 16, y - 9), new(x + 16, y - 9), new(x, y + 5), shadow);
        DrawTriangle(new(x - 16, y - 9), new(x + 16, y - 9), new(x, y + 2), glint);
        DrawCircle(x, y + 3, 4, shadow);
        DrawCircle(x, y + 3, 2, brass);
    }

    private static void Tower(int x, int y, Light light)
    {
        var wall = light.Town;
        var glint = ColorLerp(wall, light.Disc, 0.42f);
        var shade = ColorLerp(wall, light.Dock, 0.53f);
        DrawRectangle(x - 12, y + 12, 24, 154 - y, wall);
        DrawRectangle(x - 12, y + 14, 5, 144 - y, shade);
        DrawRectangle(x - 17, y + 25, 34, 4, wall);
        DrawRectangle(x - 15, y + 27, 30, 1, shade);
        DrawRectangle(x - 8, y, 16, 14, wall);
        DrawRectangle(x - 11, y, 22, 2, wall);
        DrawTriangle(new(x - 11, y), new(x + 11, y), new(x, y - 9), wall);
        DrawTriangle(new(x, y), new(x + 11, y), new(x, y - 9), shade);
        DrawRectangle(x - 10, y, 20, 1, light.Peaks);
        DrawRectangle(x - 1, y - 17, 2, 16, wall);
        DrawRectangle(x + 1, y - 16, 7, 3, wall);
        DrawRectangle(x + 6, y - 15, 6, 2, wall);
        for (int j = -5; j <= 5; j += 5)
        {
            DrawCircle(x + j, y + 5, 1.6f, glint);
            DrawRectangle(x + j - 1, y + 5, 2, 6, glint);
        }
        DrawTriangle(new(x - 16, y + 15), new(x + 16, y + 15), new(x, y + 6), wall);
        DrawTriangle(new(x, y + 15), new(x + 16, y + 15), new(x, y + 6), shade);
        DrawRectangle(x - 5, y + 17, 11, 7, glint);
        DrawLine(x - 5, y + 17, x, y + 21, wall);
        DrawLine(x + 5, y + 17, x, y + 21, wall);
        for (int i = -8; i <= 8; i += 4)
            DrawRectangle(x + i, y + 30, 2, 31, shade);
    }

    private static void PaintDocks(Light light, Random random, Color iron)
    {
        for (int x = -15; x < SkyWidth; x += 21)
        {
            int y = random.Next(134, 158);
            if (Math.Abs(x + 11 - SkyWidth / 2) < 48) y = 163;
            DrawRectangle(x, y, 22, SkyHeight - y, iron);
            DrawTriangle(new(x, y), new(x + 22, y), new(x + 22, y - 12), iron);
            for (int i = 0; i < 4; i++)
                DrawRectangle(x + 5 * i, y + 2, 2, 3, random.Next(4) == 0 ? light.Peaks : light.Town);
        }
        DrawRectangleGradientV(0, 150, SkyWidth, 75, Color.Blank, light.Dock);
    }

    private static void PaintWinches(Light light, Color iron)
    {
        for (int side = 0; side < 2; side++)
        {
            int x = side == 0 ? 80 : 320;
            DrawCircle(x, 174, 26, light.Dock);
            DrawCircle(x, 174, 22, iron);
            for (int i = 0; i < 4; i++)
                DrawRectanglePro(new(x, 174, 47, 3), new(23, 1), 45 * i + 15, light.Dock);
            DrawCircle(x, 174, 8, light.Dock);
            DrawCircle(x, 174, 4, light.Town);
            for (int a = 0; a < 24; a++)
                DrawRectanglePro(new(x, 174, 6, 3), new(-23, 1), 15 * a, light.Dock);
            for (int i = -1; i <= 1; i += 2)
            {
                int pillar = x + 28 * i;
                DrawRectangle(pillar - 3, 151, 6, 74, light.Dock);
                DrawTriangle(new(pillar, 181), new(pillar, 152), new(pillar + 29 * i, 152), light.Dock);
                DrawRectangle(pillar - 5, 153, 10, 4, iron);
                DrawRectangle(pillar - 5, 193, 10, 4, iron);
            }
            int shaft = side == 0 ? 121 : 279;
            for (int i = -1; i <= 1; i += 2)
            {
                int x0 = shaft + 17 * i;
                DrawRectangle(x0 - 3, 160, 6, 65, light.Dock);
                DrawRectangle(x0, 160, 1, 65, light.Town);
                for (int y = 166; y < 225; y += 7) DrawRectangle(x0 - 2, y, 4, 2, iron);
            }
        }
    }

    private static void PaintAirship()
    {
        var keel = new Color(47, 39, 76);
        var gas = new Color(94, 67, 108);
        var silk = new Color(158, 103, 127);
        var sun = new Color(203, 143, 138);
        DrawTriangle(new(4, 4), new(9, 20), new(29, 19), keel);
        DrawTriangle(new(3, 31), new(29, 18), new(11, 17), keel);
        DrawRectangle(0, 16, 20, 4, keel);
        DrawRectangle(4, 7, 10, 2, silk);
        DrawRectangle(3, 10, 15, 1, silk);
        DrawRectangle(2, 14, 2, 8, keel);
        for (int x = 10; x < 90; x++)
        {
            float u = (x - 50f) / 40f;
            int h = (int)(MathF.Sqrt(1 - u * u) * (15 + 3 * u));
            if (h < 1) continue;
            int top = 17 - h;
            DrawRectangle(x, top, 1, h * 2, keel);
            DrawRectangle(x, top + 1, 1, h * 3 / 2, gas);
            DrawRectangle(x, top + 1, 1, h * 2 / 3, silk);
            DrawRectangle(x, top, 1, 2, sun);
            if (x % 13 == 3) DrawRectangle(x, top + 1, 1, h * 2 - 2, ColorLerp(gas, keel, 0.32f));
        }
        DrawRectangle(22, 15, 65, 4, keel);
        DrawRectangle(27, 14, 60, 1, sun);
        for (int i = 24; i < 84; i += 6)
            DrawTriangle(new(i, 18), new(i + 4, 15), new(i + 2, 18), silk);
        DrawRectangle(44, 9, 20, 14, keel);
        DrawRectangle(45, 10, 18, 12, sun);
        DrawTriangle(new(45, 10), new(54, 19), new(63, 10), gas);
        DrawTriangle(new(45, 10), new(54, 16), new(63, 10), sun);
        DrawLine(45, 21, 51, 16, gas);
        DrawLine(62, 21, 56, 16, gas);
        DrawLine(30, 28, 39, 38, keel);
        DrawLine(69, 26, 63, 37, keel);
        DrawRectangle(40, 29, 2, 9, keel);
        DrawRectangle(53, 30, 2, 9, keel);
        DrawRectangle(34, 36, 32, 4, keel);
        DrawRectangle(41, 38, 21, 5, keel);
        DrawRectangle(58, 34, 9, 5, keel);
        for (int x = 45; x < 64; x += 4) DrawRectangle(x, 37, 2, 2, silk);
    }

    private static void PaintHoists()
    {
        var iron = new Color(26, 29, 61);
        var rivet = new Color(89, 92, 128);
        DrawRectangleGradientV(100, 0, 40, 40, new Color(25, 22, 58, 214), new Color(25, 22, 58, 95));
        for (int x = 100; x <= 136; x += 36)
        {
            DrawRectangle(x, 0, 4, 40, iron);
            DrawRectangle(x + 1, 0, 1, 40, rivet);
            for (int y = 10; y < 40; y += 6) DrawRectangle(x, y, 4, 2, new Color(53, 53, 88));
            int wheel = x == 100 ? 104 : 136;
            DrawCircle(wheel, 36, 4, iron);
            DrawCircle(wheel, 36, 2, rivet);
        }
    }

    private void DrawDistrict(float clock)
    {
        int page = arena.Seed == 0 ? 0 : 2 - arena.Seed % 2;
        DrawTexturePro(map.Texture, Source(page * SkyWidth, SkyTop, SkyWidth, SkyHeight),
            new(0, 0, ScreenSize.Width, ScreenSize.Height), Vector2.Zero, 0, Color.White);
        bool west = page == 1;
        int offset = 344 + (int)MathF.Round(MathF.Sin(clock * 0.21f) * 20);
        int x = west ? ScreenSize.Width - offset - 180 : offset;
        int y = 197 + (int)MathF.Round(MathF.Sin(clock * 0.84f) * 6);
        var ship = Source(3 * SkyWidth, SkyTop, 90, 44);
        if (west) ship.Width = -ship.Width;
        var tint = page switch { 1 => new Color(143, 226, 238), 2 => new Color(204, 210, 255), _ => Color.White };
        DrawTexturePro(map.Texture, ship, new(x, y, 180, 88), Vector2.Zero, 0, Fade(tint, 0.43f));
        foreach (var ledge in Landing.All)
        {
            if (ledge.Y >= Passage.Runway.Offset) continue;
            var lift = Source(3 * SkyWidth + 100, SkyTop, 40, 40);
            DrawTexturePro(map.Texture, lift, new(ledge.X, 0, ledge.Width, ledge.Y), Vector2.Zero, 0, Color.White);
        }
    }
}
