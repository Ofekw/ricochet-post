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
            if (args is ["--notices", ..])
            {
                if (args.Length != 2) throw new ArgumentException("--notices needs a new text file name.");
                WriteNotices(args[1]);
                return 0;
            }
            if (playtest && args.Length < 2) throw new ArgumentException("--playtest needs a capture directory.");
            bool scripted = playtest && args.Length > 2 && args[2] == "--replay";
            if (scripted && args.Length < 4) throw new ArgumentException("--replay needs a JSON input file.");
            var replay = scripted ? PlaytestReplay.Load(args[3]) : null;
            var files = GameFiles.Open(scripted ? args[4..] : playtest ? args[2..] : args);
            var arena = Arena.Load(files);
            var bank = JazzBank.Load(files);
            var menu = new GameMenu(arena);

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
                using var audio = new MatchAudio(files, bank, menu);
                // Exercise the mixer during replays without sending sound to the speakers.
                if (playtest && audio.Available) SetMasterVolume(0);
                using var view = new MatchView(arena, bank, menu);
                if (replay != null)
                {
                    replay.Capture(menu, view, audio, args[1]);
                    return 0;
                }
                if (playtest) return Playtest(menu, view, audio, args[1]);
                Play(menu, view, audio);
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

    private static void WriteNotices(string path)
    {
        var app = typeof(Program).Assembly;
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        void Copy(string name)
        {
            using var source = app.GetManifestResourceStream(name) ?? throw new InvalidDataException($"Missing {name}.");
            source.CopyTo(output);
            output.Write("\r\n\r\n"u8);
        }
        Copy("Notices.Raylib");
        if (app.GetManifestResourceInfo("Notices.Runtime") == null) return; // Framework-dependent build.
        output.Write(".NET runtime\r\n\r\n"u8);
        Copy("Notices.Runtime");
        Copy("Notices.RuntimeDependencies");
    }

    private static void Play(GameMenu menu, MatchView view, MatchAudio audio)
    {
        var game = menu.Match;
        var keys = Hotkey.Shared;
        var navigation = new MenuInput();
        bool fullscreen = false;
        while (!WindowShouldClose() && !menu.ExitRequested)
        {
            float dt = Math.Min(GetFrameTime(), 0.1f);
            bool solo = game.Opponent != null && menu.Page is MenuPage.Play or MenuPage.Fighters or MenuPage.Pause;
            var couch = Couch.Detect(solo);
            bool focused = IsWindowFocused();
            if (!focused) menu.Pause();
            else
            {
                var buttons = menu.FilterFire(Couch.FireDown());
                if (IsKeyPressed(keys.Fullscreen)) menu.Fullscreen = !menu.Fullscreen;
                if (IsKeyPressed(keys.Mute)) menu.Muted = !menu.Muted;
                if (menu.Items.Count > 0)
                {
                    navigation.Read(menu, couch);
                }
                else if (IsKeyPressed(keys.Pause) || (menu.Page == MenuPage.Play && couch.Pressed(Pad.Standard.Start))
                    || (menu.Page == MenuPage.Fighters && (IsKeyPressed(keys.Lobby) ||
                        (couch.Pressed(Pad.Standard.Back) && !game.One.Ready && (solo || !game.Two.Ready)))))
                {
                    menu.Navigate(MenuKey.Back);
                }
                else
                {
                    var mouse = StageView.MouseWorld(GetMousePosition(), MatchView.Viewport);
                    var first = couch.Read(game.One, game.Phase, mouse, buttons, solo);
                    var second = solo ? default : couch.Read(game.Two, game.Phase, mouse, buttons);
                    if (menu.Page == MenuPage.Fighters) menu.Tick(first, second);
                    else menu.PlayFrame(dt, first, second);
                }
                if (audio.Muted != menu.Muted) audio.Muted = menu.Muted;
                if (fullscreen != menu.Fullscreen)
                {
                    ToggleBorderlessWindowed();
                    fullscreen = menu.Fullscreen;
                }
            }
            bool capture = focused && menu.Page == MenuPage.Play && game.Phase == Phase.Fight && IsKeyPressed(keys.Capture);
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
                    menu.Pause();
                    MessageBox(IntPtr.Zero, e.Message, Screen.Shared.Title, 0x10);
                }
            }
        }
    }

    // Replay controller inputs on the same fixed clock, never sending input to Windows.
    private static int Playtest(GameMenu menu, MatchView view, MatchAudio audio, string directory)
    {
        Directory.CreateDirectory(directory);
        var game = menu.Match;
        var couch = new Couch(-1, -1);
        var fire = new Controls(Fire: true);
        void Capture(string name) => view.Capture(Path.Combine(directory, name + ".png"));
        void Frame(Controls first = default, Controls second = default)
        {
            if (WindowShouldClose()) throw new InvalidOperationException("Replay interrupted.");
            menu.Tick(first, second);
            view.Draw(Duel.Step, couch, audio);
        }

        void Choose(string label)
        {
            for (int i = 0; i < menu.Items.Count; i++)
            {
                if (menu.Selected.Name == label)
                {
                    menu.Navigate(MenuKey.Accept);
                    return;
                }
                menu.Navigate(MenuKey.Down);
            }
            throw new InvalidOperationException($"Replay could not find {label} on {menu.Page}.");
        }

        void Start()
        {
            if (menu.Page == MenuPage.Play) menu.Pause();
            if (menu.Page == MenuPage.Pause) Choose(Choice.Picks.Name);
            Frame();
            Frame(fire, fire);
            for (int i = 0; game.Phase == Phase.Countdown && i < 3 * Motion.Arena.TickHz; i++) Frame();
            if (game.Phase != Phase.Fight) throw new InvalidOperationException("Replay failed to start a duel.");
        }

        Frame();
        Capture("home");
        Choose(Choice.Controls.Name);
        Frame();
        Capture("controls");
        menu.Navigate(MenuKey.Back);
        Choose(Choice.Local.Name);
        Frame();
        Capture("selection");
        view.Draw(Duel.Step, new Couch(0, 1), audio);
        Capture("controllers");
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
            throw new InvalidOperationException("Replay missed the opening bank shot.");
        Capture("ricochet");

        Start();
        bool crossed = false;
        for (int t = 0; t <= 134; t++)
        {
            Frame(new(Aim: Vector2.UnitY, Fire: true), new(Move: 1, Dash: t == 56));
            crossed |= game.Shots.Any(s => s.Wrapped && s.Velocity.Y > 0);
            if (t == 113) Capture("tunnel");
        }
        if (game.One.Position.Y >= 0 || game.Two.Position.X >= 0 || !crossed)
            throw new InvalidOperationException("Replay missed a player or projectile wrap.");
        Capture("wrap");
        for (int t = 0; t < Motion.Arena.TickHz; t++) Frame(new(Aim: Vector2.UnitY, Fire: true));
        if (!game.One.Grounded || game.One.Position.Y > 0)
            throw new InvalidOperationException("The catch platform failed under sustained fire.");
        Capture("landing");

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
        Capture("knockout");
        for (int i = 0; i < Motion.Arena.TickHz / 4; i++) Frame();
        Capture("point");

        menu.Pause();
        Frame();
        Capture("pause");
        Choose(Choice.Home.Name);
        Choose(Choice.Layout.Name);
        menu.TypeDigit(9);
        menu.TypeDigit(1);
        menu.TypeDigit(3);
        Frame();
        Capture("map");
        Choose(Choice.Done.Name);
        Choose(Choice.Settings.Name);
        Frame();
        Capture("settings");
        Choose(Category.Match.Name);
        for (int i = 0; i < 4; i++) menu.Navigate(MenuKey.Left);
        menu.Navigate(MenuKey.Down);
        menu.Navigate(MenuKey.Right);
        Frame();
        Capture("lives");
        menu.Navigate(MenuKey.Back);
        Choose(Category.Bouncer.Name);
        Frame();
        Capture("bouncer");
        menu.Navigate(MenuKey.Back);
        menu.Navigate(MenuKey.Back);
        Choose(Choice.Solo.Name);
        menu.Navigate(MenuKey.Down);
        Frame();
        Capture("cpu");
        Choose(Cpu.Hard.Name);
        Frame();
        Capture("solo");
        Frame(fire);
        if (game.Phase != Phase.Countdown || game.One.Lives != 2 || game.Opponent != Cpu.Hard)
            throw new InvalidOperationException("Solo setup failed to apply.");
        bool returned = false;
        for (int t = 0; t < 45 * Motion.Arena.TickHz && game.Phase != Phase.Won; t++)
        {
            Frame();
            if (t == 291) Capture("remix");
            if (game.Phase != Phase.Respawn || returned) continue;
            Capture("extra-life");
            returned = true;
        }
        if (!returned || menu.Page != MenuPage.Finish || game.Winner != game.Two)
            throw new InvalidOperationException("CPU did not close out the two-life match.");
        Capture("finish");
        Choose(Choice.Rematch.Name);
        if (game.Phase != Phase.Countdown || game.One.Lives != 2 || game.Two.Score != 0)
            throw new InvalidOperationException("CPU rematch did not reset lives and score.");
        Frame();
        Capture("rematch");

        menu.Pause();
        Choose(Choice.Home.Name);
        Choose(Choice.Settings.Name);
        Choose(Category.Arsenal.Name);
        menu.Navigate(MenuKey.Left);
        Frame();
        Capture("loadout");
        menu.Navigate(MenuKey.Back);
        menu.Navigate(MenuKey.Back);
        Frame();
        Capture("single-weapon");
        Choose(Choice.Settings.Name);
        Choose(Choice.Reset.Name);
        Choose(Choice.Reset.Name);
        menu.Navigate(MenuKey.Back);
        Choose(Choice.Layout.Name);
        foreach (int digit in new[] { 1, 5, 7, 8 }) menu.TypeDigit(digit);
        Choose(Choice.Done.Name);
        Choose(Choice.Local.Name);
        Start();
        bool split = false;
        for (int t = 0; t < 20 * Motion.Arena.TickHz && game.Winner == null; t++)
        {
            Frame(fire, fire);
            if (split || game.Trades < 2 || !game.Shots.Any(s => s.Wrapped)) continue;
            Capture("split");
            split = true;
        }
        if (!split || game.Finisher is not { Wrapped: true })
            throw new InvalidOperationException("Split starts did not produce a cross-edge knockout.");
        return 0;
    }
}
