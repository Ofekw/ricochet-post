using System.Numerics;
using RicochetPost;
using Xunit;
using static RicochetPost.Sheets;

public class DuelTests
{
    private readonly Arena arena = Arena.Load(GameFiles.Open([]));

    private Duel Start(GameSettings? settings = null, CpuRow? cpu = null, FighterRow? fighter = null)
    {
        var duel = new Duel(arena);
        if (settings != null) duel.Configure(settings, cpu, fighter);
        duel.Tick(new(Fire: true), new(Fire: true));
        for (int i = 0; i < 3 * Motion.Arena.TickHz && duel.Phase == Phase.Countdown; i++)
            duel.Tick(default, default);
        Assert.Equal(Phase.Fight, duel.Phase);
        return duel;
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(1, 0)]
    public void BothSeatsCanLockInTheSameFighterIndependently(int first, int second)
    {
        var duel = new Duel(arena);
        duel.Tick(new(Move: first), new(Move: second));
        duel.Tick(new(Fire: true), default);
        duel.Tick(new(Move: 1), default);
        Assert.True(duel.One.Ready);
        Assert.False(duel.Two.Ready);
        Assert.Equal(Phase.Select, duel.Phase);
        duel.Tick(default, new(Fire: true));
        Assert.Equal(Phase.Countdown, duel.Phase);
        Assert.Equal(first == 0 ? Fighter.Jazz : Fighter.Spaz, duel.One.Character);
        Assert.Equal(duel.One.Character, duel.Two.Character);
        Assert.NotEqual(duel.One.Position, duel.Two.Position);
    }

    [Fact]
    public void HoldingJumpGlidesWhileASecondPressGivesOnlyTheOtherCharacterLift()
    {
        var game = Start();
        var held = new Controls(Jump: true);
        for (int i = 0; i < Motion.Arena.TickHz / 3; i++) game.Tick(held, held);
        Assert.InRange(game.One.Velocity.Y, 1, 130);
        Assert.True(game.Two.Velocity.Y > 200);
        game.Tick(default, default);
        game.Tick(held, held);
        Assert.True(game.One.Velocity.Y >= 0);
        Assert.True(game.Two.Velocity.Y < -500);
        for (int i = 0; i < Motion.Arena.TickHz; i++) game.Tick(default, default);
        Assert.True(game.One.Grounded && game.Two.Grounded);
    }

    [Fact]
    public void ALastMomentJumpStartsOnGoWithoutSpendingTheAirMove()
    {
        var game = new Duel(arena);
        game.Tick(new(Fire: true), new(Fire: true));
        var jump = new Controls(Jump: true);
        for (int i = 0; i < 3 * Motion.Arena.TickHz && game.Timer > 0.04f; i++) game.Tick(default, default);
        game.Tick(jump, jump);
        for (int i = 0; i < Motion.Arena.TickHz && game.Phase == Phase.Countdown; i++) game.Tick(default, jump);
        game.Tick(default, jump);
        Assert.True(game.One.Velocity.Y < -900 && game.Two.Velocity.Y < -900);
        Assert.False(game.Two.AirJumped);
    }

    [Fact]
    public void BothPlayersCanRunOffTheirSideAndKeepMovingOnTheOppositeRunway()
    {
        var game = Start();
        bool left = false, right = false;
        for (int i = 0; i < 2 * Motion.Arena.TickHz; i++)
        {
            var one = game.One.Position;
            var two = game.Two.Position;
            game.Tick(new(Move: -1), new(Move: 1));
            if (game.One.Position.X - one.X > 1500)
            {
                Assert.InRange(game.One.Position.X, 835, 840);
                Assert.True(game.One.Grounded && game.One.Velocity.X < -400);
                left = true;
            }
            if (two.X - game.Two.Position.X > 1500)
            {
                Assert.InRange(game.Two.Position.X, -760, -755);
                Assert.True(game.Two.Grounded && game.Two.Velocity.X > 400);
                right = true;
            }
        }
        Assert.True(left && right, $"P1 ended at {game.One.Position}, P2 at {game.Two.Position}");
    }

    [Fact]
    public void AutoAimCanLandAShotThroughTheNearerScreenEdge()
    {
        var game = Start();
        for (int i = 0; i < 76; i++) game.Tick(new(Move: -1), new(Move: 1));
        for (int i = 0; i < 30; i++) game.Tick(default, default);
        game.Tick(default, new(Fire: true));
        Assert.True(Assert.Single(game.Shots).Velocity.X > 0);
        for (int i = 0; i < 28; i++) game.Tick(default, default);
        Assert.True(Assert.Single(game.Shots).Position.X < -600);
        for (int i = 0; i < 32; i++) game.Tick(default, default);
        Assert.Equal(Rules.Duel.Hearts - 1, game.One.Health);
        Assert.Empty(game.Shots);
    }

    [Theory]
    [InlineData(0, 76, 5)]
    [InlineData(5, 101, 7)]
    public void ReturningAClusterTransfersControlOfTheSplitAcrossTheSeam(int seed, int run, int count)
    {
        arena.SelectMap(seed);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.ClusterOnly });
        for (int i = 0; i < run; i++) game.Tick(new(Move: -1), new(Move: 1));
        for (int i = 0; i < 30; i++) game.Tick(default, default);
        var hold = new Controls(Fire: true);
        game.Tick(hold, default);
        var shell = Assert.Single(game.Shots);
        Assert.False(shell.Powered);
        for (int i = 0; i < 100 && Arena.Delta(shell.Position, game.Two.Position).Length() > 105; i++)
            game.Tick(hold, default);
        game.Tick(hold, new(Move: 1, Dash: true, Fire: true));
        for (int i = 0; i < 10 && !shell.Returned; i++) game.Tick(hold, hold);
        game.Tick(default, hold);
        Assert.Same(shell, Assert.Single(game.Shots));
        Assert.True(shell.Returned && shell.Wrapped);
        game.Tick(default, default);
        Assert.Equal(count, game.Shots.Count);
        Assert.All(game.Shots, shard =>
        {
            Assert.True(shard.Fragment && shard.Returned && shard.Wrapped && shard.Owner == game.Two);
            Assert.Equal(seed == 5 ? 2 : 1, shard.Damage);
        });
    }

    [Fact]
    public void AutoAimAccountsForBouncerDropOnBothOpeningLanes()
    {
        foreach (int seed in new[] { 0, 913 })
        {
            arena.SelectMap(seed);
            var game = new Duel(arena);
            game.Configure(new GameSettings { [Dial.Loadout] = (int)Loadout.BouncerOnly, [Dial.Target] = 1 });
            game.Tick(new(Fire: true), new(Fire: true));
            for (int i = 0; i < Motion.Arena.TickHz * 10 && game.Phase != Phase.Won; i++)
                game.Tick(new(Fire: true), default);
            Assert.Same(game.One, game.Winner);
            Assert.Equal(Weapon.Bouncer, game.Finisher?.Weapon);
        }
    }

    [Theory]
    [InlineData(0, 560, 500)]
    [InlineData(42, 760, 1000)]
    public void AutoAimCanLandASlowArcingShotAcrossTheOpeningLane(int seed, int speed, int drop)
    {
        arena.SelectMap(seed);
        var game = Start(new GameSettings { [Dial.BlasterSpeed] = speed, [Dial.BlasterGravity] = drop });
        game.Tick(new(Fire: true), default);
        for (int i = 0; i < 2 * Motion.Arena.TickHz && game.Shots.Count > 0; i++)
            game.Tick(default, default);
        Assert.Equal(game.Round.Hearts - game.Round.BaseWeapon.Damage, game.Two.Health);
    }

    [Fact]
    public void ATimedDashReturnsTheIncomingShotAndCannotBeSpammed()
    {
        var game = Start();
        game.Tick(new(Fire: true), default);
        for (int i = 0; i < 44; i++) game.Tick(default, default);
        var dash = new Controls(Move: -1, Dash: true);
        game.Tick(default, dash);
        for (int i = 0; i < 14; i++) game.Tick(default, default);
        var returned = Assert.Single(game.Shots);
        Assert.Same(game.Two, returned.Owner);
        Assert.True(returned.Velocity.X < 0);
        for (int i = 0; i < 8; i++) game.Tick(default, default);
        game.Tick(default, dash);
        Assert.False(game.Two.Dashing);
        for (int i = 0; i < 60; i++) game.Tick(default, default);
        Assert.Equal(Rules.Duel.Hearts, game.Two.Health);
        Assert.Equal(Rules.Duel.Hearts - 1, game.One.Health);
    }

    [Fact]
    public void DrillingDownOpensTheActualSpawnPlatformAndCarriesPlayerAndShotFromBottomToTop()
    {
        var game = Start();
        var floor = game.One.Position + Vector2.UnitY * 24;
        Assert.True(arena.Contact(floor, 2, false, out _));
        bool shotWrapped = false, fellThrough = false;
        for (int i = 0; i < 3 * Motion.Arena.TickHz; i++)
        {
            var before = game.One.Position;
            game.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
            shotWrapped |= game.Shots.Any(s => s.Position.Y < -300 && s.Velocity.Y > 0);
            if (before.Y - game.One.Position.Y < 850) continue;
            Assert.True(game.One.Velocity.Y > 0);
            Assert.InRange(game.One.Position.Y, -450, -440);
            fellThrough = true;
            break;
        }
        Assert.False(arena.Contact(floor, 2, false, out _));
        Assert.True(shotWrapped && fellThrough, $"Shot crossed: {shotWrapped}, player: {game.One.Position}");
        for (int i = 0; i < 10 * Motion.Arena.TickHz && game.Phase == Phase.Fight; i++)
            game.Tick(new(Fire: true), default);
        Assert.Equal(Phase.Point, game.Phase);
        Assert.False(arena.Contact(floor, 2, false, out _));
        for (int i = 0; i < 2 * Motion.Arena.TickHz && game.Phase == Phase.Point; i++)
            game.Tick(default, default);
        Assert.Equal(Phase.Countdown, game.Phase);
        Assert.True(arena.Contact(floor, 2, false, out _));
    }

    [Fact]
    public void DrillingAnOpenShaftStillLeavesASolidLandingAfterWrap()
    {
        var game = Start();
        for (int tick = 0; tick < 180; tick++) game.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
        int laps = 0;
        for (int tick = 0; tick < 5 * Motion.Arena.TickHz; tick++)
        {
            var before = game.One.Position.Y;
            game.Tick(default, default);
            if (before - game.One.Position.Y > 800) laps++;
        }
        Assert.True(game.One.Grounded && laps <= 1, $"No stable landing: {laps} laps, last position {game.One.Position}.");
    }

    [Fact]
    public void GlidingIntoANarrowNotchStillLetsYouWalkBackOut()
    {
        arena.SelectMap(799);
        var game = Start();
        var player = game.One;
        void Hold(int ticks, Controls input)
        {
            for (int i = 0; i < ticks; i++)
            {
                game.Tick(input, default);
                Assert.False(arena.Contact(player.Position, Motion.Arena.Radius, false, out _));
            }
        }

        // Drop through the west shaft, then glide into the gap beside the central prize.
        Hold(58, new(1));
        Hold(160, new(-1));
        Hold(161, new(1, Jump: true));
        var lip = player.Position;
        Assert.InRange(lip.X, -60, -20);
        Assert.True(player.Grounded);
        Assert.True(arena.Contact(lip + Vector2.UnitX * 0.1f, Motion.Arena.Radius, false, out var wall));
        Assert.True(wall.Normal.X < -0.99f);
        Assert.True(arena.Contact(lip + Vector2.UnitY * 0.1f, Motion.Arena.Radius, false, out var floor));
        Assert.True(floor.Normal.Y < -Motion.Arena.GroundSlope);

        Hold(48, new(-1));
        Assert.Equal(0, player.DashCooldown);
        Assert.True(player.Grounded && player.Position.X < lip.X - 2 * Motion.Arena.Radius,
            $"Reversed from {lip} to {player.Position}");
    }

    [Fact]
    public void BothFightersCanBackOutAfterDashingIntoANarrowHoleAboveSteel()
    {
        arena.SelectMap(3573);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.ClusterOnly });
        void Tick(int inward, bool fire = false, bool dash = false) =>
            game.Tick(new(-inward, new(-1, 0.2f), Fire: fire, Dash: dash),
                      new(inward, new(1, 0.2f), Fire: fire, Dash: dash));

        // Wrap onto opposite catches and cut a two-cell opening, narrower than a fighter.
        for (int i = 0; i < 175; i++) Tick(-1);
        for (int i = 0; i < 53; i++) Tick(1, fire: i == 46);
        var east = game.One.Position;
        var west = game.Two.Position;
        Assert.True(east.Y < -300 && west.Y < -300);
        for (int i = 0; i < 45; i++)
        {
            Tick(1, dash: i == 0);
            Assert.False(arena.Contact(game.One.Position, Motion.Arena.Radius, false, out _));
            Assert.False(arena.Contact(game.Two.Position, Motion.Arena.Radius, false, out _));
        }
        var eastEdge = Arena.Origin.X + Landing.EastCatch.X;
        var westEdge = Arena.Origin.X + Landing.WestCatch.X + Landing.WestCatch.Width;
        Assert.InRange(game.One.Position.X, eastEdge, eastEdge + Motion.Arena.Radius);
        Assert.InRange(game.Two.Position.X, westEdge - Motion.Arena.Radius, westEdge);

        for (int i = 0; i < 42; i++) Tick(-1);
        Assert.True(game.One.Position.X > east.X && game.Two.Position.X < west.X,
            $"After reversing: P1 {game.One.Position}, P2 {game.Two.Position}");
    }

    [Theory]
    [InlineData(106, 1080, false)]
    [InlineData(108, 1680, false)]
    [InlineData(109, 1680, true)]
    public void ABlockedDashOnlyRestoresJumpsAfterALanding(int flightTicks, int speed, bool landed)
    {
        arena.SelectMap(3573);
        var game = Start(new GameSettings { [Dial.DashSpeed] = speed });
        var player = game.Two;
        for (int i = 0; i < 175; i++) game.Tick(default, new(Move: -1));
        for (int i = 0; i < 47; i++) game.Tick(default, new(Move: 1, Aim: new(1, 0.2f), Fire: i == 46));

        // Spend both jumps, then dash into the cut just before or just after touching steel.
        for (int i = 0; i < flightTicks; i++) game.Tick(default, new(Jump: i is 0 or 2));
        Assert.Equal(!landed, player.AirJumped);
        for (int i = 0; i < 17; i++) game.Tick(default, new(Move: 1, Dash: i == 0));
        Assert.Equal(landed, arena.Contact(player.Position + Vector2.UnitY, Motion.Arena.Radius, false, out _));
        Assert.Equal(landed, player.Grounded);
        Assert.Equal(!landed, player.AirJumped);

        game.Tick(default, new(Move: -1, Jump: true));
        Assert.Equal(landed, player.Velocity.Y < 0);
    }

    [Theory]
    [InlineData(Loadout.BlasterOnly)]
    [InlineData(Loadout.BouncerOnly)]
    public void TheSmallestDigSettingChipsTheRunwayAndZeroLeavesItIntact(Loadout loadout)
    {
        arena.SelectMap(1);
        var hole = loadout == Loadout.BlasterOnly ? Dial.BlasterHole : Dial.BouncerHole;
        foreach (float radius in new[] { 0, hole.Step })
        {
            var game = Start(new GameSettings { [Dial.Loadout] = (int)loadout, [hole] = radius });
            var tile = game.One.Position + Vector2.UnitY * (Motion.Arena.Radius + 5);
            Assert.True(arena.Contact(tile, 1, false, out _));
            game.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
            for (int i = 0; i < 8; i++) game.Tick(default, default);
            Assert.Equal(radius == 0, arena.Contact(tile, 1, false, out _));
        }
    }

    [Fact]
    public void LoadoutAndPickupTimingBelongToTheCurrentMatchOnly()
    {
        var game = new Duel(arena);
        var settings = new GameSettings
        {
            [Dial.Loadout] = (int)Loadout.BouncerOnly,
            [Dial.BouncerSpeed] = 625,
            [Dial.ShieldDelay] = 1,
            [Dial.ShieldRate] = 2
        };
        game.Configure(settings);
        game.Tick(new(Fire: true), new(Fire: true));
        for (int i = 0; i < 3 * Motion.Arena.TickHz && game.Phase == Phase.Countdown; i++) game.Tick(default, default);

        game.Tick(new(Fire: true), default);
        Assert.Equal(625, Assert.Single(game.Shots).Weapon.Speed);
        Assert.False(game.Available(Pickup.Ammo));
        Assert.False(game.Available(Pickup.Shield));
        for (int i = 0; i < Motion.Arena.TickHz; i++) game.Tick(default, default);
        Assert.True(game.Available(Pickup.Shield));
        for (int i = 0; i < Motion.Arena.TickHz * 2 && game.One.Shield == 0; i++)
            game.Tick(new(Move: game.One.Position.X < 12 ? 1 : 0), default);
        Assert.True(game.One.Shield > 0);
        Assert.False(game.Available(Pickup.Shield));
        for (int i = 0; i < Motion.Arena.TickHz * 2 + 4; i++) game.Tick(new(Move: 1), default);
        Assert.True(game.Available(Pickup.Shield));

        var other = Start();
        other.Tick(new(Fire: true), default);
        Assert.Equal(Weapon.Blaster, Assert.Single(other.Shots).Weapon);
        Assert.True(other.Available(Pickup.Ammo));
    }

    [Fact]
    public void SoloTakesOnlyOneReadyPressAndEachCpuCanScoreOnBothMaps()
    {
        foreach (var difficulty in Cpu.All)
        foreach (var fighter in Fighter.All)
        foreach (int seed in new[] { 0, 1, 26, 42, 913, 9999 })
        {
            arena.SelectMap(seed);
            var game = new Duel(arena);
            game.Configure(new GameSettings { [Dial.Target] = 1 }, difficulty, fighter);
            game.Tick(new(Fire: true), default);
            Assert.Equal(Phase.Countdown, game.Phase);
            Assert.Equal(fighter, game.Two.Character);
            bool moved = false;
            for (int i = 0; i < 30 * Motion.Arena.TickHz && game.Phase != Phase.Won; i++)
            {
                game.Tick(default, new(Back: true));
                moved |= Math.Abs(game.Two.Velocity.X) > 100;
            }
            Assert.True(moved && game.Winner == game.Two,
                $"{difficulty.Name} {fighter.Name} on {seed}: {game.One.Health} HP left at {game.One.Position}, CPU at {game.Two.Position}");
        }
    }

    [Fact]
    public void CpuCanFinishAPointWithoutDiggingThroughCover()
    {
        var settings = new GameSettings
        {
            [Dial.Target] = 1,
            [Dial.Loadout] = (int)Loadout.BlasterOnly,
            [Dial.BlasterHole] = 0,
            [Dial.ShieldRate] = 0
        };
        foreach (int seed in new[] { 913, 0, 4, 24, 43 })
        foreach (var difficulty in Cpu.All)
        foreach (var fighter in Fighter.All)
        {
            arena.SelectMap(seed);
            var game = Start(settings, difficulty, fighter);
            for (int i = 0; i < 30 * Motion.Arena.TickHz && game.Phase != Phase.Won; i++)
                game.Tick(default, default);
            Assert.True(game.Winner == game.Two,
                $"{difficulty.Name} {fighter.Name} stalled on {seed} at {game.Two.Position}, facing {game.One.Position}.");
        }
    }

    [Fact]
    public void AnExtraLifeRestartsTheFighterBeforeAwardingTheLastKnockout()
    {
        var game = new Duel(arena);
        var options = new GameSettings { [Dial.Lives] = 2, [Dial.Hearts] = 1, [Dial.Target] = 1 };
        game.Configure(options);
        game.Tick(new(Fire: true), new(Fire: true));
        for (int i = 0; i < 5 * Motion.Arena.TickHz && game.Phase != Phase.Respawn; i++)
            game.Tick(new(Fire: true), default);
        Assert.Equal(Phase.Respawn, game.Phase);
        Assert.Null(game.Finisher);
        Assert.Equal((2, 1, 0), (game.One.Lives, game.Two.Lives, game.One.Score));
        for (int i = 0; i < 10 * Motion.Arena.TickHz && game.Phase != Phase.Won; i++)
            game.Tick(new(Fire: true), default);
        Assert.Equal(Phase.Won, game.Phase);
        Assert.Equal((1, 0), (game.One.Score, game.Two.Lives));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SimultaneousKnockoutsCreditTheShotTakingTheLastLifeInEitherOrder(bool oneScores)
    {
        var game = Start(new GameSettings { [Dial.Lives] = 2, [Dial.Hearts] = 1 });
        var direct = new Controls(Fire: true);
        game.Tick(oneScores ? direct : default, oneScores ? default : direct);
        for (int i = 0; i < 299; i++) game.Tick(default, default);
        Assert.Equal(oneScores ? (2, 1) : (1, 2), (game.One.Lives, game.Two.Lives));
        Assert.Null(game.Finisher);

        // P2's wrap and P1's shorter direct shot land together regardless of who has a spare life.
        game.Tick(default, new(Fire: true, Aim: Vector2.UnitX));
        for (int i = 0; i < 45; i++) game.Tick(default, default);
        game.Tick(direct, default);
        for (int i = 0; i < Motion.Arena.TickHz && game.Phase == Phase.Fight; i++) game.Tick(default, default);
        Assert.Equal(oneScores ? (1, 0) : (0, 1), (game.One.Lives, game.Two.Lives));
        Assert.Equal(Phase.Point, game.Phase);
        Assert.Same(oneScores ? game.One : game.Two, game.Winner);
        Assert.Same(game.Winner, game.Finisher?.Owner);
        Assert.Equal(!oneScores, game.Finisher?.Wrapped);
    }

    [Theory]
    [InlineData(2, Phase.Point)]
    [InlineData(1, Phase.Won)]
    public void ADirectHitCannotEraseTheWinningWrapOnTheSameTick(int target, Phase result)
    {
        var game = Start(new GameSettings { [Dial.Lives] = 2, [Dial.Hearts] = 1, [Dial.Target] = target });
        game.Tick(new(Fire: true), default);
        for (int i = 0; i < 174; i++) game.Tick(default, default);
        for (int i = 0; i < 50; i++) game.Tick(new(Move: -1), new(Move: 1));
        for (int i = 0; i < 75; i++) game.Tick(default, default);

        // From the outside lanes the wrap is the shorter shot.
        game.Tick(default, new(Fire: true, Aim: -Vector2.UnitX));
        for (int i = 0; i < 35; i++) game.Tick(default, default);
        game.Tick(new(Fire: true, Aim: -Vector2.UnitX), default);
        for (int i = 0; i < Motion.Arena.TickHz && game.Phase == Phase.Fight; i++) game.Tick(default, default);
        Assert.Equal((1, 0), (game.One.Lives, game.Two.Lives));
        Assert.Equal(result, game.Phase);
        Assert.Same(game.One, game.Winner);
        Assert.Same(game.One, game.Finisher?.Owner);
        Assert.True(game.Finisher?.Wrapped);
    }

    [Fact]
    public void BlasterKnockoutsFinishAtFiveAndRequireANewPressForTheRematch()
    {
        var game = Start();
        for (int i = 0; i < 40 * Motion.Arena.TickHz && game.Phase != Phase.Won; i++)
            game.Tick(new(Fire: true), default);
        Assert.Equal(Phase.Won, game.Phase);
        Assert.Equal((5, 0), (game.One.Score, game.Two.Score));
        game.Tick(new(Fire: true), default);
        Assert.Equal(Phase.Won, game.Phase);
        game.Tick(default, default);
        game.Tick(default, new(Fire: true));
        Assert.Equal(Phase.Select, game.Phase);
        Assert.False(game.One.Ready || game.Two.Ready);
        Assert.Equal((0, 0), (game.One.Score, game.Two.Score));
    }

    [Fact]
    public void ATradeMovesTheReplayUpstairsAndTheNextPointSwapsEnds()
    {
        var game = Start();
        var fire = new Controls(Fire: true);
        for (int i = 0; i < 4 * Motion.Arena.TickHz && game.Phase == Phase.Fight; i++)
            game.Tick(fire, fire);
        Assert.Equal(Phase.Point, game.Phase);
        Assert.Null(game.Winner);
        Assert.Null(game.Finisher);
        for (int i = 0; i < 4 * Motion.Arena.TickHz && game.Phase != Phase.Fight; i++)
            game.Tick(default, default);
        Assert.Equal((0, 0), (game.One.Score, game.Two.Score));
        Assert.True(game.One.Position.Y < 0 && game.Two.Position.Y < 0);

        for (int i = 0; i < 10 * Motion.Arena.TickHz && game.Phase == Phase.Fight; i++)
            game.Tick(fire, default);
        Assert.Equal((1, 0), (game.One.Score, game.Two.Score));
        for (int i = 0; i < 2 * Motion.Arena.TickHz && game.Phase != Phase.Fight; i++)
            game.Tick(default, default);
        Assert.Equal(Phase.Fight, game.Phase);
        Assert.Null(game.Finisher);
        Assert.True(game.One.Position.X > game.Two.Position.X);
        Assert.Equal(Fighter.Jazz, game.One.Character);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARunwayLoadoutClearsOnDeathOrOnTheWinnersRematch(bool carrierWins)
    {
        arena.SelectMap(5);
        var game = Start(new GameSettings
        {
            [Dial.Target] = 1, [Dial.Hearts] = 1, [Dial.Lives] = carrierWins ? 1 : 2, [Dial.Crate] = 1
        });
        for (int i = 0; i < 190; i++) game.Tick(default, new(Move: 1));
        for (int i = 0; i < 20; i++) game.Tick(default, default);
        Assert.Equal(Pickup.Surge, game.Two.Power);
        Assert.Equal(Weapon.Fork, game.Two.CurrentWeapon);
        for (int i = 0; i < 180 && game.Phase == Phase.Fight; i++)
            game.Tick(new(Fire: !carrierWins), new(Fire: carrierWins));
        Assert.Empty(game.Shots);
        if (carrierWins)
        {
            Assert.Same(game.Two, game.Winner);
            Assert.True(game.Finisher?.Powered);
            game.Tick(default, default);
            game.Tick(default, new(Fire: true));
            Assert.Equal(Phase.Select, game.Phase);
            Assert.True(game.Available(Pickup.Surge) && game.Available(Pickup.Fork));
        }
        else
        {
            Assert.Equal(Phase.Respawn, game.Phase);
            Assert.Null(game.Two.Power);
            Assert.Equal(0, game.Two.Ammo);
            for (int i = 0; i < 120 && game.Phase == Phase.Respawn; i++) game.Tick(default, default);
            Assert.Equal(Phase.Fight, game.Phase);
            Assert.True(game.Two.Shield > 0);
        }
        Assert.Null(game.Two.Power);
        Assert.Equal(0, game.Two.PowerTime);
        Assert.Equal(Weapon.Blaster, game.Two.CurrentWeapon);
        Assert.Null(game.Finisher);
    }

    [Fact]
    public void MirroredFireResolvesTradesAndSharesTheDecidingSlopeAcrossRematches()
    {
        var game = new Duel(arena);
        game.Tick(default, new(Move: -1));
        var fire = new Controls(Fire: true);
        void PlayThrough()
        {
            for (int i = 0; i < 90 * Motion.Arena.TickHz && game.Phase != Phase.Won; i++)
                game.Tick(fire, fire);
            Assert.Equal(Phase.Won, game.Phase);
            Assert.True(game.One.Score > 0 && game.Two.Score > 0, "The same seat won every replay.");
        }

        PlayThrough();
        var firstWinner = game.Winner;
        game.Tick(default, default);
        game.Tick(fire, fire);
        game.Tick(default, default);
        PlayThrough();
        Assert.NotSame(firstWinner, game.Winner);
    }

    [Fact]
    public void MirroredOpeningsCanEscapeRepeatedRoofTradesAndSteelCover()
    {
        var fire = new Controls(Fire: true);
        var winners = new HashSet<SeatRow>();
        foreach (int seed in new[] { 2, 11, 810, 1578, 3181, 3422, 3670, 5215 })
        {
            arena.SelectMap(seed);
            var game = new Duel(arena);
            for (int i = 0; i < 20 * Motion.Arena.TickHz && game.Winner == null; i++)
                game.Tick(fire, fire);
            Assert.True(game.Winner != null, $"Both players are still tied on seed {seed}.");
            winners.Add(game.Winner.Seat);
        }
        Assert.Equal(2, winners.Count);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(19, -1)]
    public void NeitherSeatGetsFreeStockOnTheSecondTradeEvenAtMaximumReach(int seed, int direction)
    {
        arena.SelectMap(seed);
        var game = Start(new GameSettings
        {
            [Dial.Reach] = Dial.Reach.Max, [Dial.Hearts] = 1, [Dial.Crate] = 1, [Dial.Power] = 1
        });
        var fire = new Controls(Fire: true);
        for (int i = 0; i < 10 * Motion.Arena.TickHz && (game.Trades < 2 || game.Phase != Phase.Fight); i++)
            game.Tick(fire, fire);
        Assert.Equal(2, game.Trades);
        var collected = new List<SeatRow>();
        game.Impact += (_, seat, kind) => { if (kind == ImpactKind.Collect) collected.Add(seat); };
        for (int i = 0; i < 12; i++) game.Tick(default, default);
        Assert.Empty(collected);
        for (int i = 0; i < 18 && collected.Count == 0; i++)
            game.Tick(new(Move: direction), new(Move: direction));
        Assert.Contains(Seat.One, collected);
        Assert.Contains(Seat.Two, collected);
    }

    [Fact]
    public void PausingFreezesTheLiveRoundAndReturningToPicksUnpausesTheNextOne()
    {
        var game = Start();
        game.Tick(new(Fire: true), default);
        var shot = Assert.Single(game.Shots);
        var ballAtPause = shot.Position;
        var playerAtPause = game.Two.Position;
        game.SetPaused(true);
        for (int i = 0; i < 2 * Motion.Arena.TickHz; i++)
            game.Tick(new(Fire: true), new(Move: 1));
        Assert.Equal(ballAtPause, Assert.Single(game.Shots).Position);
        Assert.Equal(playerAtPause, game.Two.Position);
        game.SetPaused(false);
        game.Tick(default, default);
        Assert.NotEqual(ballAtPause, shot.Position);

        game.SetPaused(true);
        game.ChooseAgain();
        game.Tick(new(Fire: true), new(Fire: true));
        Assert.Equal(Phase.Countdown, game.Phase);
        Assert.False(game.Paused);
        Assert.Empty(game.Shots);
    }

    [Fact]
    public void BothSidesCanReachTheShieldAtTheSamePaceInGeneratedArenas()
    {
        int Arrival(bool fromLeft)
        {
            var game = Start();
            var x = arena.Bonus(Pickup.Shield).X;
            for (int tick = 0; tick < Motion.Arena.TickHz * 2; tick++)
            {
                game.Tick(new(Move: fromLeft && game.One.Position.X < x - 30 ? 1 : 0),
                    new(Move: !fromLeft && game.Two.Position.X > x + 30 ? -1 : 0));
                if ((fromLeft ? game.One : game.Two).Shield > 0) return tick;
            }
            throw new InvalidOperationException($"Unreachable shield from {(fromLeft ? "left" : "right")} on {arena.Seed}.");
        }
        foreach (int seed in new[] { 741, 6411, 36, 913, 9999 })
        {
            arena.SelectMap(seed);
            Assert.InRange(Math.Abs(Arrival(true) - Arrival(false)), 0, 2);
        }
    }

    [Fact]
    public void AShieldCannotRefreshForeverUnderAnIdlePlayer()
    {
        arena.SelectMap(9999);
        var game = new Duel(arena);
        game.Configure(new GameSettings { [Dial.ShieldRate] = 1 });
        game.Tick(new(Fire: true), new(Fire: true));
        for (int i = 0; i < Motion.Arena.TickHz * 5 && game.One.Shield == 0; i++)
            game.Tick(new(Move: game.One.Position.X < 12 ? 1 : 0), default);
        Assert.True(game.One.Shield > 0);
        for (int i = 0; i < Motion.Arena.TickHz * 5; i++) game.Tick(default, default);
        Assert.True(game.Available(Pickup.Shield));
        Assert.Equal(0, game.One.Shield);
        for (int i = 0; i < Motion.Arena.TickHz * 3 && game.Two.Shield == 0; i++)
            game.Tick(default, new(Move: game.Two.Position.X > 80 ? -1 : 0));
        Assert.True(game.Two.Shield > 0, "A camper must not block a fresh pickup by their rival.");
    }

    [Fact]
    public void DroppingIntoTheLowerLaneGrantsTemporaryProtection()
    {
        var game = Start();
        for (int tick = 0; tick < Motion.Arena.TickHz * 2 && game.One.Shield <= 0; tick++)
            game.Tick(new(Move: game.One.Position.X < 12 ? 1 : 0), default);
        Assert.True(game.One.Shield > 3, $"Missed shield at {game.One.Position}");
        var cues = new List<CueRow>();
        game.PlayCue += cues.Add;
        for (int i = 0; i < 3 * Motion.Arena.TickHz; i++)
            game.Tick(default, new(Move: game.Two.Position.X > 116 ? -1 : 0, Fire: true));
        Assert.Contains(Cue.Block, cues);
        Assert.Equal(Rules.Duel.Hearts, game.One.Health);
        for (int i = 0; i < Motion.Arena.TickHz; i++) game.Tick(default, new(Fire: true));
        Assert.Equal(0, game.One.Shield);
        Assert.True(game.One.Health < Rules.Duel.Hearts);
        Assert.False(game.Available(Pickup.Shield));
    }

    [Fact]
    public void JumpingAroundTheLeftEdgeReachesLiveBouncerAmmoAndBankShots()
    {
        var game = Start();
        for (int i = 0; i < Motion.Arena.TickHz && game.One.Position.X > -308; i++)
            game.Tick(new(Move: -1), default);
        for (int i = 0; i < 3 * Motion.Arena.TickHz && game.One.Ammo == 0; i++)
            game.Tick(new(Move: 1, Jump: i < 80), default);
        Assert.True(game.One.Ammo > 0, $"Missed upper lane at {game.One.Position}");
        Assert.False(game.Available(Pickup.Ammo));
        game.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
        for (int i = 0; i < 8; i++) game.Tick(default, default);
        var ball = Assert.Single(game.Shots);
        Assert.Equal(Weapon.Bouncer, ball.Weapon);
        Assert.True(ball.Bounces > 0 && ball.Velocity.Y < 0);
        Assert.Equal(Rules.Duel.Ammo - 1, game.One.Ammo);
    }

    [Fact]
    public void WestRunwayPackFiresAThreeWayVolleyForOneRound()
    {
        var game = Start();
        for (int i = 0; i < 125; i++) game.Tick(new(Move: -1), default);
        int rounds = game.One.Ammo;
        game.Tick(new(Fire: true), default);
        Assert.Equal(3, game.Shots.Count);
        Assert.Equal(rounds - 1, game.One.Ammo);
        Assert.Contains(game.Shots, shot => shot.Velocity.Y > 100);
        Assert.Contains(game.Shots, shot => shot.Velocity.Y < -100);
        Assert.All(game.Shots, shot => Assert.True(shot.Velocity.X < 0));
        for (int i = 0; i < 2 * Motion.Arena.TickHz && game.One.Ammo > 0; i++)
            game.Tick(new(Aim: -Vector2.UnitY, Fire: true), default);
        Assert.Equal(Weapon.Blaster, game.One.CurrentWeapon);
    }

    [Fact]
    public void EastRunwayRelayShortensRecoveryButNotTheReturnWindow()
    {
        var game = Start();
        for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
        var dash = new Controls(Dash: true);
        game.Tick(dash, dash);
        for (int i = 0; i < 72; i++)
        {
            Assert.Equal(game.One.Dashing, game.Two.Dashing);
            game.Tick(default, default);
        }
        game.Tick(dash, dash);
        Assert.False(game.One.Dashing);
        Assert.True(game.Two.Dashing);
        for (int i = 0; i < 6 * Motion.Arena.TickHz; i++) game.Tick(default, default);
        game.Tick(dash, dash);
        for (int i = 0; i < 72; i++) game.Tick(default, default);
        Assert.Equal(game.One.DashCooldown, game.Two.DashCooldown);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyHoldingRelayAtTheInstantOfAReturnRefundsTheDash(bool collectBeforeReturn)
    {
        arena.SelectMap(1);
        var game = Start(new GameSettings { [Dial.Power] = 1, [Dial.PowerTime] = 1 });
        int run = collectBeforeReturn ? 105 : 75;
        for (int i = 0; i < run; i++) game.Tick(default, new(Move: 1));
        for (int i = 0; i < 45; i++) game.Tick(default, default);
        game.Tick(new(Fire: true), default);
        var shot = Assert.Single(game.Shots);
        for (int i = 0; i < 100 && Arena.Delta(shot.Position, game.Two.Position).Length() > 95; i++)
            game.Tick(default, default);
        game.Tick(default, new(Move: 1, Dash: true));
        for (int i = 0; i < 10 && !shot.Returned; i++) game.Tick(default, default);
        Assert.True(shot.Returned && game.Two.Dashing);
        Assert.Equal(collectBeforeReturn, game.Two.Power == Pickup.Relay);
        for (int i = 0; i < 20 && game.Two.Dashing; i++) game.Tick(default, default);
        Assert.Equal(!collectBeforeReturn, game.Two.Power == Pickup.Relay);
        game.Tick(default, new(Dash: true));
        Assert.Equal(collectBeforeReturn, game.Two.Dashing);
    }

    [Fact]
    public void RushAddsASecondEarlyBoltUntilThePowerRunsOut()
    {
        arena.SelectMap(1);
        var game = Start(new GameSettings { [Dial.PowerTime] = 1, [Dial.Loadout] = (int)Loadout.BlasterOnly });
        for (int i = 0; i < 105; i++) game.Tick(default, new(Move: 1));
        var hold = new Controls(Aim: Vector2.UnitX, Fire: true);
        for (int i = 0; i < 22; i++) game.Tick(default, hold);
        Assert.Equal(2, game.Shots.Count);
        game.SetPaused(true);
        for (int i = 0; i < 130; i++) game.Tick(default, default);
        Assert.NotNull(game.Two.Power);
        game.SetPaused(false);
        for (int i = 0; i < 240; i++) game.Tick(default, default);
        Assert.Null(game.Two.Power);
        for (int i = 0; i < 22; i++) game.Tick(default, hold);
        Assert.Single(game.Shots);
    }

    [Fact]
    public void TheLastSurgeBoltKeepsItsSeamBonusInFlightButTheNextShotDoesNot()
    {
        arena.SelectMap(5);
        var game = Start(new GameSettings { [Dial.PowerTime] = 1, [Dial.Loadout] = (int)Loadout.BlasterOnly });
        for (int i = 0; i < 105; i++) game.Tick(default, new(Move: 1));
        Assert.Equal(Pickup.Surge, game.Two.Power);
        for (int i = 0; i < 120 && game.Two.PowerTime > 0.12f; i++) game.Tick(default, default);
        game.Tick(default, new(Fire: true));
        var last = Assert.Single(game.Shots);
        Assert.Equal(1, last.Damage);
        for (int i = 0; i < 23; i++) game.Tick(default, default);
        Assert.Null(game.Two.Power);
        Assert.True(last.Wrapped);
        for (int i = 0; i < 110; i++) game.Tick(default, default);
        Assert.Equal(game.Round.Hearts - 2, game.One.Health);
        game.Tick(default, new(Fire: true));
        for (int i = 0; i < 110; i++) game.Tick(default, default);
        Assert.Equal(game.Round.Hearts - 3, game.One.Health);
    }

    [Theory]
    [InlineData(Loadout.BlasterOnly)]
    [InlineData(Loadout.BouncerOnly)]
    [InlineData(Loadout.ForkOnly)]
    [InlineData(Loadout.RimeOnly)]
    [InlineData(Loadout.SprayOnly)]
    [InlineData(Loadout.PinOnly)]
    public void AChargedSkimKeepsSpeedButBankingAndWrappingPayOnlyOnce(Loadout loadout)
    {
        arena.SelectMap(5);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)loadout, [Dial.BouncerGravity] = 0 });
        for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
        for (int i = 0; i < 20; i++) game.Tick(default, default);
        game.Tick(default, new(Aim: new(1, 0.20f), Fire: true));
        for (int i = 0; i < 28; i++) game.Tick(default, default);
        var skim = Assert.Single(game.Shots, shot => shot.Wrapped && shot.Bounces == 1 && shot.Velocity.Y > -300);
        Assert.Equal(skim.Weapon.Speed, skim.Velocity.Length(), 2);
        Assert.Equal(skim.Weapon.Damage + 1, skim.Damage);
    }

    [Theory]
    [InlineData(Loadout.FurnaceOnly)]
    [InlineData(Loadout.HookOnly)]
    public void SurgeExtendsCloseWeaponsJustAcrossTheRunwayGap(Loadout loadout)
    {
        arena.SelectMap(5);
        foreach (bool powered in new[] { false, true })
        {
            var game = Start(new GameSettings { [Dial.Loadout] = (int)loadout, [Dial.PowerRate] = powered ? 9 : 0 });
            for (int i = 0; i < 101; i++) game.Tick(new(Move: i < 66 ? -1 : 0), new(Move: 1));
            for (int i = 0; i < 20; i++) game.Tick(default, default);
            game.Tick(default, new(Fire: true));
            var shot = Assert.Single(game.Shots);
            for (int i = 0; i < 120 && game.Shots.Count > 0; i++) game.Tick(default, default);
            Assert.True(shot.Wrapped);
            Assert.Equal(powered ? 2 : 4, game.One.Health);
        }
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 1)]
    public void SurgeLetsTheHoundTurnUnderTheOverhangAfterTheSameBlindLead(bool powered, int hearts)
    {
        arena.SelectMap(5);
        var game = Start(new GameSettings
        {
            [Dial.Loadout] = (int)Loadout.HoundOnly, [Dial.PowerRate] = powered ? 9 : 0
        });
        for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
        for (int i = 0; i < 20; i++) game.Tick(default, default);
        game.Tick(default, new(Aim: new(1, -0.85f), Fire: true));
        var hound = Assert.Single(game.Shots);
        var lead = hound.Velocity;
        for (int i = 0; i < 14; i++) game.Tick(default, default);
        Assert.Equal(lead, hound.Velocity);
        for (int i = 0; i < 190 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.Equal(hearts, game.One.Health);
    }

    [Fact]
    public void ReturningAHoundAfterSurgeExpiresKeepsThePoweredShotAndChangesItsOwner()
    {
        arena.SelectMap(5);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.HoundOnly, [Dial.PowerTime] = 1 });
        for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
        for (int i = 0; i < 20; i++) game.Tick(default, default);
        game.Tick(default, new(Aim: new(1, -0.85f), Fire: true));
        var hound = Assert.Single(game.Shots);
        Assert.True(hound.Powered);
        Assert.Same(game.Two, hound.Owner);
        for (int i = 0; i < 104; i++) game.Tick(default, default);
        Assert.True(hound.Wrapped);
        float age = hound.Age;
        game.Tick(new(Dash: true), default);
        Assert.Null(game.Two.Power);
        Assert.False(hound.Returned);
        for (int i = 0; i < 10 && !hound.Returned; i++) game.Tick(default, default);
        Assert.Same(hound, Assert.Single(game.Shots));
        Assert.Same(game.One, hound.Owner);
        Assert.True(hound.Returned && hound.Powered && hound.Age > age);
        for (int i = 0; i < 120 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.Equal(4, game.One.Health);
        Assert.Equal(1, game.Two.Health);
    }

    [Theory]
    [InlineData(Loadout.DrillOnly, 60)]
    [InlineData(Loadout.FuseOnly, 100)]
    public void AChargedHeavyShotOpensAnExtraCellButCannotRemoveSteel(Loadout loadout, int edge)
    {
        arena.SelectMap(5);
        foreach (bool powered in new[] { false, true })
        {
            var game = Start(new GameSettings
            {
                [Dial.Loadout] = (int)loadout, [Dial.PowerRate] = powered ? 9 : 0, [Dial.WardRate] = 0
            });
            for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
            for (int i = 0; i < 20; i++) game.Tick(default, default);
            for (int i = 0; i < 101; i++) game.Tick(default, new(Move: -1));
            for (int i = 0; i < 20; i++) game.Tick(default, default);
            var lip = game.Two.Position + new Vector2(edge, 31);
            Assert.True(arena.Contact(lip, 1, false, out _));
            var down = new Controls(Aim: Vector2.UnitY, Fire: true);
            game.Tick(default, down);
            for (int i = 0; i < 64; i++) game.Tick(default, default);
            Assert.Equal(!powered, arena.Contact(lip, 1, false, out _));
            for (int i = 0; i < 110; i++) game.Tick(default, default);
            Assert.True(game.Two.Grounded && game.Two.Position.Y < -300);
            Assert.Equal(powered, game.Two.Power == Pickup.Surge);
            var catchPoint = game.Two.Position;
            game.Tick(default, down);
            for (int i = 0; i < 90; i++) game.Tick(default, default);
            Assert.Equal(catchPoint, game.Two.Position);
        }
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(3, 3)]
    public void PatchStaysForAnInjuredRunnerAndHealsUpToTwoHearts(int damage, int after)
    {
        arena.SelectMap(2);
        var game = Start(new GameSettings { [Dial.BlasterDamage] = damage });
        for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
        for (int i = 0; i < 20; i++) game.Tick(default, default);
        Assert.True(game.Available(Pickup.Patch));
        Assert.Null(game.Two.Power);
        game.Tick(new(Fire: true), default);
        for (int i = 0; i < 110 && game.Two.Health == game.Round.Hearts; i++) game.Tick(default, default);
        Assert.Equal(game.Round.Hearts - damage, game.Two.Health);
        game.Tick(default, default);
        Assert.Equal(after, game.Two.Health);
        Assert.False(game.Available(Pickup.Patch));
        Assert.Null(game.Two.Power);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void OneHeartDuelsOfferRelayInsteadOfAnUnusablePatch(int choice)
    {
        arena.SelectMap(2);
        var settings = new GameSettings
        {
            [Dial.Hearts] = 1, [Dial.Power] = choice, [Dial.PowerRate] = 1
        };
        var game = Start(settings);
        Assert.False(game.Available(Pickup.Patch));
        Assert.True(game.Available(Pickup.Relay));
        for (int i = 0; i < 105; i++) game.Tick(default, new(Move: 1));
        Assert.Equal(Pickup.Relay, game.Two.Power);
        for (int i = 0; i < 130; i++) game.Tick(default, default);
        Assert.True(game.Available(choice == 0 ? Pickup.Vest : Pickup.Relay));

        settings[Dial.PowerRate] = 0;
        var disabled = Start(settings);
        Assert.DoesNotContain(Pickup.All, p => p.Station == Station.Power && disabled.Available(p));
    }

    [Fact]
    public void VestAbsorbsTwoDamageAndOnlyTheRemainderReachesHealth()
    {
        arena.SelectMap(3);
        var game = Start(new GameSettings { [Dial.BlasterDamage] = 3 });
        for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
        game.Tick(new(Fire: true), default);
        for (int i = 0; i < 110 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.Equal(game.Round.Hearts - 1, game.Two.Health);
        Assert.Null(game.Two.Power);
    }

    [Fact]
    public void DashReturnsSlipPastTheVestWithoutUsingItsLastPlate()
    {
        arena.SelectMap(3);
        var game = Start();
        for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
        game.Tick(new(Fire: true), default);
        for (int i = 0; i < 110; i++) game.Tick(default, default);
        Assert.Equal((1, game.Round.Hearts), (game.Two.Armor, game.Two.Health));
        game.Tick(default, new(Fire: true));
        var shot = Assert.Single(game.Shots);
        for (int i = 0; i < 95 && Arena.Delta(shot.Position, game.One.Position).Length() > 105; i++)
            game.Tick(default, default);
        game.Tick(new(Move: -1, Dash: true), default);
        for (int i = 0; i < 120 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.True(shot.Returned && shot.Wrapped);
        Assert.Equal((1, game.Round.Hearts - 1), (game.Two.Armor, game.Two.Health));
    }

    [Fact]
    public void SkippingABouncerOffTheRunwayPiercesArmor()
    {
        arena.SelectMap(3);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.BouncerOnly, [Dial.BouncerGravity] = 0 });
        for (int i = 0; i < 101; i++) game.Tick(default, new(Move: 1));
        game.Tick(new(Aim: new(-1, 0.07f), Fire: true), default);
        var shot = Assert.Single(game.Shots);
        for (int i = 0; i < 130 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.True(shot.Bounces > 0 && shot.Wrapped);
        Assert.Equal((2, game.Round.Hearts - 2), (game.Two.Armor, game.Two.Health));
    }

    [Theory]
    [InlineData("fire")]
    [InlineData("dash")]
    [InlineData("manual hit")]
    public void VeilBreaksAutoAimButEndsOnAnAttackDashOrHit(string reveal)
    {
        arena.SelectMap(4);
        var game = Start();
        for (int i = 0; i < 105; i++) game.Tick(default, new(Move: 1));
        Assert.Equal(Pickup.Veil, game.Two.Power);
        game.Tick(new(Aim: -Vector2.UnitY), default);
        game.Tick(default, default);
        Assert.Equal(-Vector2.UnitY, game.One.Aim);
        if (reveal == "manual hit")
        {
            game.Tick(new(Aim: -Vector2.UnitX, Fire: true), default);
            for (int i = 0; i < 110 && game.Shots.Count > 0; i++) game.Tick(default, default);
            Assert.Equal(game.Round.Hearts - 1, game.Two.Health);
        }
        else game.Tick(default, new(Fire: reveal == "fire", Dash: reveal == "dash"));
        Assert.Null(game.Two.Power);
        game.Tick(default, default);
        Assert.True(game.One.Aim.X < -0.9f);
    }

    [Fact]
    public void SimultaneousShotsCannotAutoAimThroughTheOtherPlayersVeil()
    {
        arena.SelectMap(4);
        var game = Start(new GameSettings
        {
            [Dial.Loadout] = (int)Loadout.BlasterOnly, [Dial.Power] = 5, [Dial.PowerRate] = 1
        });
        for (int i = 0; i < 105; i++) game.Tick(default, new(Move: 1));
        for (int i = 0; i < 190; i++) game.Tick(new(Move: -1), new(Move: i < 120 ? -1 : 0));
        Assert.True(game.One.Concealed && game.Two.Concealed);
        var up = new Controls(Aim: -Vector2.UnitY);
        game.Tick(up, up);
        game.Tick(new(Fire: true), new(Fire: true));
        Assert.Equal(2, game.Shots.Count);
        Assert.All(game.Shots, shot => Assert.True(shot.Velocity.Y < 0));
        Assert.False(game.One.Concealed || game.Two.Concealed);
        game.Tick(default, default);
        Assert.True(game.One.Aim.X < -0.9f && game.Two.Aim.X > 0.9f);
    }

    [Fact]
    public void RimeSlowsARunnerUntilTheySpendADash()
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.RimeOnly });
        game.Tick(new(Fire: true), default);
        for (int i = 0; i < Motion.Arena.TickHz && game.Two.Health == game.Round.Hearts; i++)
            game.Tick(default, default);
        Assert.True(game.Two.Health < game.Round.Hearts);
        for (int i = 0; i < 30; i++) game.Tick(new(Move: -1), new(Move: 1));
        Assert.InRange(game.Two.Velocity.X, 1, -game.One.Velocity.X * 0.7f);
        game.Tick(default, new(Move: 1, Dash: true));
        for (int i = 0; i < 25; i++) game.Tick(default, new(Move: 1));
        Assert.Equal(Motion.Arena.Run, game.Two.Velocity.X);
    }

    [Fact]
    public void CrateCyclesOnTheSeedClockAndCannotBeFarmedByStandingStill()
    {
        arena.SelectMap(1);
        var game = Start(new GameSettings { [Dial.CrateRate] = 1 });
        Assert.True(game.Available(Pickup.Rime));
        Assert.False(game.Available(Pickup.Fork));
        for (int i = 0; i < 101; i++) game.Tick(new(Move: -1), default);
        for (int i = 0; i < 2 * Motion.Arena.TickHz; i++) game.Tick(default, default);
        Assert.Equal(Weapon.Rime, game.One.CurrentWeapon);
        Assert.False(game.Available(Pickup.Rime));
        Assert.Single(Pickup.All, item => item.Station == Station.Crate && game.Available(item));
        game.ChooseAgain();
        Assert.Equal(0, game.One.Ammo);
        Assert.True(game.Available(Pickup.Rime));
    }

    [Fact]
    public void GuidedShotCanBeBentBackAtTheSenderByADash()
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.HoundOnly });
        game.Tick(new(Aim: new(1, -0.14f), Fire: true), default);
        var shot = Assert.Single(game.Shots);
        Assert.True(shot.Velocity.Y < 0);
        for (int i = 0; i < 65; i++) game.Tick(default, default);
        Assert.True(shot.Velocity.Y > 0);
        for (int i = 0; i < 48 && Arena.Delta(shot.Position, game.Two.Position).Length() > 108; i++)
            game.Tick(default, default);
        game.Tick(default, new(Move: -1, Dash: true));
        for (int i = 0; i < 2 * Motion.Arena.TickHz && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.Same(game.Two, shot.Owner);
        Assert.True(game.One.Health < game.Round.Hearts);
        Assert.Equal(game.Round.Hearts, game.Two.Health);
    }

    [Fact]
    public void FiringTheJetDownCanLiftYouButLeavesTheOtherRunwayOutOfRange()
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.FurnaceOnly });
        float start = game.One.Position.Y;
        for (int i = 0; i < 50; i++)
            game.Tick(new(Aim: Vector2.UnitY, Fire: true), new(Fire: true));
        Assert.True(game.One.Position.Y < start - 60);
        Assert.True(game.One.Velocity.Y < 0);
        for (int i = 0; i < 60; i++) game.Tick(default, default);
        Assert.Empty(game.Shots);
        Assert.Equal(game.Round.Hearts, game.One.Health);
    }

    [Fact]
    public void SprayFansUnderSustainedFireButReleasingResetsTheNextShot()
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.SprayOnly });
        var held = new Controls(Aim: -Vector2.UnitX, Fire: true);
        for (int i = 0; i < 26; i++) game.Tick(held, default);
        Assert.Equal(3, game.Shots.Count);
        Assert.Contains(game.Shots, shot => shot.Velocity.Y > 0);
        Assert.Contains(game.Shots, shot => shot.Velocity.Y < 0);
        for (int i = 0; i < 15; i++) game.Tick(held, default);
        Assert.DoesNotContain(game.Shots, shot => shot.Age < 0.12f);
        for (int i = 0; i < 24; i++) game.Tick(default, default);
        game.Tick(held, default);
        for (int i = 0; i < 12; i++) game.Tick(default, default);
        game.Tick(held, default);
        Assert.Equal(0, game.Shots[^1].Velocity.Y);
    }

    [Fact]
    public void OneDrillCanOpenTheDropButCannotGoThroughTheSteelCatch()
    {
        arena.SelectMap(3);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.DrillOnly });
        var down = new Controls(Aim: Vector2.UnitY, Fire: true);
        game.Tick(down, default);
        for (int i = 0; i < 20; i++) game.Tick(default, default);
        Assert.True(Assert.Single(game.Shots).Position.Y > 240);
        for (int i = 0; i < 140; i++) game.Tick(default, default);
        Assert.True(game.One.Grounded && game.One.Position.Y < -300);
        var landing = game.One.Position;
        game.Tick(down, default);
        for (int i = 0; i < 60; i++) game.Tick(default, default);
        Assert.Empty(game.Shots);
        Assert.Equal(landing, game.One.Position);
    }

    [Fact]
    public void FallingThroughTheWestShaftReachesASpecialistPackOnSteel()
    {
        var game = Start();
        for (int i = 0; i < 180 && game.One.Position.Y > -300; i++)
            game.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
        for (int i = 0; i < 40; i++) game.Tick(default, default);
        Assert.True(game.One.Grounded && game.One.Position.Y < -300);
        Assert.Equal(Weapon.Fuse, game.One.CurrentWeapon);
        Assert.Equal(Pickup.Fuse.Rounds, game.One.Ammo);
        Assert.False(game.Available(Pickup.Fuse));
    }

    private Duel MeetOnUpperSteel(int seed, GameSettings? settings = null)
    {
        arena.SelectMap(seed);
        settings ??= new();
        settings[Dial.Loadout] = (int)Loadout.BlasterOnly;
        settings[Dial.BlasterHole] = 80;
        var game = Start(settings);
        var dig = new Controls(Aim: Vector2.UnitY, Fire: true);
        for (int i = 0; i < 160 && game.One.Position.Y > -300; i++) game.Tick(dig, dig);
        for (int i = 0; i < 40; i++) game.Tick(default, default);
        Assert.True(game.One.Grounded && game.Two.Grounded && game.Two.Position.Y < -300);
        return game;
    }

    [Fact]
    public void TideCatchesOneHitAndVaultsItsCarrierThroughTheCeiling()
    {
        var game = MeetOnUpperSteel(6);
        Assert.Equal(Pickup.Tide, game.Two.Power);
        for (int i = 0; i < 300 && game.Two.Power != null; i++) game.Tick(new(Fire: true), default);
        Assert.Null(game.Two.Power);
        Assert.Equal(game.Round.Hearts, game.Two.Health);
        Assert.True(game.Two.Velocity.Y < -700);
        for (int i = 0; i < 36; i++) game.Tick(default, default);
        Assert.True(game.Two.Position.Y > 300);
    }

    [Fact]
    public void EmberAnswersOneHitWithAFacingDependentFurnaceFan()
    {
        var game = MeetOnUpperSteel(1);
        for (int i = 0; i < 300 && game.Two.Power != null; i++)
            game.Tick(new(Fire: true), new(Aim: Vector2.UnitX));
        var flames = game.Shots.Where(shot => shot.Owner == game.Two).ToArray();
        Assert.Equal(3, flames.Length);
        Assert.All(flames, shot => Assert.True(shot.Weapon == Weapon.Furnace && shot.Velocity.X > 0));
        Assert.Equal(game.Round.Hearts, game.Two.Health);
        Assert.Equal(game.Round.BaseWeapon, game.Two.CurrentWeapon);
        Assert.Null(game.Two.Power);
    }

    [Fact]
    public void ArcReflectsOnlyTheFirstShotWithoutSpendingADash()
    {
        var game = MeetOnUpperSteel(2);
        for (int i = 0; i < 300 && game.Two.Power != null; i++) game.Tick(new(Fire: true), default);
        var reflected = Assert.Single(game.Shots, shot => shot.Owner == game.Two);
        Assert.True(reflected.Returned && reflected.Velocity.X < 0);
        Assert.Equal(0, game.Two.DashCooldown);
        Assert.Equal(game.Round.Hearts, game.Two.Health);
        for (int i = 0; i < 100; i++) game.Tick(default, default);
        Assert.True(game.One.Health < game.Round.Hearts && game.Two.Health < game.Round.Hearts);
    }

    [Fact]
    public void ADelayedWardExpiresWithoutRefillingUnderItsCarrier()
    {
        var game = MeetOnUpperSteel(2, new GameSettings
        {
            [Dial.WardDelay] = 1, [Dial.WardRate] = 1, [Dial.PowerTime] = 1
        });
        Assert.Null(game.Two.Power);
        for (int i = 0; i < 30; i++) game.Tick(default, default);
        Assert.Equal(Pickup.Arc, game.Two.Power);
        for (int i = 0; i < 130; i++) game.Tick(default, default);
        Assert.Null(game.Two.Power);
        Assert.True(game.Available(Pickup.Tide));
        for (int i = 0; i < 300 && game.Two.Health == game.Round.Hearts; i++)
            game.Tick(new(Fire: true), default);
        Assert.True(game.Two.Health < game.Round.Hearts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TakingAnotherDefenseReplacesTheVestInsteadOfStacking(bool dive)
    {
        arena.SelectMap(3);
        var game = Start(new GameSettings { [Dial.Ward] = 3, [Dial.BlasterHole] = 80 });
        for (int i = 0; i < 105; i++) game.Tick(default, new(Move: 1));
        Assert.Equal(2, game.Two.Armor);
        if (dive)
        {
            for (int i = 0; i < 120; i++) game.Tick(default, new(Move: -1));
            for (int i = 0; i < 20; i++) game.Tick(default, default);
            for (int i = 0; i < 180 && game.Two.Position.Y > -300; i++)
                game.Tick(default, new(Aim: Vector2.UnitY, Fire: true));
            for (int i = 0; i < 20; i++) game.Tick(default, default);
            Assert.Equal(Pickup.Arc, game.Two.Power);
        }
        else
        {
            for (int i = 0; i < 320 && game.Two.Shield == 0; i++)
                game.Tick(default, new(Move: game.Two.Position.X > 72 ? -1 : 0));
            Assert.True(game.Two.Shield > 0);
            Assert.Null(game.Two.Power);
        }
        Assert.Equal(0, game.Two.Armor);
    }

    [Fact]
    public void APlantedFuseWaitsBeforeOpeningTheDeck()
    {
        arena.SelectMap(3);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.FuseOnly });
        var tile = game.One.Position + Vector2.UnitY * 28;
        game.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
        for (int i = 0; i < 26; i++) game.Tick(default, default);
        var charge = Assert.Single(game.Shots);
        Assert.True(arena.Contact(tile, 2, false, out _));
        var at = charge.Position;
        for (int i = 0; i < 12; i++) game.Tick(default, default);
        Assert.Equal(at, charge.Position);
        for (int i = 0; i < 30; i++) game.Tick(default, default);
        Assert.Empty(game.Shots);
        Assert.False(arena.Contact(tile, 2, false, out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADashCanKickAnArmedChargeBackBeforeItBursts(bool kick)
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.FuseOnly });
        game.Tick(new(Fire: true), default);
        var charge = Assert.Single(game.Shots);
        for (int i = 0; i < 130 && !charge.Armed; i++) game.Tick(default, default);
        Assert.True(charge.Armed);
        Assert.Equal(game.Round.Hearts, game.Two.Health);
        if (kick)
        {
            game.Tick(default, new(Move: -1, Dash: true));
            Assert.Same(game.Two, charge.Owner);
            Assert.True(charge.Returned && !charge.Armed && charge.Velocity.X < 0);
        }
        for (int i = 0; i < 240 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.Empty(game.Shots);
        Assert.Equal(game.Round.Hearts - 2, (kick ? game.One : game.Two).Health);
        Assert.Equal(game.Round.Hearts, (kick ? game.Two : game.One).Health);
    }

    [Fact]
    public void ReleasingTheLobSplitsItOnceFromItsCurrentPosition()
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.ClusterOnly });
        for (int i = 0; i < 45; i++) game.Tick(new(Fire: true), default);
        var lob = Assert.Single(game.Shots);
        var at = lob.Position;
        game.Tick(default, default);
        Assert.Equal(5, game.Shots.Count);
        Assert.All(game.Shots, shot =>
        {
            Assert.Same(game.One, shot.Owner);
            Assert.InRange(Vector2.Distance(at, shot.Position), 0, 10);
        });
        Assert.Contains(game.Shots, shot => shot.Velocity.Y < -200);
        Assert.Contains(game.Shots, shot => shot.Velocity.Y > 200);
        for (int i = 0; i < 90; i++)
        {
            game.Tick(default, default);
            Assert.True(game.Shots.Count <= 5);
        }
        Assert.Empty(game.Shots);
    }

    [Fact]
    public void PinLocksTheSightLineBeforeFiringAndCanBeReturnedAtFullStrength()
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.PinOnly });
        var cues = new List<WeaponCue>();
        game.PlayWeaponCue += cues.Add;
        var hold = new Controls(Aim: Vector2.UnitX, Fire: true);
        for (int i = 0; i < 54; i++)
        {
            game.Tick(hold, default);
            Assert.Equal(game.One.Charge >= Player.PinLock ? 1 : 0, cues.Count);
        }
        Assert.Empty(game.Shots);
        Assert.True(game.One.Flash > 0);
        for (int i = 0; i < 30 && game.Shots.Count == 0; i++)
            game.Tick(new(Aim: -Vector2.UnitY, Fire: true), default);
        var pin = Assert.Single(game.Shots);
        Assert.Equal(WeaponCue.PinLock, Assert.Single(cues));
        Assert.Equal(0, pin.Velocity.Y);
        for (int i = 0; i < 65 && Arena.Delta(pin.Position, game.Two.Position).Length() > 110; i++)
            game.Tick(default, default);
        game.Tick(default, new(Move: -1, Dash: true));
        for (int i = 0; i < 90 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.True(pin.Returned);
        Assert.Equal(game.Round.Hearts - 3, game.One.Health);
        Assert.Equal(game.Round.Hearts, game.Two.Health);
    }

    [Fact]
    public void ReleasingOrDashingJustShortOfPinLockMakesNoLockSound()
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.PinOnly });
        var cues = new List<WeaponCue>();
        game.PlayWeaponCue += cues.Add;
        var hold = new Controls(Fire: true);
        for (int i = 0; i < 46; i++) game.Tick(hold, hold);
        game.Tick(default, hold with { Dash = true });
        Assert.Same(game.One, Assert.Single(game.Shots).Owner);
        Assert.True(game.Two.Dashing);
        Assert.Equal(0, game.Two.Charge);
        Assert.Empty(cues);
    }

    [Theory]
    [InlineData(12, 1)]
    [InlineData(53, 2)]
    public void AnEarlyPinReleaseTradesPowerForTime(int ticks, int damage)
    {
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.PinOnly });
        for (int i = 0; i < ticks; i++) game.Tick(new(Fire: true), default);
        game.Tick(default, default);
        var pin = Assert.Single(game.Shots);
        Assert.True(pin.Velocity.Length() < Weapon.Pin.Speed);
        for (int i = 0; i < 120 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.Equal(game.Round.Hearts - damage, game.Two.Health);
        Assert.Equal(0, game.One.Charge);
    }

    [Fact]
    public void ADashCancelsTheRackPinWithoutSpendingARoundOrFiringAfterward()
    {
        arena.SelectMap(2);
        var game = Start(new GameSettings { [Dial.BlasterHole] = 80 });
        for (int i = 0; i < 67; i++) game.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
        for (int i = 0; i < 40; i++) game.Tick(default, default);
        Assert.Equal(Weapon.Pin, game.One.CurrentWeapon);
        for (int i = 0; i < 52; i++) game.Tick(new(Fire: true), default);
        Assert.True(game.One.Charge > Player.PinLock);
        game.Tick(new(Move: -1, Dash: true), default);
        for (int i = 0; i < 26; i++) game.Tick(default, default);
        Assert.Equal(Pickup.Pin.Rounds, game.One.Ammo);
        Assert.Empty(game.Shots);
        game.Tick(new(Aim: -Vector2.UnitY, Fire: true), default);
        game.Tick(default, default);
        Assert.True(Assert.Single(game.Shots).Velocity.Y < -900);
        Assert.Equal(Pickup.Pin.Rounds - 1, game.One.Ammo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CatchingTheHookAfterAVerticalWrapRecoversTheSpentRound(bool stepAside)
    {
        arena.SelectMap(3);
        var game = Start(new GameSettings { [Dial.BlasterHole] = 80 });
        for (int i = 0; i < 67; i++) game.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
        for (int i = 0; i < 40; i++) game.Tick(default, default);
        Assert.Equal(Weapon.Hook, game.One.CurrentWeapon);
        int ammo = game.One.Ammo;
        game.Tick(new(Aim: -Vector2.UnitY, Fire: true), default);
        var hook = Assert.Single(game.Shots);
        Assert.Equal(ammo - 1, game.One.Ammo);
        for (int i = 0; i < 48; i++) game.Tick(default, default);
        Assert.True(hook.Wrapped && hook.Velocity.Y > 0);
        for (int i = 0; i < 90 && game.Shots.Count > 0; i++)
            game.Tick(new(Move: stepAside ? -1 : 0), default);
        Assert.Empty(game.Shots);
        Assert.Equal(stepAside ? ammo - 1 : ammo, game.One.Ammo);
    }

    [Fact]
    public void SkimmingSteelCallsTheHookStraightBackAheadOfSchedule()
    {
        arena.SelectMap(3);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.HookOnly });
        for (int i = 0; i < 101; i++) game.Tick(new(Move: -1), default);
        for (int i = 0; i < 20; i++) game.Tick(default, default);
        var samples = new List<SampleRow>();
        game.PlaySample += samples.Add;
        var cues = new List<WeaponCue>();
        game.PlayWeaponCue += cues.Add;
        var cast = new Controls(Aim: new(-1, 0.18f), Fire: true);
        game.Tick(cast, default);
        var hook = Assert.Single(game.Shots);
        Assert.Empty(cues);
        for (int i = 0; i < 24 && hook.Bounces == 0; i++) game.Tick(default, default);
        Assert.True(hook.Recalling && hook.Velocity.X > 0 && hook.Velocity.Y < 0);
        Assert.Equal(WeaponCue.HookRecall, Assert.Single(cues));
        for (int i = 0; i < 30 && game.Shots.Count > 0; i++) game.Tick(default, default);
        Assert.Empty(game.Shots);
        Assert.Equal(Weapon.Hook.Sound, Assert.Single(samples));
        Assert.Equal(0, game.One.Ammo);
        for (int i = 0; i < 68; i++) game.Tick(default, default);
        game.Tick(cast, default);
        Assert.Single(game.Shots);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void JumpingTheHookLeavesItsStrongerReturnToDodgeOrSteal(bool steal)
    {
        arena.SelectMap(3);
        var game = Start(new GameSettings { [Dial.Loadout] = (int)Loadout.HookOnly, [Dial.PowerRate] = 0 });
        var cues = new List<WeaponCue>();
        game.PlayWeaponCue += cues.Add;
        for (int i = 0; i < 104; i++) game.Tick(new(Move: -1), new(Move: 1));
        for (int i = 0; i < 18; i++) game.Tick(default, default);
        for (int i = 0; i < 12; i++) game.Tick(default, new(Jump: i == 0));
        game.Tick(new(Aim: -Vector2.UnitX, Fire: true), default);
        var hook = Assert.Single(game.Shots);
        for (int i = 1; i < 57; i++)
        {
            game.Tick(default, new(Move: i > 32 ? 1 : 0));
            Assert.Equal(hook.Recalling ? 1 : 0, cues.Count);
        }
        Assert.True(hook.Recalling && hook.Wrapped);
        Assert.Equal(game.Round.Hearts, game.Two.Health);
        game.Tick(default, new(Move: steal ? -1 : 1, Dash: steal));
        game.Tick(default, default);
        Assert.Equal(WeaponCue.HookRecall, Assert.Single(cues));
        Assert.Equal(steal ? game.Round.Hearts : game.Round.Hearts - 2, game.Two.Health);
        if (!steal) return;
        Assert.Same(hook, Assert.Single(game.Shots));
        Assert.True(hook.Returned && !hook.Recalling && hook.Owner == game.Two && hook.Velocity.X < 0);
    }
}
