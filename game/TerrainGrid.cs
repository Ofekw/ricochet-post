using System.Numerics;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal enum Tile { Map, Open, Deck, Steel, Brick }

internal sealed class TerrainGrid
{
    public static readonly int Cell = Rules.Duel.Stage.Cell;
    public static readonly int Columns = Screen.Shared.Width / Cell;
    public static readonly int Rows = Screen.Shared.Height / Cell;
    private readonly Tile[] tiles = new Tile[Columns * Rows];
    private readonly Tile[] original;
    private readonly List<Vector2[]>?[] faces = new List<Vector2[]>?[Columns * Rows];

    public Tile this[int x, int y] => tiles[y * Columns + x];
    public int WestRoof { get; private set; }
    public int EastRoof { get; private set; }
    public int BonusPlatform { get; private set; }

    public TerrainGrid(int seed, bool standalone)
    {
        if (standalone) Array.Fill(tiles, Tile.Open);
        foreach (var passage in Passage.All)
        {
            bool across = passage.Horizontal;
            int length = across ? Columns : Rows;
            int start = passage.Offset / Cell, end = start + passage.Span / Cell;
            for (int i = 0; i < length; i++)
            {
                if (i >= passage.NearDepth / Cell && i < length - passage.FarDepth / Cell) continue;
                for (int j = start; j < end; j++)
                    tiles[across ? j * Columns + i : i * Columns + j] = Tile.Open;
                if (!across) continue;
                SetTile(i, end, Tile.Deck);
            }
        }
        if (seed != 0) Generate(seed);
        if (standalone) DispatchYard(seed == 0);
        // Stagger the permanent landings so a shaft can wrap without becoming an infinite fall.
        foreach (var ledge in Landing.All)
        {
            int left = ledge.X / Cell, right = (ledge.X + ledge.Width) / Cell, row = ledge.Y / Cell;
            if (ledge.Y < Passage.Runway.Offset)
            {
                int exit = ledge.X < Screen.Shared.Width / 2 ? left - 4 : right;
                Fill(exit, row - 4, 4, 11, Tile.Open);
            }
            for (int x = left; x < right; x++) SetTile(x, row, Tile.Steel);
        }
        original = (Tile[])tiles.Clone();
    }

    private void DispatchYard(bool original)
    {
        void Pair(int x, int row, int width, int height, Tile tile = Tile.Map)
        {
            Fill(x, row, width, height, tile);
            Fill(Columns - x - width, row, width, height, tile);
        }

        int shaft = Passage.WestDrop.Offset / Cell;
        int gate = Passage.Runway.Offset / Cell;
        int deck = Landing.WestEnd.Y / Cell;
        int foot = Landing.WestFoot.Y / Cell;
        int bay = Landing.Basin.X / Cell;
        int floor = Landing.Basin.Y / Cell;
        int mid = Columns / 2;

        // Three framing gantries. The two chutes stay open through both seams.
        Pair(0, 0, shaft, 4);
        Pair(0, 4, 14, 2);
        Pair(0, 6, 10, 4);
        Pair(0, 10, 6, gate - 10);
        Fill(bay, 0, Columns - 2 * bay, 4, Tile.Map);
        Pair(bay, 4, 4, Landing.WestCatch.Y / Cell - 4);
        Pair(0, deck + 1, 10, foot - deck - 1);
        Pair(0, foot, Landing.WestFoot.X / Cell, 1);
        Pair(0, foot + 1, shaft, Rows - foot - 1);
        Fill(bay, floor + 1, Landing.Basin.Width / Cell, Rows - floor - 1, Tile.Map);
        if (!original) return;

        // Counter, outfeed shelves and two belts with single-layer tear-outs over the chutes.
        int counter = deck - 10;
        WestRoof = (counter - 2) * Cell;
        EastRoof = BonusPlatform = counter * Cell;
        Pair(mid - 16, counter - 2, 8, 2, Tile.Brick);
        Fill(mid - 16, counter, 32, 1, Tile.Brick);
        Fill(mid - 4, counter + 1, 8, 1, Tile.Brick);
        Pair(6, counter - 3, 10, 2, Tile.Brick);
        Pair(0, deck, mid - 6, 1, Tile.Deck);
        Pair(10, deck + 1, shaft - 10, 2, Tile.Brick);
        Pair(bay, deck + 1, mid - bay - 6, 1, Tile.Brick);
    }

    private void Fill(int x, int y, int width, int height, Tile type)
    {
        if (x < 0 || y < 0 || width <= 0 || height <= 0 || x + width > Columns || y + height > Rows)
            throw new InvalidDataException($"Invalid terrain region {x},{y} ({width}x{height}).");
        for (int row = y; row < y + height; row++)
        for (int col = x; col < x + width; col++) SetTile(col, row, type);
    }

    private void Generate(int seed)
    {
        var random = new Random(seed);
        var spec = Generator.Remix;
        int Roll(int min, int max) => random.Next(min / Cell, max / Cell + 1);
        int inset = spec.Inset / Cell, mid = Columns / 2;
        int deck = (Passage.Runway.Offset + Passage.Runway.Span) / Cell;
        // Replace only the interior, keeping the drop shafts and outer runways.
        Fill(inset, spec.Ceiling / Cell, Columns - 2 * inset, (spec.Floor - spec.Ceiling) / Cell, Tile.Open);

        int left = Roll(spec.HighRoof, spec.LowRoof);
        int right = Roll(spec.HighRoof, spec.LowRoof);
        if (right == left)
        {
            int lowest = spec.LowRoof / Cell;
            right = left == lowest ? left - 2 : Math.Min(left + 2, lowest);
        }
        WestRoof = left * Cell;
        EastRoof = right * Cell;
        BonusPlatform = Roll(spec.HighRoof - 2 * Cell, spec.LowRoof) * Cell;

        // The central prize, two high starts and two low starts all get clear headroom.
        int centerWidth = random.Next(3, 6);
        Fill(mid - centerWidth, BonusPlatform / Cell, centerWidth * 2, random.Next(1, 4), Tile.Brick);
        int gap = Roll(spec.MinGap, spec.MaxGap);
        for (int side = 0; side < 2; side++)
        {
            int roof = side == 0 ? left : right;
            void Shelf(int start, int end, int y, int height, Tile tile = Tile.Brick) =>
                Fill(side == 0 ? start : Columns - end, y, end - start, height, tile);

            int lip = mid - gap / 2;
            Shelf(inset, lip, deck, 1, Tile.Deck);
            Shelf(random.Next(17, 23), lip, deck + 1, random.Next(1, 4));
            if (random.Next(2) == 0) Shelf(lip - random.Next(2, 5), lip, deck + 4, 2);
            Shelf(random.Next(22, 29), mid - 5, roof, random.Next(1, 4));
            int wing = Roll(spec.MinWing, spec.MaxWing);
            Shelf(inset, inset + wing, Roll(spec.HighRoof, spec.LowRoof), random.Next(1, 3));
            if (random.Next(2) == 0) Shelf(inset, inset + random.Next(3, 7), deck + 5, 1);
        }
        if (random.Next(3) != 0)
        {
            int top = BonusPlatform / Cell + 2;
            int clearance = (int)MathF.Ceiling(2 * Motion.Arena.Radius / Cell);
            int height = Math.Min(random.Next(4, 8), deck - clearance - top);
            if (height > 0) Fill(mid - 2, top, 4, height, Tile.Brick);
        }
    }

    private void SetTile(int x, int y, Tile type)
    {
        int id = y * Columns + x;
        tiles[id] = type;
        if (type == Tile.Open)
        {
            faces[id] = null;
            return;
        }
        var p = Arena.Origin + new Vector2(x, y) * Cell;
        var w = Vector2.UnitX * Cell;
        var h = Vector2.UnitY * Cell;
        faces[id] = [[p, p + w, p + w + h, p + h]];
    }

    public void Restore() => original.CopyTo(tiles, 0);

    private static int Column(float x) => (int)MathF.Floor((x - Arena.Origin.X) / Cell);
    private static int Row(float y) => (int)MathF.Floor((y - Arena.Origin.Y) / Cell);
    private static int Mod(int index, int count) => (index % count + count) % count;
    public bool IsOpen(Vector2 at) => this[Mod(Column(at.X), Columns), Mod(Row(at.Y), Rows)] == Tile.Open;

    public bool CrossesSteel(Vector2 from, Vector2 offset, float radius)
    {
        int steps = (int)MathF.Ceiling(offset.Length() / (Cell / 2f));
        for (int i = 1; i < steps; i++)
        {
            var at = from + offset * ((float)i / steps);
            for (int y = Row(at.Y - radius); y <= Row(at.Y + radius); y++)
            for (int x = Column(at.X - radius); x <= Column(at.X + radius); x++)
                if (this[Mod(x, Columns), Mod(y, Rows)] == Tile.Steel) return true;
        }
        return false;
    }

    public void Dig(Vector2 at, float radius)
    {
        // An impact on a tile boundary is half a cell from the center we test below.
        radius = Math.Max(radius, Cell / 2f);
        // Keep the bottom of a tunnel wide enough to follow a shot through it.
        float clearance = Motion.Arena.Radius + Cell / 2f;
        for (int y = Row(at.Y - radius); y <= Row(at.Y + radius); y++)
        for (int x = Column(at.X - radius); x <= Column(at.X + radius); x++)
        {
            var center = Arena.Origin + new Vector2(x + 0.5f, y + 0.5f) * Cell;
            var d = Vector2.Abs(center - at);
            int id = Mod(y, Rows) * Columns + Mod(x, Columns);
            if (tiles[id] != Tile.Steel && Math.Max(d.X, d.Y) <= radius && d.X + d.Y <= radius + clearance)
                tiles[id] = Tile.Open;
        }
    }

    // Clip once at load time: a surviving cell keeps its exact Soldat slope, not a square approximation.
    public void Add(Vector2 a, Vector2 b, Vector2 c)
    {
        var min = Vector2.Min(a, Vector2.Min(b, c));
        var max = Vector2.Max(a, Vector2.Max(b, c));
        Span<Vector2> triangle = [a, b, c];
        Span<Vector2> first = stackalloc Vector2[8], second = stackalloc Vector2[8];
        for (int y = Math.Max(0, Row(min.Y)); y <= Math.Min(Rows - 1, Row(max.Y)); y++)
        for (int x = Math.Max(0, Column(min.X)); x <= Math.Min(Columns - 1, Column(max.X)); x++)
        {
            if (this[x, y] != Tile.Map) continue;
            var corner = Arena.Origin + new Vector2(x, y) * Cell;
            int n = Clip(triangle, first, 0, corner.X, true);
            n = Clip(first[..n], second, 0, corner.X + Cell, false);
            n = Clip(second[..n], first, 1, corner.Y, true);
            n = Clip(first[..n], second, 1, corner.Y + Cell, false);
            if (n >= 3) (faces[y * Columns + x] ??= []).Add(second[..n].ToArray());
        }
    }

    private static int Clip(ReadOnlySpan<Vector2> input, Span<Vector2> output, int axis, float edge, bool positive)
    {
        if (input.IsEmpty) return 0;
        int n = 0;
        var previous = input[^1];
        foreach (var point in input)
        {
            float a = previous[axis] - edge, b = point[axis] - edge;
            if (a * b < 0) output[n++] = Vector2.Lerp(previous, point, a / (a - b));
            if (positive ? b >= 0 : b <= 0) output[n++] = point;
            previous = point;
        }
        return n;
    }

    public Contact Contact(Vector2 center, float radius)
    {
        Contact best = default;
        for (int y = Row(center.Y - radius); y <= Row(center.Y + radius); y++)
        for (int x = Column(center.X - radius); x <= Column(center.X + radius); x++)
        {
            int col = Mod(x, Columns), row = Mod(y, Rows);
            int id = row * Columns + col;
            if (tiles[id] == Tile.Open || faces[id] is not { } pieces) continue;
            // A circle straddling a seam must collide on both sides before its center crosses.
            var local = center + new Vector2(col - x, row - y) * Cell;
            foreach (var polygon in pieces) Resolve(polygon, local, radius, ref best);
        }
        return best;
    }

    private static void Resolve(ReadOnlySpan<Vector2> polygon, Vector2 center, float radius, ref Contact best)
    {
        Vector2 delta = default, edge = default;
        float closest = float.PositiveInfinity;
        bool left = false, right = false;
        var from = polygon[^1];
        foreach (var to in polygon)
        {
            var line = to - from;
            var offset = center - from;
            from = to;
            float side = line.X * offset.Y - line.Y * offset.X;
            left |= side < 0;
            right |= side > 0;
            if (line.LengthSquared() < 0.0001f) continue;
            var diff = offset - line * Math.Clamp(Vector2.Dot(line, offset) / line.LengthSquared(), 0, 1);
            if (diff.LengthSquared() >= closest) continue;
            closest = diff.LengthSquared();
            delta = diff;
            edge = line;
        }
        bool inside = !(left && right);
        if (closest == float.PositiveInfinity || (!inside && closest >= radius * radius)) return;
        float distance = MathF.Sqrt(closest);
        float depth = radius + (inside ? distance : -distance);
        if (depth <= best.Depth) return;
        var normal = distance > 0.0001f
            ? delta * ((inside ? -1 : 1) / distance)
            : Vector2.Normalize(new Vector2(edge.Y, -edge.X)) * (left ? 1 : -1);
        best = new(normal, depth);
    }
}
