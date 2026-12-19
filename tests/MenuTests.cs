using System.Numerics;
using RicochetPost;
using Xunit;
using static RicochetPost.Sheets;

public class MenuTests
{
    private readonly Arena arena = Arena.Load(GameFiles.Open([]));

    [Fact]
    public void PlayTipsCycleInBothDirectionsAndReturnToTheCallingMenu()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Controls.Name);
        Assert.Equal(Guide.Aim.Name, menu.Selected.Name);
        menu.Navigate(MenuKey.Left);
        Assert.Equal(Guide.Score.Name, menu.Selected.Name);
        menu.Navigate(MenuKey.Accept);
        Assert.Equal(Guide.Aim.Name, menu.Selected.Name);
        menu.Navigate(MenuKey.Right);
        Assert.Equal(Guide.Wrap.Name, menu.Selected.Name);
        menu.Navigate(MenuKey.Back);
        Assert.Equal(Choice.Controls.Name, menu.Selected.Name);
    }

    [Fact]
    public void SoloArrowsSetTheDifficultyThatOpensAndStarts()
    {
        var menu = new GameMenu(arena);
        menu.Navigate(MenuKey.Left);
        Assert.Equal(Cpu.Cracked.Name, menu.Selected.Value);
        MenuInput.Point(menu, new(620, 234), click: true);
        Assert.Equal(Cpu.Easy.Name, menu.Selected.Value);
        MenuInput.Point(menu, new(428, 234), click: true);
        menu.Navigate(MenuKey.Accept);
        Assert.Equal(Cpu.Cracked.Name, menu.Selected.Name);
        menu.Navigate(MenuKey.Accept);
        Assert.Equal(Cpu.Cracked, menu.Match.Opponent);
    }

    [Fact]
    public void MapArrowsStepButTheValueAndPostcardOpenTheMap()
    {
        var menu = new GameMenu(arena);
        MenuInput.Point(menu, new(428, 473), click: true);
        Assert.Equal(Generator.Remix.MaxSeed, arena.Seed);
        Assert.Equal("9999", menu.Selected.Value);
        MenuInput.Point(menu, new(620, 473), click: true);
        Assert.Equal(0, arena.Seed);
        Assert.Equal("0000", menu.Selected.Value);
        Assert.Equal("DISPATCH YARD", menu.MapName);
        MenuInput.Point(menu, new(522, 473), click: true);
        Assert.Equal(MenuPage.Map, menu.Page);
        MenuInput.Point(menu, new(1460, 846), click: true);
        Assert.Equal(Choice.Layout.Name, menu.Selected.Name);
        MenuInput.Point(menu, new(1100, 426), click: true);
        Assert.Equal(MenuPage.Map, menu.Page);
        Assert.Equal(0, arena.Seed);
    }

    [Fact]
    public void BackFromFighterSelectReturnsToTheChoiceThatOpenedIt()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Local.Name);
        menu.Navigate(MenuKey.Back);
        Assert.Equal(MenuPage.Home, menu.Page);
        Assert.Equal(Choice.Local.Name, menu.Selected.Name);

        Choose(menu, Choice.Solo.Name);
        Choose(menu, Choice.Rival.Name);
        var rival = menu.Rival;
        Choose(menu, Cpu.Hard.Name);
        menu.Navigate(MenuKey.Back);
        Assert.Equal(MenuPage.Cpu, menu.Page);
        Assert.Equal(Cpu.Hard.Name, menu.Selected.Name);
        Assert.Equal(rival, menu.Rival);
        menu.Navigate(MenuKey.Back);
        Assert.Equal(MenuPage.Home, menu.Page);
        Assert.Equal(Choice.Solo.Name, menu.Selected.Name);
    }

    [Fact]
    public void ScrollingSettingsKeepsThePointedGroupStableAcrossBackAndLeavesSoundInReach()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Settings.Name);
        var last = Category.All[^1];
        Focus(menu, last.Name);
        MenuInput.Point(menu, new(219, 181), click: false);
        string top = menu.Selected.Name;
        Assert.NotEqual(Category.All[0].Name, top);
        MenuInput.Point(menu, new(219, 181), click: true);
        Assert.Equal(MenuPage.Rules, menu.Page);
        Assert.Equal(top, menu.Section.Name);
        menu.Navigate(MenuKey.Back);
        MenuInput.Point(menu, new(219, 477), click: false);
        Assert.Equal(last.Name, menu.Selected.Name);
        MenuInput.Point(menu, new(545, 577), click: true);
        Assert.True(menu.Muted);
        MenuInput.Point(menu, new(740, 577), click: true);
        Assert.False(menu.Muted);
    }

    [Fact]
    public void ConfirmKeepsEditsAndReturnsToTheSelectedRuleGroup()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Settings.Name);
        Choose(menu, Category.Match.Name);
        Focus(menu, Dial.Lives.Label);
        menu.Navigate(MenuKey.Right);
        menu.Navigate(MenuKey.Accept);
        Assert.Equal(MenuPage.Settings, menu.Page);
        Assert.Equal(Category.Match.Name, menu.Selected.Name);

        menu.Navigate(MenuKey.Accept);
        Assert.Equal(MenuPage.Rules, menu.Page);
        Assert.Equal(2, menu.Settings[Dial.Lives]);
    }

    [Fact]
    public void ClickingTheRotatedLoadoutWheelPicksEachDisplayedMarkOnce()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Settings.Name);
        Choose(menu, Category.Arsenal.Name);
        int clicks = 0;
        menu.Click += () => clicks++;

        // Moving from Weapon types to Rime crosses Starting Bouncers.
        Assert.False(MenuInput.Point(menu, new(600, 240), click: false));
        Assert.True(MenuInput.Point(menu, new(1468, 382), click: true));
        Assert.Equal(Loadout.RimeOnly, (Loadout)menu.Settings[Dial.Loadout]);
        Assert.Equal(1, clicks);
        // The same spot now shows Drill.
        Assert.True(MenuInput.Point(menu, new(1468, 382), click: true));
        Assert.Equal(Loadout.DrillOnly, (Loadout)menu.Settings[Dial.Loadout]);
        Assert.True(MenuInput.Point(menu, new(1395, 458), click: true));
        Assert.Equal(Loadout.Mixed, (Loadout)menu.Settings[Dial.Loadout]);
        Assert.Equal(3, clicks);
        Assert.Equal(MenuPage.Rules, menu.Page);
        Assert.Equal(Dial.Loadout, menu.Selected.Dial);
    }

    [Fact]
    public void LoadoutWheelIgnoresHoverGapsAndClicksOnOtherRules()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Settings.Name);
        Choose(menu, Category.Arsenal.Name);
        int clicks = 0;
        menu.Click += () => clicks++;

        Assert.False(MenuInput.Point(menu, new(1468, 382), click: false));
        Assert.False(MenuInput.Point(menu, new(1213, 312), click: true)); // Center label
        Assert.False(MenuInput.Point(menu, new(1150, 125), click: true)); // Between Hook and MIX
        Assert.False(MenuInput.Point(menu, new(1500, 412), click: true)); // Outside Rime's circle
        Assert.True(MenuInput.Point(menu, new(1213, 118), click: true)); // Already selected
        Assert.Equal(0, clicks);

        Assert.True(MenuInput.Point(menu, new(245, 260), click: true));
        Assert.False(MenuInput.Point(menu, new(1468, 382), click: true));
        Assert.Equal(Dial.StartingAmmo, menu.Selected.Dial);
        Assert.Equal(0, menu.Settings.Changed);
    }

    [Fact]
    public void PausedLoadoutClickEquipsBothPlayersOnRestartButNotResume()
    {
        var menu = LocalFight();
        menu.Pause();
        Choose(menu, Choice.Settings.Name);
        Choose(menu, Category.Arsenal.Name);
        Assert.True(MenuInput.Point(menu, new(943, 288), click: true));
        Assert.Equal(Loadout.ClusterOnly, (Loadout)menu.Settings[Dial.Loadout]);
        Assert.True(menu.Match.Paused);
        Assert.True(MenuInput.Point(menu, new(854, 846), click: true));
        Assert.Equal(MenuPage.Settings, menu.Page);
        menu.Navigate(MenuKey.Back);
        Choose(menu, Choice.Resume.Name);
        Assert.Equal((Weapon.Blaster, Weapon.Blaster), (menu.Match.One.CurrentWeapon, menu.Match.Two.CurrentWeapon));

        menu.Pause();
        Choose(menu, Choice.Restart.Name);
        Assert.Equal((Weapon.Cluster, Weapon.Cluster), (menu.Match.One.CurrentWeapon, menu.Match.Two.CurrentWeapon));
    }

    [Fact]
    public void PointerCanScrollToTheLastRuleAndEditOnlyThatRow()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Settings.Name);
        Choose(menu, Category.Bouncer.Name);
        var last = menu.Items[^1].Dial!.Value;
        Assert.True(MenuInput.Point(menu, new(810, 727), click: true));
        for (int i = 0; i < menu.Items.Count && menu.Selected.Dial != last; i++)
            MenuInput.Point(menu, new(810, 727), click: true);
        Assert.Equal(last, menu.Selected.Dial);
        Assert.False(MenuInput.Point(menu, new(810, 727), click: true));
        MenuInput.Point(menu, new(last.Initial == last.Max ? 490 : 740, 727), click: true);
        Assert.NotEqual(last.Initial, menu.Settings[last]);
        Assert.Equal(1, menu.Settings.Changed);
        Assert.True(MenuInput.Point(menu, new(245, 727), click: true));
        Assert.Equal(last, menu.Selected.Dial);
        Assert.NotEqual(last.Initial, menu.Settings[last]);
        menu.Navigate(MenuKey.Down);
        Assert.Equal(menu.Items[0], menu.Selected);
        Assert.False(MenuInput.Point(menu, new(810, 181), click: true));
    }

    [Fact]
    public void PointerResetsOnlyTheFocusedRuleAndCanKeepTheOtherEdit()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Settings.Name);
        Choose(menu, Category.Match.Name);
        MenuInput.Point(menu, new(740, 182), click: true);
        MenuInput.Point(menu, new(740, 260), click: true);
        MenuInput.Point(menu, new(619, 182), click: true);
        Assert.Equal(Dial.Target, menu.Selected.Dial);
        Assert.Equal(2, menu.Settings.Changed);

        Assert.True(MenuInput.Point(menu, new(1150, 846), click: true));
        Assert.Equal(Dial.Target.Initial, menu.Settings[Dial.Target]);
        Assert.Equal(2, menu.Settings[Dial.Lives]);
        Assert.Equal(0, arena.Seed);
        Assert.True(MenuInput.Point(menu, new(854, 846), click: true));
        Assert.Equal(MenuPage.Settings, menu.Page);
        Assert.False(MenuInput.Point(menu, new(1150, 846), click: true));
        Assert.Equal(2, menu.Settings[Dial.Lives]);
    }

    [Fact]
    public void HoldingAnArrowSetsSoundAndFullscreenOnceInsteadOfFlippingThem()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Settings.Name);
        foreach (var toggle in new[] { Choice.Window, Choice.Audio })
        {
            Focus(menu, toggle.Name);
            for (int i = 0; i < 4; i++)
            {
                menu.Navigate(MenuKey.Right);
                Assert.Equal("On", menu.Selected.Value);
            }
            for (int i = 0; i < 4; i++)
            {
                menu.Navigate(MenuKey.Left);
                Assert.Equal("Off", menu.Selected.Value);
            }
            menu.Navigate(MenuKey.Accept);
            Assert.Equal("On", menu.Selected.Value);
        }
    }

    private GameMenu LastCountdownStep(Loadout loadout)
    {
        var menu = new GameMenu(arena);
        menu.Settings[Dial.Loadout] = (int)loadout;
        Choose(menu, Choice.Local.Name);
        menu.Tick(new(Fire: true), new(Fire: true));
        for (int i = 0; i < 3 * Motion.Arena.TickHz && menu.Match.Timer > Duel.Step; i++)
            menu.Tick(default, default);
        Assert.Equal(Phase.Countdown, menu.Match.Phase);
        return menu;
    }

    private GameMenu LocalFight(Loadout loadout = Loadout.Mixed)
    {
        var menu = LastCountdownStep(loadout);
        menu.Tick(default, default);
        Assert.Equal(Phase.Fight, menu.Match.Phase);
        return menu;
    }

    [Theory]
    [InlineData(0.0085f, 1)]
    [InlineData(0.0087f, 2)]
    public void MovementTapsBetweenTicksReachTheFirstStepWithTheOriginalDashDirection(float release, int ticks)
    {
        var menu = LocalFight();
        var dash = new Controls(Move: -1, Dash: true);
        var jump = new Controls(Jump: true);
        var reverse = new Controls(Move: 1);
        menu.PlayFrame(0.008f, dash, jump);
        Assert.False(menu.Match.One.Dashing);
        Assert.True(menu.Match.Two.Grounded);
        menu.PlayFrame(release, reverse, default);

        var aligned = LocalFight();
        aligned.Tick(dash, jump);
        if (ticks == 2) aligned.Tick(reverse, default);
        Assert.Equal(aligned.Match.One.Position, menu.Match.One.Position);
        Assert.Equal(aligned.Match.Two.Position, menu.Match.Two.Position);
    }

    [Fact]
    public void ReleasingBetweenStepsRearmsTheAirJumpAndFiresOneAimedTap()
    {
        var menu = LocalFight();
        var jump = new Controls(Jump: true);
        menu.PlayFrame(Duel.Step, default, jump);
        menu.PlayFrame(0.008f, default, new(Aim: -Vector2.UnitY, Fire: true));
        Assert.Empty(menu.Match.Shots);
        menu.PlayFrame(0.0085f, default, jump);
        Assert.True(menu.Match.Two.AirJumped);
        var shot = Assert.Single(menu.Match.Shots);
        Assert.Same(menu.Match.Two, shot.Owner);
        Assert.Equal(-Vector2.UnitY * menu.Match.Round.BaseWeapon.Speed, shot.Velocity);
    }

    [Fact]
    public void ABlockedTapCannotWaitForTheSecondStepToRecharge()
    {
        var menu = LocalFight();
        var fire = new Controls(Fire: true);
        menu.PlayFrame(Duel.Step, fire, default);
        menu.PlayFrame(Duel.Step, default, fire);
        for (int i = 0; i < 26; i++) menu.PlayFrame(Duel.Step, default, default);

        // Stock Blaster is ready after 28 steps. P2 is one step behind.
        menu.PlayFrame(0.008f, fire, fire);
        menu.PlayFrame(0.0087f, default, default);
        Assert.Equal(3, menu.Match.Shots.Count);
        var shot = menu.Match.Shots[^1];
        Assert.Same(menu.Match.One, shot.Owner);
        Assert.Equal(2 * Duel.Step, shot.Age);
        menu.PlayFrame(Duel.Step, default, default);
        Assert.Equal(3, menu.Match.Shots.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACountdownTapExpiresOnTheFirstStepEvenIfItIsScripted(bool scripted)
    {
        var menu = LastCountdownStep(Loadout.Mixed);
        menu.PlayFrame(0.003f, new(Fire: true), default);
        menu.PlayFrame(0.003f, default, default);
        if (scripted) menu.Tick(default, default);
        else menu.PlayFrame(0.003f, default, default);
        Assert.Equal(Phase.Fight, menu.Match.Phase);

        menu.PlayFrame(Duel.Step, default, default);
        Assert.Empty(menu.Match.Shots);
    }

    [Fact]
    public void ACompletePinTapBeforeARepressFiresWeakWhileAnUnbrokenHoldTracks()
    {
        var menu = LocalFight(Loadout.PinOnly);
        var up = new Controls(Aim: -Vector2.UnitY, Fire: true);
        var right = new Controls(Aim: Vector2.UnitX, Fire: true);
        menu.PlayFrame(0.003f, up, up);
        menu.PlayFrame(0.003f, default, up);
        Assert.Empty(menu.Match.Shots);
        menu.PlayFrame(0.003f, right, right);

        var pin = Assert.Single(menu.Match.Shots);
        Assert.Same(menu.Match.One, pin.Owner);
        Assert.Equal(1, pin.Damage);
        Assert.Equal(-Vector2.UnitY, Vector2.Normalize(pin.Velocity));
        Assert.Equal(0, menu.Match.One.Charge);
        var aligned = LocalFight(Loadout.PinOnly);
        aligned.Tick(default, right);
        Assert.Equal(aligned.Match.Two.Charge, menu.Match.Two.Charge);
        Assert.Equal(Vector2.UnitX, menu.Match.Two.Aim);
    }

    [Theory]
    [InlineData(46, 1)]
    [InlineData(47, 2)]
    [InlineData(71, 2)]
    public void PinReleaseBeforeARepressKeepsItsSightAndChargeTier(int heldTicks, int damage)
    {
        var menu = LocalFight(Loadout.PinOnly);
        var right = new Controls(Aim: Vector2.UnitX, Fire: true);
        for (int i = 0; i < heldTicks; i++) menu.PlayFrame(Duel.Step, right, default);
        menu.PlayFrame(0.008f, default, default);
        menu.PlayFrame(0.0087f, new(Aim: -Vector2.UnitY, Fire: true), default);

        var pin = Assert.Single(menu.Match.Shots);
        Assert.Equal(damage, pin.Damage);
        Assert.Equal(Vector2.UnitX, Vector2.Normalize(pin.Velocity));
        Assert.Equal(2 * Duel.Step, pin.Age);
        Assert.Equal(0, menu.Match.One.Charge);
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(21, true)]
    public void AReleaseDuringDashOnlySplitsTheOwnersEligibleCluster(int heldTicks, bool split)
    {
        var menu = LocalFight(Loadout.ClusterOnly);
        var fire = new Controls(Fire: true);
        for (int i = 0; i < heldTicks; i++) menu.PlayFrame(Duel.Step, fire, fire);
        menu.PlayFrame(0.008f, new(Dash: true), fire);
        menu.PlayFrame(0.0087f, fire, fire);

        var game = menu.Match;
        Assert.True(game.One.Dashing);
        Assert.False(Assert.Single(game.Shots, s => s.Owner == game.Two).Fragment);
        var own = game.Shots.Where(s => s.Owner == game.One).ToArray();
        Assert.Equal(split ? 5 : 1, own.Length);
        Assert.All(own, s => Assert.Equal(split, s.Fragment));
    }

    [Fact]
    public void SprayStartsStraightAfterATapOrAnInterruptedHold()
    {
        var menu = LocalFight(Loadout.SprayOnly);
        var right = new Controls(Aim: Vector2.UnitX, Fire: true);
        menu.PlayFrame(Duel.Step / 2, right, right);
        menu.PlayFrame(Duel.Step / 2, default, right);
        menu.PlayFrame(Duel.Step / 2, right, default);
        menu.PlayFrame(Duel.Step / 2, right, right);
        for (int i = 0; i < 11; i++) menu.PlayFrame(Duel.Step, right, right);

        Assert.Equal(4, menu.Match.Shots.Count);
        Assert.All(menu.Match.Shots, shot => Assert.Equal(0, shot.Velocity.Y));
    }

    [Fact]
    public void PausingDiscardsTapsThatHaveNotReachedAStep()
    {
        var menu = LocalFight();
        menu.PlayFrame(0.008f, new(Jump: true, Fire: true), new(Dash: true));
        menu.Pause();
        menu.Navigate(MenuKey.Back);
        menu.PlayFrame(Duel.Step, default, default);
        Assert.True(menu.Match.One.Grounded);
        Assert.False(menu.Match.Two.Dashing);
        Assert.Empty(menu.Match.Shots);
    }

    [Theory]
    [InlineData(400, 250)]
    [InlineData(1400, 850)]
    public void ClickingOutOfPauseKeepsAHeldPinTracking(int x, int y)
    {
        var menu = LocalFight(Loadout.PinOnly);
        var held = new Controls(Aim: Vector2.UnitX, Fire: true);
        menu.PlayFrame(Duel.Step, held, default);
        var charge = menu.Match.One.Charge;
        menu.Pause();
        Assert.True(MenuInput.Point(menu, new(x, y), click: true));
        Assert.Equal(MenuPage.Play, menu.Page);

        Assert.Equal(FireButton.KeyOne, menu.FilterFire(FireButton.KeyOne | FireButton.Mouse));
        menu.PlayFrame(Duel.Step, held with { Aim = -Vector2.UnitY }, default);
        Assert.Empty(menu.Match.Shots);
        Assert.True(menu.Match.One.Charge > charge);
        Assert.Equal(-Vector2.UnitY, menu.Match.One.Aim);

        menu.Pause();
        menu.Navigate(MenuKey.Back);
        var active = menu.FilterFire(FireButton.Mouse);
        menu.PlayFrame(Duel.Step, new(Fire: active != FireButton.None), default);
        var pin = Assert.Single(menu.Match.Shots);
        Assert.Equal(-Vector2.UnitY, Vector2.Normalize(pin.Velocity));

        menu.FilterFire(FireButton.None);
        Assert.Equal(FireButton.Mouse, menu.FilterFire(FireButton.Mouse));
    }

    [Theory]
    [InlineData(MenuKey.Accept)]
    [InlineData(MenuKey.Back)]
    public void ResumeDoesNotSpendTheSameButtonPressInTheFight(MenuKey key)
    {
        var menu = LocalFight();
        var first = key == MenuKey.Accept ? new Controls(Fire: true) : new Controls(Dash: true);
        var second = key == MenuKey.Accept ? new Controls(Jump: true) : new Controls(Dash: true);
        menu.Pause();
        menu.Navigate(key, first, second);
        for (int i = 0; i < 10; i++) menu.Tick(first, second);
        Assert.Equal(MenuPage.Play, menu.Page);
        Assert.Empty(menu.Match.Shots);
        Assert.True(menu.Match.Two.Grounded);
        Assert.Equal(0, menu.Match.One.DashCooldown);
        Assert.Equal(0, menu.Match.Two.DashCooldown);

        menu.Tick(default, default);
        menu.Tick(first, second);
        if (key == MenuKey.Accept)
        {
            Assert.Single(menu.Match.Shots);
            Assert.True(menu.Match.Two.Velocity.Y < 0);
        }
        else Assert.True(menu.Match.One.Dashing && menu.Match.Two.Dashing);
    }

    [Fact]
    public void EveryRuleIsReachableAndPausedEditsWaitForARestart()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Settings.Name);
        foreach (var category in Category.All)
        {
            Choose(menu, category.Name);
            foreach (var dial in Dial.All.Where(d => d.Group == category))
            {
                Focus(menu, dial.Label);
                menu.Navigate(dial.Initial == dial.Max ? MenuKey.Left : MenuKey.Right);
                Assert.NotEqual(dial.Initial, menu.Settings[dial]);
                Assert.NotEmpty(menu.Selected.Value);
                menu.Navigate(MenuKey.ResetRule);
                Assert.Equal(dial.Initial, menu.Settings[dial]);
            }
            menu.Navigate(MenuKey.Back);
        }
        Choose(menu, Category.Match.Name);
        Focus(menu, Dial.Lives.Label);
        menu.Navigate(MenuKey.Right);
        menu.Navigate(MenuKey.Back);
        menu.Navigate(MenuKey.Back);
        Choose(menu, Choice.Local.Name);
        menu.Tick(new(Fire: true), new(Fire: true));
        Assert.Equal((2, 2), (menu.Match.One.Lives, menu.Match.Two.Lives));

        menu.Pause();
        Choose(menu, Choice.Settings.Name);
        Choose(menu, Choice.Reset.Name);
        Choose(menu, Choice.Reset.Name);
        menu.Navigate(MenuKey.Back);
        Assert.Equal(2, menu.Match.Round.Lives);
        Choose(menu, Choice.Restart.Name);
        Assert.Equal((1, 1), (menu.Match.One.Lives, menu.Match.Two.Lives));
    }

    [Fact]
    public void MapPreviewIsThePlayedLayoutAndRematchesCanKeepOrRerollIt()
    {
        var menu = new GameMenu(arena);
        Choose(menu, Choice.Layout.Name);
        Choose(menu, Choice.Roll.Name);
        Assert.NotEqual(0, arena.Seed);
        Focus(menu, Choice.Seed.Name);
        menu.TypeDigit(9);
        menu.TypeDigit(1);
        menu.TypeDigit(3);
        Assert.Equal(913, arena.Seed);
        var start = arena.Start(Seat.Two);
        Choose(menu, Choice.Done.Name);
        menu.Settings[Dial.Target] = 1;
        menu.Settings[Dial.Hearts] = 1;
        Choose(menu, Choice.Local.Name);
        menu.Tick(new(Fire: true), new(Fire: true));
        Assert.Equal(start, menu.Match.Two.Position);
        void Win()
        {
            for (int i = 0; i < 10 * Motion.Arena.TickHz && menu.Page == MenuPage.Play; i++)
                menu.Tick(new(Fire: true), default);
            Assert.Equal(MenuPage.Finish, menu.Page);
        }
        Win();
        Choose(menu, Choice.Rematch.Name);
        Assert.Equal(913, arena.Seed);
        Assert.Equal(0, menu.Match.One.Score);
        Assert.Equal(start, menu.Match.One.Position);
        Win();
        Choose(menu, Choice.Shuffle.Name);
        Assert.Equal(MenuPage.Play, menu.Page);
        Assert.NotEqual(913, arena.Seed);
        Assert.NotEqual(0, arena.Seed);
        Win();
        Choose(menu, Choice.Home.Name);
        Choose(menu, Choice.Local.Name);
        menu.Tick(new(Fire: true), new(Fire: true));
        Assert.Equal(arena.Start(Seat.One), menu.Match.One.Position);
        Assert.Equal(arena.Start(Seat.Two), menu.Match.Two.Position);
    }

    [Fact]
    public void SoloStartsAtTheMenuAndLeavingItRestoresTwoIndependentPlayers()
    {
        var menu = new GameMenu(arena);
        var ready = new Controls(Fire: true);
        menu.Tick(ready, ready);
        Assert.Equal(MenuPage.Home, menu.Page);
        menu.Navigate(MenuKey.Accept);
        Assert.Equal(MenuPage.Cpu, menu.Page);
        menu.Navigate(MenuKey.Down);
        menu.Navigate(MenuKey.Accept);
        Assert.Equal(MenuPage.Fighters, menu.Page);
        menu.Tick(ready, default);
        Assert.Equal(MenuPage.Play, menu.Page);
        Assert.Equal(Cpu.Hard, menu.Match.Opponent);
        menu.Navigate(MenuKey.Back);
        Assert.True(menu.Match.Paused);
        var atPause = menu.Match.Timer;
        menu.Tick(default, default);
        Assert.Equal(atPause, menu.Match.Timer);

        Choose(menu, Choice.Home.Name);
        Choose(menu, Choice.Local.Name);
        menu.Tick(ready, default);
        Assert.Null(menu.Match.Opponent);
        Assert.Equal(MenuPage.Fighters, menu.Page);
        menu.Tick(default, ready);
        Assert.Equal(Phase.Countdown, menu.Match.Phase);
        Assert.False(menu.Match.Paused);
    }

    private static void Focus(GameMenu menu, string name)
    {
        for (int i = 0; i < menu.Items.Count && menu.Selected.Name != name; i++) menu.Navigate(MenuKey.Down);
        Assert.Equal(name, menu.Selected.Name);
    }

    private static void Choose(GameMenu menu, string name)
    {
        Focus(menu, name);
        menu.Navigate(MenuKey.Accept);
    }
}
