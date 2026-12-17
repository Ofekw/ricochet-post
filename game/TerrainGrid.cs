using System.Numerics;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal enum Tile { Map, Open, Deck }

internal sealed class TerrainGrid
{
    public static readonly int Cell = Rules.Duel.Stage.Cell;
    public static readonly int Columns = Screen.Shared.Width / Cell;
    public static readonly int Rows = Screen.Shared.Height / Cell;
    private readonly Tile[] tiles = new Tile[Columns * Rows];
    private readonly Tile[] original;
    private readonly List<Vector2[]>?[] faces = new List<Vector2[]>?[Columns * Rows];

    public Tile this[int x, int y] => tiles[y * Columns + x];

    public TerrainGrid()
    {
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
                int deck = end * Columns + i;
                tiles[deck] = Tile.Deck;
                var p = Arena.Origin + new Vector2(i, end) * Cell;
                var w = Vector2.UnitX * Cell;
                var h = Vector2.UnitY * Cell;
                faces[deck] = [[p, p + w, p + w + h, p + h]];
            }
        }
        original = (Tile[])tiles.Clone();
    }

    public void Restore() => original.CopyTo(tiles, 0);

    private static int Column(float x) => (int)MathF.Floor((x - Arena.Origin.X) / Cell);
    private static int Row(float y) => (int)MathF.Floor((y - Arena.Origin.Y) / Cell);
    private static int Mod(int index, int count) => (index % count + count) % count;
    public bool IsOpen(Vector2 at) => this[Mod(Column(at.X), Columns), Mod(Row(at.Y), Rows)] == Tile.Open;

    public void Dig(Vector2 at, float radius)
    {
        // Keep the bottom of a tunnel wide enough to follow a shot through it.
        float clearance = Motion.Arena.Radius + Cell / 2f;
        for (int y = Row(at.Y - radius); y <= Row(at.Y + radius); y++)
        for (int x = Column(at.X - radius); x <= Column(at.X + radius); x++)
        {
            var center = Arena.Origin + new Vector2(x + 0.5f, y + 0.5f) * Cell;
            var d = Vector2.Abs(center - at);
            if (Math.Max(d.X, d.Y) <= radius && d.X + d.Y <= radius + clearance)
                tiles[Mod(y, Rows) * Columns + Mod(x, Columns)] = Tile.Open;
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
