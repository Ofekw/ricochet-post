using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed partial class StageView
{
    private static Texture2D StoneRelief(Arena arena)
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

            bool Solid(int x, int y) => x >= 0 && x < w && y < h && GetImageColor(stencil, x, y).A != 0;
            int cell = TerrainGrid.Cell;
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
                    if (depth == 0) slope = Solid(x - run, y + rise) && Solid(x + run, y + rise);
                    if (y % cell < Lip && Solid(x, y + Lip))
                        ImageDrawPixel(ref paint, x, h + TrimHeight + y / cell * Lip + y % cell, PaperEdge);
                    Color shade;
                    if (slope && depth < Lip) shade = PaperEdge;
                    else if (!Solid(x, y + 4)) shade = Ink;
                    else if (slope && depth < 9) shade = Brick;
                    else if (slope && depth < 16) shade = new Color(134, 65, 60);
                    else if (!Solid(x - 3, y) || !Solid(x + 3, y)) shade = Ink;
                    else shade = Stone(x, y);
                    ImageDrawPixel(ref paint, x, y, shade);
                    depth++;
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

    private static Color Stone(int x, int y)
    {
        int row = y / 24;
        int block = x / 3 + row * 11;
        int cut = block % 19;
        int lift = (block / 19 * 11 + row * 17) % 23;
        if (y % 24 > 20 || cut == 0) return new Color(19, 17, 38, 227);
        if (y % 24 < 3 || cut == 1) return new Color(75 + lift, 48 + lift, 68 + lift, 200);
        return new Color(38 + lift, 26 + lift, 50 + lift, 220);
    }
}
