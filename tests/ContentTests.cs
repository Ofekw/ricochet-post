using System.Buffers.Binary;
using System.Numerics;
using RicochetPost;
using Xunit;
using static RicochetPost.Sheets;

public class ContentTests
{
    [Fact]
    public void StandaloneLaunchCannotResolvePrivateGameFiles()
    {
        var files = GameFiles.Open([]);
        Assert.Throws<InvalidOperationException>(() => files.Require(Stage.Arena.Host, Stage.Arena.Map));
    }

    [Fact]
    public void ExplicitLaunchCannotSilentlyUseTheLocalCopyOfAMissingGame()
    {
        var missing = Assert.Throws<ArgumentException>(() => GameFiles.Open(["--soldat", "."]));
        Assert.Contains("--jj2", missing.Message);

        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var invalid = Assert.Throws<FileNotFoundException>(() => GameFiles.Open(["--soldat", path, "--jj2", path]));
        Assert.Contains(path, invalid.Message);
        Assert.Contains(Game.Soldat.Marker, invalid.Message);
    }

    [Fact]
    public void EveryStandaloneSoundHasDistinctPlayableAudio()
    {
        var waves = Cue.All.Select(MonoWave.Synthesize)
            .Concat(Sample.All.Select(MonoWave.Synthesize))
            .Concat(Enum.GetValues<WeaponCue>().Select(MonoWave.Synthesize));
        var heard = new HashSet<string>();
        foreach (var wave in waves)
        {
            Assert.True(wave.AsSpan(0, 4).SequenceEqual("RIFF"u8));
            Assert.True(wave.AsSpan(8, 8).SequenceEqual("WAVEfmt "u8));
            Assert.Equal(24000, BinaryPrimitives.ReadInt32LittleEndian(wave.AsSpan(24)));
            int count = BinaryPrimitives.ReadInt32LittleEndian(wave.AsSpan(40));
            var pcm = wave.AsSpan(44, count).ToArray();
            Assert.True(pcm.Min() < 96 && pcm.Max() > 160);
            Assert.Equal(128, pcm[0]);
            Assert.Equal(128, pcm[^1]);
            Assert.True(heard.Add(Convert.ToBase64String(pcm)), "Two actions have the same sound.");
        }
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

    [Fact]
    public void RemixedArenasVaryBySeedAndKeepStartsAndPickupsClear()
    {
        var map = Arena.Load(GameFiles.Open([]));
        var layouts = new HashSet<string>();
        string Footprint()
        {
            var solid = new List<char>();
            for (int y = 10; y < Arena.Size.Y; y += 20)
                for (int x = 10; x < Arena.Size.X; x += 20)
                    solid.Add(map.Contact(Arena.Origin + new Vector2(x, y), 1, false, out _) ? '#' : '.');
            return new string(solid.ToArray());
        }

        var classic = Footprint();
        for (int seed = 1; seed <= 32; seed++)
        {
            map.SelectMap(seed);
            Assert.True(layouts.Add(Footprint()), $"Duplicate layout at seed {seed}.");
            foreach (var seat in Seat.All)
            foreach (bool roof in new[] { false, true })
            {
                var start = map.Start(seat, roof);
                Assert.False(map.Contact(start, Motion.Arena.Radius, false, out _), $"Blocked spawn {start} on {seed}.");
                var feet = start + new Vector2(0, 12);
                Assert.True(map.Contact(feet, Motion.Arena.Radius, false, out var support));
                if (roof)
                {
                    float ledge = feet.Y + Motion.Arena.Radius - support.Depth - Arena.Origin.Y;
                    Assert.InRange(ledge, Generator.Remix.HighRoof, Generator.Remix.LowRoof);
                }
            }
            foreach (var pickup in Pickup.All)
                Assert.False(map.Contact(map.Bonus(pickup), 18, false, out _), $"Buried {pickup.Name} on {seed}.");
        }
        var last = Footprint();
        map.SelectMap(0);
        Assert.Equal(classic, Footprint());
        map.SelectMap(32);
        Assert.Equal(last, Footprint());
    }
}
