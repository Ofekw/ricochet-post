using Raylib_cs;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal static class OriginalSprites
{
    // The two couriers share footfalls. On the same beat a wing lifts or a spring opens.
    private readonly record struct Key(int Lean, int Dip, int Lift);

    public static Animation Courier(int set, PoseRow pose)
    {
        Animation Loop(int fps, params ReadOnlySpan<Key> keys)
        {
            var frames = new SpriteFrame[keys.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                // The bottom edge is 16 pixels below the pivot: 22 px at the arena's 1.38 scale.
                var cel = pose == Pose.Stand ? new Cel(44, 47, 31) : new Cel(pose == Pose.Glide ? 72 : 58, 52, 36);
                Feet(cel, pose, i, keys[i], set == 85);
                switch (set)
                {
                    case 54: Kite(cel, pose, i, keys[i]); break;
                    case 85: Stamp(cel, pose, i, keys[i]); break;
                    default: throw new ArgumentOutOfRangeException(nameof(set), set, "Unknown courier set.");
                }
                frames[i] = cel.Finish();
            }
            return new(frames, fps);
        }

        return pose.Id switch
        {
            nameof(Pose.Stand) => Loop(6,
                new(0, 0, 0), new(0, 0, 1), new(0, 1, 1), new(0, 1, 0), new(0, 1, -1), new(0, 0, -1),
                new(0, -1, 0), new(1, -1, 1), new(1, -1, 2), new(1, 0, 1), new(0, 1, -2), new(-1, 0, -1)),
            nameof(Pose.Run) => Loop(11,
                new(3, 0, 1), new(3, 2, -2), new(3, 0, -1), new(4, -1, 0),
                new(3, 0, 2), new(3, 2, -1), new(3, 0, -2), new(4, -1, 1)),
            nameof(Pose.Rise) => Loop(7, new(1, -2, 1), new(1, -3, 3), new(1, -3, 2), new(1, -2, 0)),
            nameof(Pose.Fall) => Loop(8, new(-1, -1, 4), new(0, 0, 6), new(0, 1, 5), new(-1, 0, 3)),
            nameof(Pose.Fire) => Loop(12, new(-2, 1, 0), new(-3, 2, -2), new(-1, 1, -1)),
            nameof(Pose.AirFire) => Loop(12, new(-2, -1, 2), new(-3, 0, -1), new(-1, -2, 0)),
            nameof(Pose.Glide) => Loop(5,
                new(3, 0, 1), new(3, -1, 3), new(3, -1, 4), new(3, 0, 2), new(3, 1, -1), new(3, 1, -2)),
            nameof(Pose.Tuck) => Loop(6,
                new(0, 1, -4), new(-2, 2, -5), new(-1, 0, 1), new(1, -2, 7), new(2, -1, 4), new(1, 0, -1)),
            nameof(Pose.Hurt) => Loop(9, new(-5, 1, 3), new(-4, 2, -2), new(-3, 1, 1)),
            _ => throw new ArgumentOutOfRangeException(nameof(pose), pose.Id, "Unknown courier pose.")
        };
    }

    private static void Feet(Cel c, PoseRow pose, int i, Key key, bool stamp)
    {
        if (stamp && pose == Pose.Tuck) return;

        (int x, int y) Step(int t) => t switch
        {
            0 => (11, 0), 1 => (5, 0), 2 => (-4, 0), 3 => (-10, -1),
            4 => (-13, -5), 5 => (-6, -7), 6 => (3, -5), _ => (9, -3)
        };

        void Foot(bool near, int x, int y)
        {
            int hip = key.Lean / 2 + (near ? -4 : 2);
            c.Stroke(hip, key.Dip + 3, x - 2, y + 10, 4, 3, near ? 'u' : 'v');
            if (stamp)
            {
                c.Print(x - 6, y + 9,
                    ".sssssssss..", "rrrrrrrrrro.", "roooooyyyyyo", "vvvvvvvvvvvv",
                    "ummmmmmmmmmb", ".vvvvvvvvvv.");
            }
            else
            {
                c.Print(x - 4, y + 8,
                    ".uuuuu....", ".wwwww....", ".bbbbb....", "ssrrorrr..",
                    "srrroooyyy", "srrroooooo", ".vvvvvvvv.");
            }
        }

        if (pose == Pose.Run)
        {
            var far = Step(i);
            var near = Step((i + 4) % 8);
            Foot(false, far.x, far.y);
            Foot(true, near.x, near.y);
            return;
        }
        (int front, int up, int back, int kick) = pose.Id switch
        {
            nameof(Pose.Rise) => (11, -4, -9, -1),
            nameof(Pose.Fall) => (11, -1, -10, -3),
            nameof(Pose.Glide) => (1, -1, -11, -4),
            nameof(Pose.Tuck) => (9, -5, -8, -6),
            nameof(Pose.AirFire) => (10, -4, -10, -1),
            nameof(Pose.Fire) or nameof(Pose.Hurt) => (9, 0, -9, 0),
            _ => (stamp ? 7 : 5, 0, stamp ? -7 : -6, 0)
        };
        Foot(false, front, up);
        Foot(true, back, kick);
    }

    private static void Kite(Cel c, PoseRow pose, int i, Key key)
    {
        var (x, y, lift) = key;
        bool glide = pose == Pose.Glide;
        bool tucked = pose == Pose.Tuck;
        bool firing = pose == Pose.Fire || pose == Pose.AirFire;
        (int tail, int peak) = pose.Id switch
        {
            nameof(Pose.Glide) => (-33, -7 - 2 * lift),
            nameof(Pose.Fall) => (-21, -10 - lift),
            nameof(Pose.Rise) => (-18, 5 + lift),
            nameof(Pose.Run) => (-24, -5 - lift),
            nameof(Pose.Tuck) => (-13, -5 - lift),
            nameof(Pose.Hurt) => (-22, 1 - lift),
            _ => (-19, -8 - 2 * lift)
        };

        // A second plane of paper fans out behind the near wing in flight.
        if (glide) Wing(c, x, y - 10, -30, -29 - lift, 12);
        if (pose == Pose.Fall) Wing(c, x, y - 10, -24, -19 - lift, 9);
        c.Print(x - 8, y - 5,
            "...vvvvvvvvvvvv...", "..uuuuuuuuuuuuuv..", ".ubbwwwwwwwwwwwbu.", ".ubbbwwwwwwwwwbbu.",
            ".uwbbbwwwwwwwbbwu.", ".uwwbbbwwwwwbbwwu.", ".uwwwbbbwwwbbwwwu.", ".uwwwwbbrroowwwwu.",
            ".ubwwwbrrooyrwwbu.", ".ubbbbbrrrrrsbbbu.", ".ummmmmmsrssmmmmu.", "..uuuuuuuuuuuuuu..",
            "...vvvvvvvvvvvv...");
        c.Print(x - 9, y - 17,
            "...bbbbbbbbbbbbbb...", ".bmmmmmmmmmmmmmmmmb.", "bmuuvvvvvvvvvvvvvvmb",
            "bmuvv#############vb", "bmuv##############vb", "bmuv##############vb",
            "bmuv##############vu", "bmuv##############vu", ".buv#############vu.",
            ".mmuv###########vu..", "..bmmuvvvvvvvvvuu...", "....bmmmmmmmmmb.....");

        // The nose, center crease and two airmail flashes all taper into the same paper point.
        // Stand doubles as the life portrait; keep its point clear of the count.
        int tip = x + (pose == Pose.Stand ? 14 : glide ? 20 : 18);
        int top = y - (tucked ? 20 : 25);
        int start = x - (glide ? 19 : 16);
        for (int u = start; u <= tip; u++)
        {
            int span = tip - start, d = u - start;
            int edge = top + (y - 12 - top) * d / span;
            int fold = y - 18 + 6 * d / span;
            int hem = y - 16 + 4 * d / span;
            int stripe = d - (edge - top) / 2;
            c.Bar(u, edge, 1, fold - edge + 1, stripe is 4 or 5 ? 'r' : stripe is 8 or 9 ? 'u' : 'w');
            c.Bar(u, fold + 1, 1, hem - fold, 'b');
            if (d < 7) c.Bar(u, hem + 1, 1, 6 - d, 'm');
        }
        Eyes(c, x - 3, y - 13, pose, i, 'y');
        c.Print(x - 8, y - 7,
            "ssrrrrrrrrrrroor.", "sroooorrrrrrrrs..", ".ssrrrrrrrrrss...", "...sssssssss.....");
        Wing(c, x - 5, y - 5, tail, peak, tucked ? 6 : 10);
        c.Print(x - 8, y - 4, ".ooo.", "ryyro", "rorrs", ".sss.");
        if (firing) Grip(c, x + 6, i);
    }

    private static void Wing(Cel c, int root, int y, int tip, int height, int depth)
    {
        int span = root - tip;
        for (int d = 0; d <= span; d++)
        {
            int edge = height + (y - height) * d / span;
            int fold = Math.Min(depth, depth * 2 * d / span);
            c.Bar(tip + d, edge, 1, fold + 1, 'u');
            c.Bar(tip + d, edge, 1, 2 * fold / 3 + 1, 'm');
            c.Bar(tip + d, edge, 1, fold / 2 + 1, d * 5 / span == 2 ? 'r' : 'w');
        }
    }

    private static void Stamp(Cel c, PoseRow pose, int i, Key key)
    {
        var (x, y, lift) = key;
        bool tuck = pose == Pose.Tuck;
        int handle = x - 2 + (pose == Pose.Hurt ? -5 : pose == Pose.Run ? -3 : lift / 2);
        int cap = y - 25 - lift;
        c.Stroke(handle - 3, cap + 7, x - 4, y - 7, 6, 2, 'v');
        for (int turn = 0; turn < 3; turn++)
        {
            int high = cap + 8 + (y - 17 - cap) * turn / 3;
            int mid = handle + (x - handle) * turn / 3;
            c.Stroke(mid - 6, high + 3, mid + 4, high, 3, 2, 'o');
            c.Stroke(mid - 6, high + 3, mid + 4, high, 2, 1, 'y');
        }
        c.Print(handle - 10, cap,
            ".....oooooooooo.....", "...oyyyyyyooooorr...", "..oywwwyoorrrrrrrr..",
            ".oowwyorrrrrrrrrrrs.", "orrrrrrrrrrrrrrrrrrs", "orrrrrrrrrrrrrrsssss",
            "srrrsssssssssssssssv", ".ssssssssssssssssvv.", "...vvvvvvvvvvvvvv...");
        c.Print(x - 14, y - 9,
            "...ooooooooooooooooooooooo..", ".oooooyyyyyyyyyyyyyyyyyyyoo.", "srrroorrrrrrrrrrrrrrrrrrrrro",
            "srrrorpppppppppppppppppppprr", "ssrrsrpwwwwwwwwwwwwwwwwwwprr",
            "ssrrsrpwwwwwwwwwwwwwwwwwwprr", "srrrsrpwwwwwwwwwwwwwwwwwwprr",
            "srrrsrpwwwwwwwwwwwwwwwwwwprr", "ssrrsrpwwwwwwwwwwwwwwwwwwprr",
            "ssrrsrpwwwwwwwwwwwwwwwwwwprr", "srrrsrpwwwwwwwwwwwwwwwwwwprr",
            "srrrsrpwwwwwwwwwwwwwwwwwwprr", "ssrrsrpppppppppppppppppppprr",
            "ssrrsrrrrrrrrrrrrrrrrrrrrrrs", "vssssssssssssssssssssssssssv",
            ".vvvvvvvvvvvvvvvvvvvvvvvvvv.");
        Eyes(c, x - 3, y - 5, pose, i, '#');
        c.Bar(x - 6, y + 1, 3, 2, 'o');
        c.Bar(x + 7, y + 1, 3, 2, 'o');
        if (pose == Pose.Fall) c.Print(x + 1, y, ".##.", "####", ".##.");
        else if (tuck) c.Print(x, y, "######", ".####.", "..rr..");
        else if (pose != Pose.Hurt) c.Print(x + 1, y + 1, "#..#", ".##.");
        c.Print(x - 16, y + 6,
            ".oooooooooooooooooooooooooooooo.", "oyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyo",
            "ssssssssssssssssssssssssssssssss", ".##############################.");
        if (tuck)
            c.Print(x - 14, y + 10, "ummmmmmmmmmmmmmmmmmmmmmmmmmu", ".vvvvvvvvvvvvvvvvvvvvvvvvvv.");
        if (pose == Pose.Fire || pose == Pose.AirFire) Grip(c, x + 12, i);
    }

    private static void Eyes(Cel c, int x, int y, PoseRow pose, int i, char ink)
    {
        for (int side = 0; side <= 1; side++)
        {
            int at = x + side * 8;
            if (pose == Pose.Hurt)
            {
                int d = side == 0 ? 2 : -2;
                c.Stroke(at, y, at + d, y + 2, 2, 2, ink);
                c.Stroke(at + d, y + 2, at, y + 4, 2, 2, ink);
            }
            else if (pose == Pose.Tuck || pose == Pose.Stand && i == 8 && side == 0)
            {
                c.Bar(at - 1, y + 2, 5, 2, ink);
                c.Bar(at, y + 1, 3, 2, ink);
                c.Bar(at, y + 3, 3, 1, ink == 'y' ? '#' : 'w');
            }
            else if (pose == Pose.Stand && i == (ink == 'y' ? 5 : 9))
                c.Bar(at - 1, y + 3, 5, 2, ink);
            else if (pose == Pose.Fire || pose == Pose.AirFire || pose == Pose.Run)
                c.Stroke(at - 1, y + side * 2, at + 2, y + 2 - side * 2, 2, 3, ink);
            else
            {
                c.Bar(at, y, 3, 5, ink);
                c.Bar(at, y, 2, 1, ink == 'y' ? 'w' : 'b');
            }
        }
    }

    private static void Grip(Cel c, int root, int frame)
    {
        // A round seal leaves the actual firing direction to the aim stroke and muzzle flash.
        int center = frame == 1 ? 14 : 17;
        c.Stroke(root, -3, center - 3, -6, 4, 6, 'v');
        c.Stroke(root, -3, center - 3, -6, 4, 3, 'm');
        c.Print(center - 6, -10,
            "....yyyy....", "..oywwwyyo..", ".oyworrroyo.", ".yyorrsrroo.",
            "oyorssssssro", "ooors##ssrro", "ooors##ssrro", "ororssssssro",
            ".sorrrrrros.", ".ssooooooss.", "..ssssssss..", "....vvvv....");
    }

    public static Animation Icon(ArtRow art)
    {
        var frames = new SpriteFrame[4];
        for (int i = 0; i < frames.Length; i++)
        {
            var c = art == Art.Bubble ? new Cel(12, 12, 6) : new Cel(24, 20, 10);
            switch (art.Id)
            {
                case nameof(Art.Bolt):
                    int tail = i % 2 == 0 ? 9 + i / 2 : 7 + i / 2;
                    c.Bar(-tail, -2, tail, 4, 'o');
                    c.Bar(-tail + 1, -2, tail - 1, 3, 'y');
                    c.Bar(-tail + 3, -1, tail - 3, 1, 'w');
                    c.Print(-5, -5, "www", ".bwwww", "..bwwwwww", "...bwwwwwwww", "....bwwwwwwwwww",
                        "....bbyyyyyyyyy", "...bbooooooo", "..bbboooo", ".bbboo", "bbb");
                    break;
                case nameof(Art.Ball):
                    c.Print(-7, -7, "....yyyyyy....", "..yywwyyyooo..", ".oywwyyyyoooo.", ".oywyyyyyooor.",
                        "oyyyyyyyyooorr", "oyyyyyyoooorrr", "oyyyoooooorrss", "oyooooooorrsss",
                        "rooooooorrssss", "rrooooorrsssss", ".rroorrrsssss.", ".rrrrrssssssv.", "..ssssssssvv..", "....vvvvvv....");
                    if (i == 3) c.Bar(-1, -7, 2, 14, 'v');
                    else c.Stroke(-5, 4 * i - 5, 3, 3 - 4 * i, 3, 2, 'v');
                    break;
                case nameof(Art.Ammo):
                    c.Print(-7, i == 2 ? -9 : -7 - i % 2, "wwwwwwwwwwwww", "bbwwwwwwwwwbb",
                        "wwbbwwwwwbbww", "wwwwbbrbbwwww", "wwwwwrrrwwwww", "bbbbbbbbbbbbb");
                    c.Print(-9, -3, "oyyyyyyyyyyyyyyyyo", "owooorroooouuuoooy", "ooooorroooouuuoooo",
                        "vvvvvvvvvvvvvvvvvv", "umummmmmmmmmmmmumu", "umubbbbbbbbbbbbubu",
                        "umummmyyyyyymmmumu", "umuuuuyyyyyyuuuumu", "umuuuurooooruuuumu",
                        "uuuuuuuuuuuuuuuuuu", ".vvvvvvvvvvvvvvvv.");
                    c.Bar(i - 3, 3, 2, 1, 'w');
                    break;
                case nameof(Art.Bubble):
                    c.Print(-4, -4, "..bccc..", ".bc...c.", "bc.....a", "b......a",
                        "a......a", "aa....ac", ".aaaaac.", "..accb..");
                    c.Bar(i - 4, i < 2 ? -2 : -4, 2, 2, 'w');
                    break;
                case nameof(Art.Water):
                    int rise = i == 3 ? 1 : i;
                    c.Print(i - 5, -6 - rise, "...w..", "..ww..", ".bwwc.", "bcwcca", "bcccca", ".baaa.");
                    c.Print(-9, -4, "w...............w.", "bc.............cw.", ".ccw.........wwc..",
                        ".accww.....wwcca..", "..accwwwwwwccca...", ".aabbccccccccaa...", "aabbbbaaaaaaaaccc.",
                        "ccccbbbbbbaacccccc", ".aacccccccccccaa..", "...aabbbbbaaa.....");
                    c.Bar(-9 + rise, -7 + rise, 2, 2, 'b');
                    c.Bar(6 + rise, -5 - rise, 2, 2, 'w');
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(art), art.Id, "Unknown courier art.");
            }
            frames[i] = c.Finish();
        }
        return new(frames, 8);
    }

    private sealed class Cel(int width, int height, int pivot)
    {
        private readonly char[] ink = new char[width * height];

        public void Bar(int x, int y, int w, int h, char color)
        {
            x += width / 2;
            y += pivot;
            if (x < 1 || y < 1 || x + w >= width || y + h >= height)
                throw new InvalidOperationException("Courier art must leave a pixel for the outline.");
            for (int row = y; row < y + h; row++)
                ink.AsSpan(row * width + x, w).Fill(color);
        }

        public void Stroke(int x, int y, int endX, int endY, int w, int h, char color)
        {
            int steps = Math.Max(1, Math.Max(Math.Abs(x - endX), Math.Abs(y - endY)));
            for (int i = 0; i <= steps; i++)
                Bar(x + (endX - x) * i / steps, y + (endY - y) * i / steps, w, h, color);
        }

        public void Print(int x, int y, params ReadOnlySpan<string> rows)
        {
            foreach (var row in rows)
            {
                for (int i = 0; i < row.Length; i++)
                    if (row[i] != '.') Bar(x + i, y, 1, 1, row[i]);
                y++;
            }
        }

        public SpriteFrame Finish()
        {
            var pixels = new Color[ink.Length];
            // Ink only the outside of the assembled pieces. The renderer adds the seat rim.
            for (int i = 0; i < ink.Length; i++)
            {
                if (ink[i] == 0) continue;
                pixels[i] = Paint(ink[i]);
                void Edge(int index)
                {
                    if (ink[index] == 0) pixels[index] = Paint('#');
                }
                Edge(i - 1);
                Edge(i + 1);
                Edge(i - width);
                Edge(i + width);
            }
            return new(width, height, -width / 2, -pivot, pixels);
        }

        private static Color Paint(char code) => code switch
        {
            '#' => new(18, 15, 45),
            'v' => new(52, 34, 85),
            'u' => new(50, 64, 143),
            'm' => new(84, 133, 223),
            'b' => new(157, 211, 255),
            'w' => new(255, 255, 246),
            'p' => new(255, 224, 170),
            'y' => new(255, 211, 54),
            'o' => new(255, 132, 38),
            'r' => new(246, 63, 46),
            's' => new(161, 26, 57),
            'a' => new(19, 143, 174),
            'c' => new(70, 240, 211),
            _ => throw new ArgumentOutOfRangeException(nameof(code))
        };
    }
}
