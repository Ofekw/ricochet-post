using System.Numerics;
using RicochetPost;
using Xunit;
using static RicochetPost.Sheets;

public class ContentTests
{
    [Fact]
    public void ExplicitLaunchCannotSilentlyUseTheLocalCopyOfAMissingGame()
    {
        var missing = Assert.Throws<ArgumentException>(() => GameFiles.Open(["--soldat", "."]));
        Assert.Contains("--jj2", missing.Message);
    }

    [Fact]
    public void LocalAnimationBanksHaveTransparentFramesAndBothFightersAreDistinct()
    {
        var bank = JazzBank.Load(GameFiles.Open([]));
        var first = bank.Get(Fighter.Jazz, Pose.Stand).Frames[0];
        var second = bank.Get(Fighter.Spaz, Pose.Stand).Frames[0];
        Assert.Equal((34, 48), (first.Width, first.Height));
        Assert.Equal((30, 42), (second.Width, second.Height));
        Assert.Contains(first.Pixels, p => p.A == 0);
        Assert.Contains(first.Pixels, p => p.A == 255 && p.G > p.R + 50);
        Assert.Contains(second.Pixels, p => p.A == 255 && p.R > p.G + 50);
        Assert.All(Art.All, art => Assert.All(bank.Get(art).Frames,
            frame => Assert.Contains(frame.Pixels, color => color.A != 0)));
        Assert.All(Sample.All, sound =>
        {
            var wave = bank.Wave(sound);
            Assert.True(wave.AsSpan(0, 4).SequenceEqual("RIFF"u8));
            Assert.Contains(wave.Skip(44), sample => sample > 160);
        });
    }

    [Fact]
    public void Arena3UsesRealStartsAndOppositeBonusRoutes()
    {
        var files = GameFiles.Open([]);
        var map = Arena.Load(files);
        Assert.Equal(new Vector2(-216, 123), map.Start(Seat.One));
        Assert.Equal(new Vector2(358, 117), map.Start(Seat.Two));
        Assert.True(map.Bonus(Pickup.Ammo).Y < 0);
        Assert.True(map.Bonus(Pickup.Shield).Y > 300);
        Assert.All(Seat.All, seat =>
        {
            var start = map.Start(seat);
            Assert.False(map.Contact(start, 20, false, out _));
            Assert.True(map.Contact(start + new Vector2(0, 12), 20, false, out var contact));
            Assert.True(contact.Normal.Y < -0.8f);
        });
    }
}
