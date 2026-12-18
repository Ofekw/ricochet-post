using System.Text.Json;
using System.Text.Json.Serialization;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed record ReplayStep(int Ticks = 1, Controls P1 = default, Controls P2 = default,
    MenuKey? Key = null, int? Digit = null);

internal sealed record PlaytestReplay(ReplayStep[] Steps, int Skip = 0, int Every = 4, int Pads = 0)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IncludeFields = true, // Vector2 stores the right stick's x and y as fields.
        Converters = { new JsonStringEnumConverter<MenuKey>(allowIntegerValues: false) }
    };

    public static PlaytestReplay Load(string file)
    {
        var replay = JsonSerializer.Deserialize<PlaytestReplay>(File.ReadAllText(file), Json)
            ?? throw new InvalidDataException("Empty replay.");
        if (replay.Pads is < 0 or > 2)
            throw new InvalidDataException("Use 0, 1 or 2 simulated pads.");
        static bool OnStick(Controls pad) => Math.Abs(pad.Move) <= 1 && Math.Abs(pad.Aim.X) <= 1 && Math.Abs(pad.Aim.Y) <= 1;
        long length = 0;
        foreach (var step in replay.Steps)
        {
            if (step == null || step.Ticks < 1 || !OnStick(step.P1) || !OnStick(step.P2))
                throw new InvalidDataException($"Invalid replay step at tick {length}: use positive ticks and axes in [-1, 1].");
            if (step.Key == MenuKey.Shuffle || step.Digit is < 0 or > 9 || (step.Digit != null && step.Key != null))
                throw new InvalidDataException($"Use one menu key or map digit at tick {length}. Random rolls cannot be replayed.");
            length += step.Ticks;
        }
        if (length > 60L * Motion.Arena.TickHz || replay.Skip < 0 || replay.Skip >= length || replay.Every < 1)
            throw new InvalidDataException("Use up to 60 seconds of steps, skip within the replay, and every >= 1.");
        return replay;
    }

    public void Capture(GameMenu menu, MatchView view, MatchAudio audio, string directory)
    {
        var folder = Directory.CreateDirectory(directory);
        if (folder.EnumerateFileSystemInfos().Any())
            throw new IOException("Use a new or empty replay directory to avoid mixing runs.");

        int tick = 0;
        var game = menu.Match;
        var frames = new List<object>();
        var impacts = new List<object>();
        game.Impact += (_, seat, kind) => impacts.Add(new { tick, player = seat.Label, kind = kind.ToString() });
        foreach (var step in Steps)
        for (int i = 0; i < step.Ticks; i++, tick++)
        {
            if (WindowShouldClose() || menu.ExitRequested) throw new InvalidOperationException("Replay interrupted.");
            if (i == 0 && step.Key is { } key)
            {
                if (key == MenuKey.Accept && menu.Items.Count > 0 &&
                    (menu.Selected.Choice == Choice.Roll || menu.Selected.Choice == Choice.Shuffle))
                    throw new InvalidDataException($"Random map at tick {tick}. Enter map digits instead.");
                menu.Navigate(key, step.P1, step.P2);
            }
            else if (i == 0 && step.Digit is { } digit)
            {
                if (menu.Page != MenuPage.Map) throw new InvalidDataException($"Not on the map page at tick {tick}.");
                menu.TypeDigit(digit);
            }
            else menu.Tick(step.P1, step.P2);

            // Simulate the seat prompts without probing hardware or reading device input.
            var couch = Pads switch
            {
                0 => new Couch(-1, -1),
                _ when game.Opponent != null => new Couch(0, -1),
                1 => new Couch(-1, 0),
                _ => new Couch(0, 1)
            };
            // Keep the renderer's clock, trails and effects identical at every sampling rate.
            view.Draw(Duel.Step, couch, audio);
            if (tick < Skip || (tick - Skip) % Every != 0) continue;
            string file = $"frame-{tick:D6}.png";
            view.Capture(Path.Combine(folder.FullName, file));
            frames.Add(new
            {
                tick, file, page = menu.Page.ToString(), phase = game.Phase.ToString(), map = menu.MapName,
                selected = menu.Items.Count == 0 ? null : menu.Selected.Name,
                p1 = State(game.One), p2 = State(game.Two), shots = game.Shots.Count
            });
        }
        var index = new { Motion.Arena.TickHz, Skip, Every, frames, impacts };
        File.WriteAllText(Path.Combine(folder.FullName, "frames.json"), JsonSerializer.Serialize(index, Json));
    }

    private static object State(Player player) => new
    {
        player.Position.X, player.Position.Y, player.Health, player.Score,
        weapon = player.CurrentWeapon.Id, player.Ammo, player.Shield, power = player.Power?.Id,
        player.PowerTime, player.Chill, player.Dashing, player.DashCooldown
    };
}
