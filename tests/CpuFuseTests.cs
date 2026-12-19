using System.Numerics;
using RicochetPost;
using Xunit;
using static RicochetPost.Sheets;

public class CpuFuseTests
{
    private static Duel Start(int seed, CpuRow difficulty)
    {
        var arena = Arena.Load(GameFiles.Open([]));
        arena.SelectMap(seed);
        var duel = new Duel(arena);
        duel.Configure(new GameSettings { [Dial.Loadout] = (int)Loadout.FuseOnly }, difficulty);
        duel.Tick(new(Fire: true), default);
        for (int i = 0; i < 3 * Motion.Arena.TickHz && duel.Phase == Phase.Countdown; i++)
            duel.Tick(default, default);
        Assert.Equal(Phase.Fight, duel.Phase);
        return duel;
    }

    [Fact]
    public void CrackedKeepsItsDashWhenAFusePlantsAcrossTheArena()
    {
        var duel = Start(3, Cpu.Cracked);
        duel.Tick(new(Aim: Vector2.UnitY, Fire: true), default);
        var charge = Assert.Single(duel.Shots);
        for (int i = 0; i < 10 && !charge.Armed; i++) duel.Tick(default, default);
        Assert.True(charge.Armed);

        for (int i = 0; i < Motion.Arena.TickHz && duel.Shots.Contains(charge); i++)
        {
            Assert.True(Arena.Delta(charge.Position, duel.Two.Position).Length() >
                Weapon.Fuse.Crater + Motion.Arena.Radius);
            duel.Tick(default, default);
            Assert.Equal(0, duel.Two.DashCooldown);
        }
        Assert.DoesNotContain(charge, duel.Shots);
    }

    [Fact]
    public void HardCanKickAnArmedChargeBackFromTheRunway()
    {
        var duel = Start(1, Cpu.Hard);
        duel.Tick(new(Aim: new(1, -0.08f), Fire: true), default);
        var charge = Assert.Single(duel.Shots);
        for (int i = 0; i < Motion.Arena.TickHz && !charge.Armed; i++) duel.Tick(default, default);
        Assert.True(charge.Armed);
        Assert.Same(duel.One, charge.Owner);
        Assert.False(duel.Two.Dashing);

        for (int i = 0; i < Motion.Arena.TickHz && charge.Armed && duel.Shots.Contains(charge); i++)
            duel.Tick(default, default);
        Assert.True(charge.Returned);
        Assert.Same(duel.Two, charge.Owner);
    }
}
