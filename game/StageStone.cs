using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed partial class StageView
{
#if !BROWSER
    private Texture2D StoneRelief()
    {
        int w = ScreenSize.Width, h = ScreenSize.Height;
        var stencil = GenImageColor(w, h, Color.Blank);
        var paint = GenImageColor(w, h + TrimHeight + Lip * TerrainGrid.Rows, Color.Blank);
        try
        {
            // A map cell can be all air. Only solid PMS triangles, never a prop
            // or a whole cell, get a walkable rim when a shot opens a new ledge.
            foreach (var t in arena.Terrain)
                if (t.Solid)
                    ImageDrawTriangle(ref stencil, World(t.A.Position), World(t.B.Position), World(t.C.Position), Color.White);

            bool Solid(int x, int y) => x >= 0 && x < w && y >= 0 && y < h && GetImageColor(stencil, x, y).A != 0;
            int cell = TerrainGrid.Cell;
            // A sliver of daylight under a permanent landing is not a second route.
            bool UnderSteel(int x, int y)
            {
                foreach (var ledge in Landing.All)
                {
                    int below = y - ledge.Y;
                    if (below >= 0 && below < cell + 2 * Motion.Arena.Radius && x >= ledge.X && x < ledge.X + ledge.Width)
                        return true;
                }
                return false;
            }

            // Sample far enough apart that one raster step cannot turn a wall into stairs.
            const int run = 10;
            float normal = Motion.Arena.GroundSlope;
            int rise = (int)(run * MathF.Sqrt(1 - normal * normal) / normal);
            for (int x = 0; x < w; x++)
            {
                int depth = h;
                bool slope = false;
                for (int y = 0; y < h; y++)
                {
                    if (!Solid(x, y))
                    {
                        depth = 0;
                        continue;
                    }
                    if (depth == 0)
                        slope = !Solid(x, y - Lip) && !UnderSteel(x, y)
                            && Solid(x - run, y + rise) && Solid(x + run, y + rise);
                    // Stretch each complete band of a cut face, never a sliver at the underside.
                    int inset = y % cell;
                    const int band = FacingDepth / Lip;
                    bool bottom = !Solid(x, y + 4);
                    if (!bottom && inset < FacingDepth && inset % band == band - 1 &&
                        depth > inset && !UnderSteel(x, y - inset))
                        ImageDrawPixel(ref paint, x, h + TrimHeight + y / cell * Lip + inset / band, Facing(inset));
                    Color shade;
                    if (slope && depth < FacingDepth && (!bottom || depth < Lip)) shade = Facing(depth);
                    else if (bottom) shade = Ink;
                    else if (!Solid(x - 3, y) || !Solid(x + 3, y)) shade = Ink;
                    else shade = Stone(x, y);
                    ImageDrawPixel(ref paint, x, y, shade);
                    hasStone[y / cell * TerrainGrid.Columns + x / cell] = true;
                    depth++;
                }
            }
            // Steel is permanent. Its slots in the cut strip can instead mute the
            // flanges beneath rock without hiding the rivets in between.
            foreach (var ledge in Landing.All)
            {
                int y = h + TrimHeight + ledge.Y / cell * Lip;
                for (int x = ledge.X; x < ledge.X + ledge.Width; x++)
                {
                    // A shallow slope can cover the flange between raster samples.
                    if (!Solid(x, (ledge.Y + h - 1) % h) && !Occupied(arena, x, ledge.Y - 1)) continue;
                    ImageDrawPixel(ref paint, x, y, Ink);
                    ImageDrawPixel(ref paint, x, y + 1, Fade(Ink, 0.26f));
                    ImageDrawPixel(ref paint, x, y + 2, Fade(Ink, 0.66f));
                }
            }
            ImageAlphaPremultiply(ref paint);
            var texture = LoadTextureFromImage(paint);
            if (!IsTextureValid(texture)) throw new InvalidOperationException("Cannot draw the arena stonework.");
            return texture;
        }
        finally
        {
            UnloadImage(paint);
            UnloadImage(stencil);
        }
    }
#endif

    private const int FacingDepth = 16;
    private static Color Facing(int depth) => depth < Lip ? PaperEdge : depth < 9 ? Brick : new Color(134, 65, 60);

    private static bool Occupied(Arena arena, int x, int y) =>
        arena.Contact(Arena.Origin + new Vector2(x + 0.5f, y + 0.5f), 0.5f, false, out _);

    private bool FitsCut(int x, int y, int width)
    {
        float radius = Motion.Arena.Radius;
        if (width >= 2 * radius) return true;

        // A step is usable from either open side. Check for pinching walls at body height.
        int body = y - Math.Min(TerrainGrid.Cell, (int)MathF.Ceiling(radius));
        return !Occupied(arena, x - 1, body) || !Occupied(arena, x + width, body);
    }

    private static Color Stone(int x, int y)
    {
        int row = y / 24;
        int block = x / 3 + row * 11;
        int u = block % 19, v = y % 24 / 3;
        int mark = (block / 19 * 11 + row * 17) % 23;
        if (v == 7 || u == 0 || (v == 0 && (u == 1 || u == 18))) return new Color(19, 17, 38, 232);
        if (v == 6 || u == 18) return new Color(29, 23, 47, 224);
        if (u == 1 || v == 0)
            return new Color(70 + mark, 47 + mark, 72 + mark, 210);
        if (v == 1 && u > 2 && u < mark / 2 + 4) return new Color(62, 47, 70, 208);
        int lift = mark + (u + 2 * v < 14 ? 6 : 0);
        return new Color(37 + lift, 26 + lift, 51 + lift, 221);
    }
}
