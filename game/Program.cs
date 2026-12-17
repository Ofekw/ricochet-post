using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(IntPtr owner, string text, string title, uint flags);

    private static int Main(string[] args)
    {
        bool playtest = args.Length > 0 && args[0] == "--playtest";
        var screen = Screen.Shared;
        try
        {
            if (playtest && args.Length < 2) throw new ArgumentException("--playtest needs a capture directory.");
            var files = GameFiles.Open(playtest ? args[2..] : args);
            var arena = Arena.Load(files);
            var bank = JazzBank.Load(files);
            var game = new Duel(arena);

            SetTraceLogLevel(TraceLogLevel.Warning);
            var flags = ConfigFlags.ResizableWindow;
            if (playtest) flags |= ConfigFlags.HiddenWindow | ConfigFlags.UnfocusedWindow | ConfigFlags.AlwaysRunWindow;
            SetConfigFlags(flags);
            InitWindow(screen.WindowWidth, screen.WindowHeight, screen.Title);
            if (!IsWindowReady()) throw new InvalidOperationException("Could not open the shared game window.");
            try
            {
                SetExitKey(KeyboardKey.Null);
                SetWindowMinSize(screen.WindowWidth / 2, screen.WindowHeight / 2);
                if (!playtest) SetTargetFPS(screen.FrameLimit);
                using var audio = new MatchAudio(files, bank, game) { Muted = playtest };
                using var view = new MatchView(arena, bank, game);
                if (playtest) return Playtest(game, view, audio, args[1]);
                Play(game, view, audio);
                return 0;
            }
            finally { CloseWindow(); }
        }
        catch (Exception e) when (e is ArgumentException or IOException or InvalidDataException or JsonException
            or InvalidOperationException or UnauthorizedAccessException or DllNotFoundException or BadImageFormatException)
        {
            Console.Error.WriteLine(e.Message);
            if (!playtest) MessageBox(IntPtr.Zero, e.Message, screen.Title, 0x10);
            return 1;
        }
    }

    private static void Play(Duel game, MatchView view, MatchAudio audio)
    {
        var keys = Hotkey.Shared;
        float remaining = 0;
        while (!WindowShouldClose())
        {
            float dt = Math.Min(GetFrameTime(), 0.1f);
            var couch = Couch.Detect();
            bool focused = IsWindowFocused();
            if (!focused) game.SetPaused(true);
            else
            {
                if (IsKeyPressed(keys.Fullscreen)) ToggleBorderlessWindowed();
                if (IsKeyPressed(keys.Mute)) audio.Muted = !audio.Muted;
                if (game.Paused && (IsKeyPressed(keys.Lobby) || couch.Pressed(Pad.Standard.Back)))
                    game.ChooseAgain();
                else if (IsKeyPressed(keys.Pause) || couch.Pressed(Pad.Standard.Start))
                {
                    if (game.Phase == Phase.Select && IsKeyPressed(keys.Pause)) break;
                    if (game.Phase == Phase.Won) game.ChooseAgain();
                    else game.SetPaused(!game.Paused);
                }
            }

            bool capture = focused && !game.Paused && game.Phase == Phase.Fight && IsKeyPressed(keys.Capture);
            if (focused && !game.Paused)
            {
                var mouse = StageView.MouseWorld(GetMousePosition(), MatchView.Viewport);
                var first = couch.Read(game.One, game.Phase, mouse);
                var second = couch.Read(game.Two, game.Phase, mouse);
                if (game.Phase is Phase.Select or Phase.Won)
                {
                    game.Tick(first, second);
                    remaining = 0;
                }
                else
                {
                    remaining += dt;
                    while (remaining >= Duel.Step)
                    {
                        game.Tick(first, second);
                        remaining -= Duel.Step;
                    }
                }
            }
            view.Draw(dt, couch, audio);
            if (capture)
            {
                try
                {
                    var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "captures"));
                    view.Capture(Path.Combine(folder.FullName, $"duel-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png"), notify: true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    game.SetPaused(true);
                    MessageBox(IntPtr.Zero, e.Message, Screen.Shared.Title, 0x10);
                }
            }
        }
    }

    // Replay controller inputs on the same fixed clock, never sending input to Windows.
    private static int Playtest(Duel game, MatchView view, MatchAudio audio, string directory)
    {
        Directory.CreateDirectory(directory);
        var couch = Couch.Detect();
        var fire = new Controls(Fire: true);
        void Capture(string name) => view.Capture(Path.Combine(directory, name + ".png"));
        void Frame(Controls first = default, Controls second = default)
        {
            if (WindowShouldClose()) throw new InvalidOperationException("Replay interrupted.");
            game.Tick(first, second);
            view.Draw(Duel.Step, couch, audio);
        }

        void Start()
        {
            game.ChooseAgain();
            Frame();
            Frame(fire, fire);
            for (int i = 0; game.Phase == Phase.Countdown && i < 3 * Motion.Arena.TickHz; i++) Frame();
            if (game.Phase != Phase.Fight) throw new InvalidOperationException("Replay failed to start a duel.");
        }

        Frame();
        Capture("selection");
        Start();
        for (int t = 0; t <= 195; t++)
        {
            Frame(new(t < 32 ? -1 : t < 170 ? 1 : 0, Vector2.UnitY, Jump: t is >= 32 and < 112, Fire: t >= 182),
                new(t < 32 ? 1 : t < 84 ? 0 : -1, Jump: t is 32 or 105, Fire: t >= 106));
            if (t != 110) continue;
            if (!game.One.Gliding || !game.Two.AirJumped)
                throw new InvalidOperationException("Replay missed an airborne move.");
            Capture("glide");
        }
        if (!game.Shots.Any(s => s.Weapon == Weapon.Bouncer && s.Bounces > 0))
            throw new InvalidOperationException("Replay missed the Arena 3 bank shot.");
        Capture("ricochet");

        Start();
        for (int t = 0; t <= 134; t++)
        {
            Frame(new(Aim: Vector2.UnitY, Fire: true), new(Move: 1, Dash: t == 56));
            if (t == 113) Capture("tunnel");
        }
        if (game.One.Position.Y >= 0 || game.Two.Position.X >= 0 || !game.Shots.Any(s => s.Wrapped))
            throw new InvalidOperationException("Replay missed a player or projectile wrap.");
        Capture("wrap");

        Start();
        for (int t = 0; t < 76; t++) Frame(new(Move: -1), new(Move: 1));
        for (int t = 0; t < 30; t++) Frame();
        for (int t = 0; t <= 80; t++)
        {
            Frame(new(Dash: t == 32), new(Fire: t == 0));
            if (t != 63) continue;
            if (!game.Shots.Any(s => s.Wrapped && s.Returned && s.Owner == game.One))
                throw new InvalidOperationException("Replay missed the return through the runway.");
            Capture("return");
        }
        if (game.Two.Health >= Rules.Duel.Hearts || game.One.Health != Rules.Duel.Hearts)
            throw new InvalidOperationException("Returned shot failed to hit its sender.");
        for (int i = 0; game.Phase == Phase.Fight && i < 3 * Motion.Arena.TickHz; i++) Frame(fire);
        if (game.Winner != game.One || game.Finisher is not { Wrapped: true })
            throw new InvalidOperationException("Replay missed the wraparound knockout.");
        Capture("point");
        return 0;
    }
}
