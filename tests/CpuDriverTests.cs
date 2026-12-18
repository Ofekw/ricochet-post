using RicochetPost;
using Xunit;
using static RicochetPost.Sheets;

public class CpuDriverTests
{
    private readonly Arena arena = Arena.Load(GameFiles.Open([]));

    private Duel Start(GameSettings settings, CpuRow difficulty, FighterRow fighter)
    {
        var duel = new Duel(arena);
        duel.Configure(settings, difficulty, fighter);
        duel.Tick(new(Fire: true), default);
        for (int i = 0; i < 3 * Motion.Arena.TickHz && duel.Phase == Phase.Countdown; i++)
            duel.Tick(default, default);
        Assert.Equal(Phase.Fight, duel.Phase);
        return duel;
    }

    [Fact]
    public void CrackedCanPickUpRelayWhileCarryingBouncers()
    {
        var duel = Start(new GameSettings { [Dial.StartingAmmo] = 6 }, Cpu.Cracked, Fighter.Spaz);
        for (int i = 0; i < Motion.Arena.TickHz && duel.Two.Power == null; i++)
            duel.Tick(default, default);

        Assert.Equal(Pickup.Relay, duel.Two.Power);
        Assert.Equal(Weapon.Bouncer, duel.Two.CurrentWeapon);
    }
}
