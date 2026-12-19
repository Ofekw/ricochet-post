using System.Numerics;
using RicochetPost;
using Xunit;
using static RicochetPost.Sheets;

public class CpuDriverTests
{
    private readonly Arena arena = Arena.Load(GameFiles.Open([]));

    private Duel Start(GameSettings settings, CpuRow difficulty, FighterRow fighter, Duel? rematch = null)
    {
        var duel = rematch ?? new Duel(arena);
        duel.Configure(settings, difficulty, fighter);
        duel.Tick(new(Fire: true), default);
        for (int i = 0; i < 3 * Motion.Arena.TickHz && duel.Phase == Phase.Countdown; i++)
            duel.Tick(default, default);
        Assert.Equal(Phase.Fight, duel.Phase);
        return duel;
    }

    [Fact]
    public void AShortRangeChaseCanBackOutFromUnderTheCatch()
    {
        arena.SelectMap(460);
        var duel = Start(new GameSettings
        {
            [Dial.Target] = 1,
            [Dial.Loadout] = (int)Loadout.FurnaceOnly
        }, Cpu.Cracked, Fighter.Jazz);

        for (int i = 0; i < 30 * Motion.Arena.TickHz && duel.Phase != Phase.Won; i++)
            duel.Tick(default, default);

        Assert.Same(duel.Two, duel.Winner);
    }

    [Fact]
    public void AHookChaseCanEscapeRepeatedLandingsAndFinishTheRematch()
    {
        arena.SelectMap(803);
        var settings = new GameSettings { [Dial.Target] = 1, [Dial.StartingAmmo] = 6 };
        var duel = Start(settings, Cpu.Cracked, Fighter.Jazz);
        for (int i = 0; i < 10 * Motion.Arena.TickHz && duel.Phase != Phase.Won; i++)
            duel.Tick(default, default);
        Assert.Equal(Phase.Won, duel.Phase);

        duel = Start(settings, Cpu.Cracked, Fighter.Jazz, duel);
        Assert.True(duel.Two.Position.X < duel.One.Position.X);
        // Reverse once, then let the shots knock P1 onto the far catch.
        for (int i = 0; i < 30 * Motion.Arena.TickHz && duel.Phase != Phase.Won; i++)
            duel.Tick(new(Move: i < 18 ? -1 : i < 74 ? 1 : 0), default);

        Assert.Same(duel.Two, duel.Winner);
    }

    [Fact]
    public void AFullHealthPatchDoesNotDivertCrackedFromItsOpening()
    {
        arena.SelectMap(2);
        Vector2 Opening(bool enabled)
        {
            var settings = new GameSettings();
            if (!enabled) settings[Dial.PowerRate] = 0;
            var duel = Start(settings, Cpu.Cracked, Fighter.Jazz);
            Assert.Equal(enabled, duel.Available(Pickup.Patch));
            for (int i = 0; i < Motion.Arena.TickHz; i++) duel.Tick(default, default);
            Assert.Equal(duel.Round.Hearts, duel.Two.Health);
            return duel.Two.Position;
        }

        Assert.Equal(Opening(false), Opening(true));
    }

    [Fact]
    public void CrackedCannotFollowAnUnseenTurnUnderVeil()
    {
        arena.SelectMap(1);
        Duel TakeVeilAndTurn(int move)
        {
            var duel = Start(new GameSettings
            {
                [Dial.Loadout] = (int)Loadout.BlasterOnly,
                [Dial.BlasterHole] = 0,
                [Dial.ShieldRate] = 0,
                [Dial.Power] = 5
            }, Cpu.Cracked, Fighter.Spaz);
            for (int i = 0; i < 2 * Motion.Arena.TickHz && !duel.One.Concealed; i++)
                duel.Tick(new(Move: -1, Dash: i == 0), default);
            Assert.True(duel.One.Concealed);
            for (int i = 0; i < Motion.Arena.TickHz / 4; i++)
                duel.Tick(new(Move: move, Jump: move > 0 && i == 0), default);
            Assert.True(duel.One.Concealed);
            return duel;
        }

        var run = TakeVeilAndTurn(-1);
        var turn = TakeVeilAndTurn(1);
        Assert.NotEqual(run.One.Position, turn.One.Position);
        Assert.Equal(run.Two.Position, turn.Two.Position);
        Assert.Equal(run.Two.Aim, turn.Two.Aim);
    }

    [Theory]
    [InlineData(1, "Relay")]
    [InlineData(2, "Rush")]
    public void CrackedCanTakeTheOfferedPowerWhileCarryingBouncers(int choice, string power)
    {
        // This opening keeps Cracked on the runway instead of jumping toward the high ward.
        arena.SelectMap(4);
        var duel = Start(new GameSettings { [Dial.StartingAmmo] = 6, [Dial.Power] = choice },
            Cpu.Cracked, Fighter.Spaz);
        for (int i = 0; i < Motion.Arena.TickHz && duel.Two.Power == null; i++)
            duel.Tick(default, default);

        Assert.Equal(power, duel.Two.Power?.Id);
        Assert.Equal(Weapon.Bouncer, duel.Two.CurrentWeapon);
    }
}
