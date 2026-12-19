using static RicochetPost.Sheets;

namespace RicochetPost;

public enum MenuPage { Home, Cpu, Map, Fighters, Play, Pause, Finish, Settings, Rules, Reset, Help, Quit }
public enum MenuKey { Up, Down, Left, Right, Accept, Back, Shuffle, ResetRule }

public sealed class MenuItem(string name, string hint, Action press, Func<string>? value, Action<int>? adjust,
    DialRow? dial = null, CategoryRow? group = null, ChoiceRow? choice = null)
{
    public string Name => name;
    public string Hint => hint;
    public string Value => value?.Invoke() ?? "";
    public bool Adjustable => adjust != null;
    public DialRow? Dial => dial;
    internal CategoryRow? Group => group;
    internal ChoiceRow? Choice => choice;
    internal void Press() => press();
    internal void Adjust(int step) => adjust?.Invoke(step);
}

public sealed class GameMenu
{
    private readonly Arena arena;
    private readonly Stack<(MenuPage Page, int Cursor, int FirstVisible)> history = [];
    private readonly List<MenuItem> items = [];
    private int digits;
    private int seedIndex;
    private Controls heldOne, heldTwo;
    private FireButton blockedFire;
    private Controls? pendingOne, pendingTwo;
    private float remaining;
    public Duel Match { get; }
    public GameSettings Settings { get; } = new();
    public MenuPage Page { get; private set; }
    public IReadOnlyList<MenuItem> Items => items;
    public int Cursor { get; private set; }
    internal int FirstVisible { get; private set; }
    public MenuItem Selected => items[Cursor];
    public CpuRow Difficulty { get; private set; } = Cpu.Easy;
    public FighterRow Rival { get; private set; } = Seat.Two.First;
    public CategoryRow Section { get; private set; } = Category.Match;
    public bool Muted { get; set; }
    public bool Fullscreen { get; set; }
    private string SeedCode() => $"{arena.Seed:0000}";
    public string MapName => arena.Seed == 0 ? Rules.Duel.Stage.Name : $"MIX {SeedCode()}";
    public bool CanShuffle => Page is MenuPage.Map or MenuPage.Home or MenuPage.Cpu;
    internal bool CanBack => Page != MenuPage.Home || !OperatingSystem.IsBrowser();
    internal MenuKey? SecondaryKey => Page == MenuPage.Rules ? MenuKey.ResetRule : CanShuffle ? MenuKey.Shuffle : null;
    public bool ExitRequested { get; private set; }
    public event Action? Click;

    internal static string PickupLabel(string id, string? name = null) => id switch
    {
        "Rush" => "RAPID FIRE",
        "Surge" => "SHOT BOOST",
        _ => name ?? id
    };

    internal static string RuleValue(DialRow dial, float value) => dial.Unit == "power"
        ? PickupLabel(Drop.Label(Station.Power, (int)value))
        : GameSettings.Format(dial, value);

    public GameMenu(Arena arena)
    {
        this.arena = arena;
        Match = new Duel(arena);
        Show(MenuPage.Home);
    }

    // Filter each physical button before combining it with the pad or applying mouse aim.
    public FireButton FilterFire(FireButton down)
    {
        blockedFire &= down;
        return down & ~blockedFire;
    }

    public void Navigate(MenuKey key, Controls one = default, Controls two = default, FireButton fire = default)
    {
        bool wasPaused = Page == MenuPage.Pause;
        digits = 0;
        if (key == MenuKey.Shuffle)
        {
            if (!CanShuffle) return;
            Roll();
        }
        else if (key == MenuKey.Back)
        {
            if (!CanBack) return;
            switch (Page)
            {
                case MenuPage.Home: Open(MenuPage.Quit); break;
                case MenuPage.Play: Pause(); break;
                case MenuPage.Pause: Resume(); break;
                case MenuPage.Fighters when history.Count > 0:
                    Match.ChooseAgain(resetSides: true);
                    Back();
                    break;
                case MenuPage.Fighters or MenuPage.Finish: Home(); break;
                default: Back(); break;
            }
        }
        else if (items.Count == 0) return;
        else if (key is MenuKey.Up or MenuKey.Down) Move(key == MenuKey.Down ? 1 : -1);
        else if (key == MenuKey.Accept) Selected.Press();
        else if (key == MenuKey.ResetRule)
        {
            if (Selected.Dial is not { } dial) return;
            Settings[dial] = dial.Initial;
        }
        else if (Selected.Adjustable) Selected.Adjust(key == MenuKey.Right ? 1 : -1);
        else return;
        if (wasPaused && Page == MenuPage.Play)
        {
            (heldOne, heldTwo) = (one, two);
            blockedFire |= fire;
        }
        Click?.Invoke();
    }

    private void Move(int step) => Focus((Cursor + step + items.Count) % items.Count);

    public void Focus(int index, bool click = false)
    {
        if ((uint)index >= items.Count) throw new ArgumentOutOfRangeException(nameof(index));
        if (Cursor == index) return;
        digits = 0;
        Cursor = index;
        var (count, slots) = MenuLayout.ScrollList(this);
        // Keep visible rows under the pointer. Only crossing an edge moves the list.
        if (index < count) FirstVisible = Math.Clamp(FirstVisible, index - slots + 1, index);
        if (click) Click?.Invoke();
    }

    internal void SelectLoadout(int choice)
    {
        if (Settings[Dial.Loadout] == choice) return;
        Settings[Dial.Loadout] = choice;
        Click?.Invoke();
    }

    public void TypeDigit(int digit)
    {
        if (digit is < 0 or > 9) throw new ArgumentOutOfRangeException(nameof(digit));
        if (Page != MenuPage.Map) return;
        Cursor = seedIndex;
        arena.SelectMap(digits == 0 ? digit : arena.Seed * 10 + digit);
        digits = (digits + 1) % 4;
        Click?.Invoke();
    }

    private void Roll()
    {
        int max = Generator.Remix.MaxSeed;
        int next = Random.Shared.Next(1, max + 1);
        arena.SelectMap(next == arena.Seed ? next % max + 1 : next);
    }

    private void StepSeed(int step)
    {
        int count = Generator.Remix.MaxSeed + 1;
        arena.SelectMap((arena.Seed + step + count) % count);
    }

    private static T Cycle<T>(T[] options, T current, int step) =>
        options[(Array.IndexOf(options, current) + step + options.Length) % options.Length];

    public void PlayFrame(float elapsed, Controls one, Controls two)
    {
        if (Page != MenuPage.Play) return;
        one = AfterMenu(one, ref heldOne);
        two = AfterMenu(two, ref heldTwo);
        pendingOne = Sample(one, pendingOne, Match.One.Previous);
        pendingTwo = Sample(two, pendingTwo, Match.Two.Previous);
        remaining += elapsed;
        while (remaining >= Duel.Step)
        {
            remaining -= Duel.Step;
            Step(pendingOne ?? one, pendingTwo ?? two);
        }
    }

    // Retain presses until the first step, but use live movement, glide and held aim.
    private static Controls Sample(Controls input, Controls? pending, Controls previous)
    {
        var last = pending ?? previous;
        return input with
        {
            JumpTap = pending?.JumpTap == true || input.Jump && !last.Jump,
            DashTapMove = pending?.DashTapMove ?? (input.Dash && !last.Dash ? input.Move : null),
            // Only a press from rest can be a tap. Re-pressing during a hold must not hide its release.
            FirePressAim = pending?.FirePressAim ?? (input.Fire && !previous.Fire ? input.Aim : null),
            FireReleased = pending?.FireReleased == true || last.Fire && !input.Fire
        };
    }

    public void Tick(Controls one, Controls two)
    {
        if (Page is not (MenuPage.Play or MenuPage.Fighters)) return;
        Step(AfterMenu(one, ref heldOne), AfterMenu(two, ref heldTwo));
    }

    private void Step(Controls one, Controls two)
    {
        pendingOne = pendingTwo = null;
        Match.Tick(one, two);
        if (Match.Phase == Phase.Won) Show(MenuPage.Finish);
        else if (Page == MenuPage.Fighters && Match.Phase != Phase.Select)
        {
            history.Clear();
            Show(MenuPage.Play);
        }
    }

    // Only suppress the button that closed the menu, and only until its first release.
    private static Controls AfterMenu(Controls input, ref Controls held)
    {
        if (held == default) return input;
        held = new(Jump: held.Jump && input.Jump, Fire: held.Fire && input.Fire, Dash: held.Dash && input.Dash);
        return input with { Jump = input.Jump && !held.Jump, Fire = input.Fire && !held.Fire, Dash = input.Dash && !held.Dash };
    }

    public void Pause()
    {
        if (Page != MenuPage.Play) return;
        Match.SetPaused(true);
        Show(MenuPage.Pause);
    }

    private void Resume()
    {
        Match.SetPaused(false);
        Show(MenuPage.Play);
    }

    private void Home()
    {
        Match.ChooseAgain(resetSides: true);
        history.Clear();
        Show(MenuPage.Home);
    }

    private void Start(CpuRow? cpu, bool rematch = false)
    {
        heldOne = heldTwo = default;
        Match.Configure(Settings, cpu, cpu == null ? null : Rival);
        if (Page is MenuPage.Home or MenuPage.Cpu) Open(MenuPage.Fighters);
        else Show(MenuPage.Fighters);
        if (rematch) Tick(new(Fire: true), new(Fire: true));
    }

    private void Open(MenuPage page, int index = 0)
    {
        history.Push((Page, Cursor, FirstVisible));
        Show(page, index);
    }

    private void Back()
    {
        var previous = history.Pop();
        Show(previous.Page, previous.Cursor, previous.FirstVisible);
    }

    private void Show(MenuPage page, int index = 0, int firstVisible = 0)
    {
        remaining = 0;
        pendingOne = pendingTwo = null;
        Page = page;
        Cursor = index;
        FirstVisible = firstVisible;
        items.Clear();
        void Add(ChoiceRow row, Action press, Func<string>? value = null, Action<int>? adjust = null) =>
            items.Add(new(row.Name, row.Hint, press, value, adjust, choice: row));
        switch (page)
        {
            case MenuPage.Home:
                Add(Choice.Solo, () => Open(MenuPage.Cpu, Array.IndexOf(Cpu.All, Difficulty)),
                    () => Difficulty.Name, step => Difficulty = Cycle(Cpu.All, Difficulty, step));
                Add(Choice.Local, () => Start(null));
                Add(Choice.Layout, () => Open(MenuPage.Map), SeedCode, StepSeed);
                Add(Choice.Settings, () => Open(MenuPage.Settings));
                Add(Choice.Controls, () => Open(MenuPage.Help));
                if (CanBack) Add(Choice.Quit, () => Open(MenuPage.Quit));
                break;
            case MenuPage.Cpu:
                foreach (var level in Cpu.All)
                    items.Add(new(level.Name, level.Hint, () => { Difficulty = level; Start(level); }, null, null));
                void SwitchRival(int step) => Rival = Cycle(Fighter.All, Rival, step);
                Add(Choice.Rival, () => SwitchRival(1), () => Rival.Name, SwitchRival);
                break;
            case MenuPage.Map:
                Add(Choice.Roll, Roll);
                seedIndex = items.Count;
                Add(Choice.Seed, Back, SeedCode, StepSeed);
                Add(Choice.Original, () => arena.SelectMap(0));
                Add(Choice.Done, Back);
                break;
            case MenuPage.Pause:
            case MenuPage.Finish:
                if (page == MenuPage.Pause) Add(Choice.Resume, Resume);
                Add(page == MenuPage.Pause ? Choice.Restart : Choice.Rematch, () => Start(Match.Opponent, true));
                if (page == MenuPage.Finish) Add(Choice.Shuffle, () => { Roll(); Start(Match.Opponent, true); });
                Add(Choice.Picks, () => Start(Match.Opponent));
                Add(Choice.Settings, () => Open(MenuPage.Settings));
                if (page == MenuPage.Pause) Add(Choice.Controls, () => Open(MenuPage.Help));
                Add(Choice.Home, Home);
                break;
            case MenuPage.Settings:
                foreach (var group in Category.All)
                {
                    items.Add(new(group.Name, group.Hint, () =>
                    {
                        Section = group;
                        Open(MenuPage.Rules);
                    }, () =>
                    {
                        int n = Dial.All.Count(d => d.Group == group && Settings[d] != d.Initial);
                        return n > 0 ? $"{n} changed" : "";
                    }, null, group: group));
                }
                Add(Choice.Audio, () => Muted = !Muted, () => Muted ? "Off" : "On", step => Muted = step < 0);
                Add(Choice.Window, () => Fullscreen = !Fullscreen, () => Fullscreen ? "On" : "Off", step => Fullscreen = step > 0);
                Add(Choice.Reset, () => Open(MenuPage.Reset));
                break;
            case MenuPage.Rules:
                foreach (var dial in Dial.All.Where(d => d.Group == Section))
                    items.Add(new(dial.Label, dial.Hint, Back,
                        () => RuleValue(dial, Settings[dial]), step => Settings.Nudge(dial, step), dial));
                break;
            case MenuPage.Reset:
                Add(Choice.Cancel, Back);
                Add(Choice.Reset, () => { Settings.Reset(); Back(); });
                break;
            case MenuPage.Help:
                foreach (var tip in Guide.All)
                    items.Add(new(tip.Name, tip.Hint, () => Move(1), null, Move));
                break;
            case MenuPage.Quit:
                Add(Choice.Cancel, Back);
                Add(Choice.Quit, () => ExitRequested = true);
                break;
        }
    }
}
