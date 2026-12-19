using System.Numerics;
using System.Text;
using Raylib_cs;
using static RicochetPost.Sheets;

namespace RicochetPost;

public readonly record struct Vertex(Vector2 Position, Color Tint, Vector2 Uv);
public readonly record struct Prop(string File, Vector2 Position, Vector2 Size, float Rotation, Color Tint, byte Layer);
public readonly record struct Contact(Vector2 Normal, float Depth);
public readonly record struct Triangle(Vertex A, Vertex B, Vertex C, bool Solid);

public sealed class Arena
{
    public static readonly Vector2 Size = new(Screen.Shared.Width, Screen.Shared.Height);
    public static readonly Vector2 Origin = new Vector2(Rules.Duel.Stage.CenterX, Rules.Duel.Stage.CenterY) - Size / 2;
    public static Vector2 Wrap(Vector2 point)
    {
        var laps = (point - Origin) / Size;
        return point - Size * new Vector2(MathF.Floor(laps.X), MathF.Floor(laps.Y));
    }

    public static Vector2 Delta(Vector2 from, Vector2 to)
    {
        var delta = to - from;
        return delta - Size * Vector2.Round(delta / Size);
    }

    internal Vector2 ShotPath(Vector2 from, Vector2 to, WeaponRow weapon)
    {
        var path = OpenRoute(from, to, weapon);
        if (weapon.Gravity == 0 || path.X == 0) return path;

        // Keep the normal bank angle if it lands inside the fighter. For slow shots,
        // raising the arc adds enough flight time to require another drop estimate.
        float low = 0, high = path.Length();
        float flight = high / weapon.Speed;
        float lift = Math.Min(high, 0.5f * weapon.Gravity * flight * flight);
        while (high - low > 1)
        {
            float distance = (path - Vector2.UnitY * lift).Length();
            flight = Math.Max(0, (distance - Shot.StartOffset(weapon)) / weapon.Speed);
            float drop = 0.5f * weapon.Gravity * flight * (flight + Duel.Step);
            if (Math.Abs(drop - lift) <= Motion.Arena.Radius / 2) break;
            if (lift < drop) low = lift;
            else high = lift;
            lift = (low + high) / 2;
        }
        path.Y -= lift;
        return path;
    }

    private Vector2 OpenRoute(Vector2 from, Vector2 to, WeaponRow weapon)
    {
        var direct = Delta(from, to);
        if (!Ground.CrossesSteel(from, direct, weapon.Radius)) return direct;
        var across = direct.X - MathF.CopySign(Size.X, direct.X);
        var through = direct.Y - MathF.CopySign(Size.Y, direct.Y);
        Vector2 best = direct;
        float reach = weapon.Speed * weapon.Lifetime;
        void TryRoute(Vector2 route)
        {
            float length = route.Length();
            if (length > reach || Ground.CrossesSteel(from, route, weapon.Radius)) return;
            best = route;
            reach = length;
        }
        TryRoute(new(direct.X, through));
        TryRoute(new(across, direct.Y));
        TryRoute(new(across, through));
        return best;
    }

    public Color SkyTop { get; }
    public Color SkyBottom { get; }
    public string? Texture { get; }
    internal bool IsStandalone => Texture is null;
    public List<Triangle> Terrain { get; } = [];
    public List<Prop> Scenery { get; } = [];
    internal TerrainGrid Ground { get; private set; }
    public int Seed { get; private set; }
    private readonly List<(Vector2 Center, float Radius)> cover = [];
    private readonly List<(int Kind, Vector2 Position)> starts = [];

    private Arena(string? texture, Color skyTop, Color skyBottom)
    {
        Texture = texture;
        SkyTop = skyTop;
        SkyBottom = skyBottom;
        Ground = new TerrainGrid(0, IsStandalone);
    }

    internal static Arena CreateOriginal() => new(null, new(42, 36, 98), new(21, 28, 65));

    public void SelectMap(int seed)
    {
        if (seed < 0 || seed > Generator.Remix.MaxSeed) throw new ArgumentOutOfRangeException(nameof(seed));
        if (seed == Seed)
        {
            Ground.Restore();
            return;
        }
        var next = new TerrainGrid(seed, IsStandalone);
        foreach (var t in Terrain)
            if (t.Solid) next.Add(t.A.Position, t.B.Position, t.C.Position);
        Ground = next;
        Seed = seed;
    }

    public Vector2 Start(SeatRow seat, bool roof = false)
    {
        if (IsStandalone)
        {
            bool west = seat == Seat.One;
            // A straight cut under either launch leads to its own rack. On a
            // draw, stagger the replay on the two tiers of the sorting counter.
            int pad = Seed == 0 ? (west ? -10 : 6) : (west ? -9 : 9);
            float x = roof ? Size.X / 2 + pad * TerrainGrid.Cell
                : StationX(west ? Landing.WestCatch : Landing.EastCatch);
            int floor = roof ? (west ? Ground.WestRoof : Ground.EastRoof) : Landing.WestEnd.Y;
            return Origin + new Vector2(x, floor - Motion.Arena.Radius - 2);
        }
        var point = FindSpawn(0, roof ? seat.RoofSpawn : seat.Spawn);
        if (Seed == 0) return point;
        if (!roof)
        {
            // Center the original pair on the new drop, keeping Soldat's opening distance.
            float mid = (FindSpawn(0, Seat.One.Spawn).X + FindSpawn(0, Seat.Two.Spawn).X) / 2;
            point.X += Rules.Duel.Stage.CenterX - mid;
        }
        int platform = roof ? (point.X < Rules.Duel.Stage.CenterX ? Ground.WestRoof : Ground.EastRoof)
            : Passage.Runway.Offset + Passage.Runway.Span;
        return point with { Y = Origin.Y + platform - Motion.Arena.Radius - 2 };
    }

    private static float StationX(LandingRow ledge)
    {
        // Split starts sit one radius from the edge. Four cells leave both drops beyond max reach.
        bool fromLeft = ledge == Landing.WestCatch || ledge == Landing.EastEnd;
        float inset = Motion.Arena.Radius + 4 * TerrainGrid.Cell;
        return ledge.X + (fromLeft ? inset : ledge.Width - inset);
    }

    public Vector2 Bonus(PickupRow pickup)
    {
        LandingRow? platform = pickup.Station.Id switch
        {
            nameof(Station.Crate) => Landing.WestEnd,
            nameof(Station.Power) => Landing.EastEnd,
            nameof(Station.Rack) => Landing.WestCatch,
            nameof(Station.Ward) => Landing.EastCatch,
            _ => null
        };
        if (platform is { } ledge) return Origin + new Vector2(StationX(ledge), ledge.Y - 32);
        if (IsStandalone)
        {
            int y = pickup.Station.Id == nameof(Station.Ammo) ? Ground.BonusPlatform : Landing.Basin.Y;
            return Origin + new Vector2(Size.X / 2, y - 32);
        }
        var point = FindSpawn(pickup.SpawnKind, 0);
        if (Seed == 0) return point;
        return new(Rules.Duel.Stage.CenterX, pickup.Id == Pickup.Ammo.Id ? Origin.Y + Ground.BonusPlatform - 32 : point.Y);
    }

    internal Vector2 PointStart(SeatRow seat, int trades)
    {
        if (trades < 2) return Start(seat, roof: trades == 1);
        // After two trades, duel across the seam on steel so neither fighter drops
        // behind a catch platform. Alternate which shaft starts high.
        bool highWest = (Seed + trades) % 2 == 0;
        var ledge = seat == Seat.One
            ? (highWest ? Landing.WestCatch : Landing.EastCatch)
            : (highWest ? Landing.EastEnd : Landing.WestEnd);
        float radius = Motion.Arena.Radius;
        float x = highWest ? ledge.X + radius : ledge.X + ledge.Width - radius;
        return Origin + new Vector2(x, ledge.Y - radius - 2);
    }

    private Vector2 FindSpawn(int kind, int index)
    {
        foreach (var spawn in starts)
            if (spawn.Kind == kind && index-- == 0) return spawn.Position;
        throw new InvalidDataException($"Missing spawn type {kind} in {Rules.Duel.Stage.Map}.");
    }

    public bool Contact(Vector2 center, float radius, bool projectile, out Contact hit)
    {
        hit = Ground.Contact(center, radius);
        // Soldat's circular prop colliders stop projectiles, not players.
        if (projectile)
        {
            foreach (var (position, size) in cover)
            {
                if (Ground.IsOpen(position)) continue;
                var delta = Delta(position, center);
                var distance = delta.Length();
                float depth = size + radius - distance;
                if (depth > hit.Depth)
                    hit = new(distance > 0 ? delta / distance : -Vector2.UnitY, depth);
            }
        }
        return hit.Depth > 0;
    }

    public static Arena Load(GameFiles files)
    {
        if (files.IsStandalone) return CreateOriginal();
        var stage = Rules.Duel.Stage;
        using var input = new BinaryReader(File.OpenRead(files.Require(stage.Host, stage.Map)));
        void Skip(int bytes) => input.BaseStream.Seek(bytes, SeekOrigin.Current);
        int Count(int limit)
        {
            int count = input.ReadInt32();
            if (count < 0 || count > limit) throw new InvalidDataException($"Invalid count {count} in {stage.Map}.");
            return count;
        }
        float Scalar()
        {
            float value = input.ReadSingle();
            if (!float.IsFinite(value)) throw new InvalidDataException($"Invalid coordinate in {stage.Map}.");
            return value;
        }
        Vector2 Point() => new(Scalar(), Scalar());
        Color Bgra()
        {
            var b = input.ReadByte();
            var g = input.ReadByte();
            return new Color(input.ReadByte(), g, b, input.ReadByte());
        }
        string ImagePath(int capacity, string folder)
        {
            int length = input.ReadByte();
            if (length < 1 || length > capacity) throw new InvalidDataException($"Invalid filename in {stage.Map}.");
            var name = Encoding.Latin1.GetString(input.ReadBytes(length));
            Skip(capacity - length);
            if (Path.GetFileName(name) != name || name.Contains(':')) throw new InvalidDataException("Invalid map art path.");
            // The 1.7.1.1 maps retain .bmp names but the installed high-resolution art is PNG.
            return files.Require(stage.Host, Path.Combine(folder, Path.ChangeExtension(name, ".png")));
        }
        Vertex ReadVertex()
        {
            var pos = Point();
            Skip(8); // z and reciprocal w
            return new(pos, Bgra(), Point());
        }

        if (input.ReadInt32() != stage.Version) throw new InvalidDataException($"Unsupported PMS version in {stage.Map}.");
        Skip(39);
        var arena = new Arena(ImagePath(24, stage.Textures), Bgra(), Bgra());
        Skip(12);
        int polygons = Count(5000);
        for (int i = 0; i < polygons; i++)
        {
            var a = ReadVertex();
            var b = ReadVertex();
            var c = ReadVertex();
            Skip(36); // three stored perpendicular vectors
            var kind = input.ReadByte();
            if (kind is not (0 or 3)) throw new InvalidDataException($"Unsupported polygon {kind} in {stage.Map}.");
            arena.Terrain.Add(new(a, b, c, kind == 0));
            if (kind == 0) arena.Ground.Add(a.Position, b.Position, c.Position);
        }
        Skip(4);
        int side = 2 * Count(100) + 1;
        for (int i = 0; i < side * side; i++) Skip(2 * input.ReadUInt16());

        int props = Count(2000);
        var placements = new List<(int Style, Prop Prop)>();
        for (int i = 0; i < props; i++)
        {
            bool active = input.ReadBoolean();
            Skip(1);
            int style = input.ReadUInt16() - 1;
            var size = new Vector2(input.ReadInt32(), input.ReadInt32());
            var pos = Point();
            float degrees = -Scalar() * 180 / MathF.PI;
            size *= Point();
            byte alpha = input.ReadByte();
            Skip(3);
            var tint = Bgra();
            tint.A = alpha;
            byte layer = input.ReadByte();
            Skip(3);
            if (active) placements.Add((style, new("", pos, size, degrees, tint, layer)));
        }
        var images = new string[Count(500)];
        for (int i = 0; i < images.Length; i++)
        {
            images[i] = ImagePath(50, stage.Scenery);
            Skip(4);
        }
        foreach (var (style, prop) in placements)
        {
            if ((uint)style >= images.Length) throw new InvalidDataException($"Invalid scenery index in {stage.Map}.");
            arena.Scenery.Add(prop with { File = images[style] });
        }
        int colliders = Count(500);
        for (int i = 0; i < colliders; i++)
        {
            bool active = input.ReadBoolean();
            Skip(3);
            var pos = Point();
            float radius = Scalar();
            if (active) arena.cover.Add((pos, radius));
        }
        int spawns = Count(500);
        for (int i = 0; i < spawns; i++)
        {
            bool active = input.ReadBoolean();
            Skip(3);
            var pos = new Vector2(input.ReadInt32(), input.ReadInt32());
            int kind = input.ReadInt32();
            if (active) arena.starts.Add((kind, pos));
        }
        foreach (var seat in Seat.All)
        {
            arena.Start(seat);
            arena.Start(seat, true);
        }
        foreach (var pickup in Pickup.All) arena.Bonus(pickup);
        return arena;
    }
}
