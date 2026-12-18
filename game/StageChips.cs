using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace RicochetPost;

internal sealed partial class StageView
{
    private readonly record struct Chip(int Edge, int Row, int Side, int Kick, Tile Material, float Born);

    private readonly bool[] hasStone = new bool[TerrainGrid.Columns * TerrainGrid.Rows];
    private readonly Tile[] previousTiles = new Tile[TerrainGrid.Columns * TerrainGrid.Rows];
    private readonly Chip[] chips = new Chip[8];
    private int nextChip;
    private TerrainGrid? trackedGround;
    private float lastMapClock;

    private const int StoneChip = 256, DeckChip = 280, ParcelChip = 304;
    private static int ChipTop => ScreenSize.Height + 4 * Course;

    private static void PaintChips()
    {
        // Torn corners in the unused strip beside the gate chevrons.
        int y = ChipTop;
        void Corner(int x, Color face, Color fold)
        {
            DrawRectangle(x + 6, y, 14, 4, Ink);
            DrawRectangle(x, y + 4, 22, 6, Ink);
            DrawRectangle(x + 4, y + 10, 16, 4, Ink);
            DrawRectangle(x + 10, y + 14, 6, 4, Ink);
            DrawRectangle(x + 2, y + 6, 18, 2, face);
            DrawRectangle(x + 6, y + 8, 12, 4, face);
            DrawRectangle(x + 10, y + 12, 6, 2, face);
            DrawRectangle(x + 12, y + 14, 2, 2, face);
            DrawRectangle(x + 8, y + 2, 10, 2, fold);
            DrawRectangle(x + 4, y + 4, 14, 2, fold);
        }
        Corner(StoneChip, new Color(78, 57, 92), new Color(170, 132, 147));
        Corner(DeckChip, new Color(244, 129, 80), PaperEdge);
        Corner(ParcelChip, Brick, Cord);
        for (int j = 0; j < 4; j++)
            DrawRectangle(DeckChip + 12 - 2 * j, y + 4 + 2 * j, 5, 2, new Color(76, 40, 57));
        DrawRectangle(ParcelChip + 10, y + 2, 4, 10, PaperEdge);
    }

    private bool Breakable(Tile tile, int index) =>
        tile is Tile.Brick or Tile.Deck || (tile == Tile.Map && hasStone[index]);

    private static int RunwayKick(TerrainGrid ground, int x, int row, int bank, Tile material)
    {
        if (row == 0 || row + 1 == TerrainGrid.Rows || ground[bank, row] != material ||
            ground[x, row - 1] != Tile.Open || ground[x, row + 1] != Tile.Open) return 0;
        if (material == Tile.Deck)
            return ground[bank, row - 1] == Tile.Open && ground[bank, row + 1] == Tile.Brick ? -1 : 0;
        if (material != Tile.Brick || ground[bank, row + 1] != Tile.Open) return 0;

        // Kick out the underside only if this cut opens all the way through
        // a brick-backed runway. An isolated shelf keeps its small chips.
        while (row > 0 && ground[bank, row] == Tile.Brick)
        {
            row--;
            if (ground[x, row] != Tile.Open) return 0;
        }
        return ground[bank, row] == Tile.Deck ? 1 : 0;
    }

    private void DrawChips(float clock)
    {
        // A steel impact can also report Chip. Only throw from a lost solid
        // cell against a surviving bank, never from the middle of the hole.
        var ground = arena.Ground;
        bool reset = trackedGround != ground || clock <= lastMapClock;
        trackedGround = ground;
        lastMapClock = clock;
        int columns = TerrainGrid.Columns;
        for (int row = 0; row < TerrainGrid.Rows; row++)
        for (int x = 0; x < columns; x++)
        {
            int id = row * columns + x;
            var old = previousTiles[id];
            var tile = ground[x, row];
            if (tile == old) continue;
            previousTiles[id] = tile;
            // Digging only removes tiles. A new solid means the map was restored.
            if (tile != Tile.Open) reset = true;
            if (reset || !Breakable(old, id)) continue;
            void ThrowChip(int edge, int side)
            {
                int kick = RunwayKick(ground, x, row, x + side, old);
                chips[nextChip] = new(edge, row, side, kick, old, clock);
                nextChip = (nextChip + 1) % chips.Length;
            }
            if (x > 0 && Breakable(ground[x - 1, row], id - 1)) ThrowChip(x, -1);
            if (x + 1 < columns && Breakable(ground[x + 1, row], id + 1)) ThrowChip(x + 1, 1);
        }
        if (reset)
        {
            Array.Clear(chips);
            return;
        }

        foreach (var chip in chips)
        {
            float t = (clock - chip.Born) / (chip.Kick == 0 ? ScreenSize.Trail : ScreenSize.Flash);
            if (chip.Side == 0 || t >= 1) continue;
            int variant = (chip.Edge + 3 * chip.Row) % 7;
            float spread, drop, scale;
            float fade = t * t;
            if (chip.Kick == 0)
            {
                float lift = chip.Row % 2 == 0 ? 134 + variant * 6 : -18 - variant * 5;
                spread = 16 + t * (82 + variant * 7);
                drop = t * (93 * t - lift);
                scale = 1.12f - 0.28f * t;
            }
            else
            {
                // Start a half diagonal outside the cut, even at full size.
                spread = 30 + t * (72 + variant * 3);
                drop = chip.Kick < 0
                    ? -16 - t * (120 + variant * 4 - 88 * t)
                    : 18 + t * (50 + variant * 3 + 30 * t);
                scale = 2.1f - 0.8f * t * t;
                fade *= fade;
            }
            float x = chip.Edge * TerrainGrid.Cell + chip.Side * spread;
            float y = (chip.Row + 0.5f) * TerrainGrid.Cell + drop;
            float angle = chip.Side * (24 + variant * 19 + 250 * t);
            int u = chip.Material switch { Tile.Deck => DeckChip, Tile.Brick => ParcelChip, _ => StoneChip };
            DrawTexturePro(map.Texture, Source(u, ChipTop, 22, 18), new(x, y, 22 * scale, 18 * scale),
                new Vector2(11, 9) * scale, angle, Fade(Color.White, 1 - fade));
        }
    }
}
