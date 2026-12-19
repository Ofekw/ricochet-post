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
    public void ExplicitLaunchDetectsMissingCuesBeforeOpeningAnAudioDevice()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            foreach (var game in Game.All) File.WriteAllBytes(Path.Combine(folder.FullName, game.Marker), []);
            var missing = Assert.Throws<FileNotFoundException>(() =>
                GameFiles.Open(["--soldat", folder.FullName, "--jj2", folder.FullName]));
            Assert.Contains(missing.FileName, Cue.All.Select(c => Path.Combine(folder.FullName, c.File)));
        }
        finally
        {
            foreach (var game in Game.All) File.Delete(Path.Combine(folder.FullName, game.Marker));
            folder.Delete();
        }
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
    public void CouriersHaveDistinctAnimatedSilhouettesAndCompleteArtwork()
    {
        static void CheckFrames(Animation clip)
        {
            Assert.True(clip.Fps > 0);
            Assert.NotEmpty(clip.Frames);
            Assert.All(clip.Frames, frame =>
            {
                Assert.Equal(frame.Width * frame.Height, frame.Pixels.Length);
                Assert.Contains(frame.Pixels, p => p.A == 0);
                Assert.Contains(frame.Pixels, p => p.A == 255);
            });
        }

        var bank = JazzBank.Load(GameFiles.Open([]));
        foreach (var pose in Pose.All)
        {
            var kite = bank.Get(Fighter.Jazz, pose);
            var stamp = bank.Get(Fighter.Spaz, pose);
            CheckFrames(kite);
            CheckFrames(stamp);
            Assert.NotEqual(kite.At(0).Pixels.Select(p => p.A), stamp.At(0).Pixels.Select(p => p.A));
        }
        foreach (var fighter in Fighter.All)
        {
            var run = bank.Get(fighter, Pose.Run);
            Assert.Contains(run.Frames, f => !f.Pixels.SequenceEqual(run.At(0).Pixels));
        }
        foreach (var art in Art.All) CheckFrames(bank.Get(art));
        foreach (var sample in Sample.All) Assert.Equal(MonoWave.Synthesize(sample), bank.Wave(sample));
    }

    [Fact]
    public void DispatchYardStartsEachCourierOverADigShaftWithASeparateRoofReplay()
    {
        var map = Arena.Load(GameFiles.Open([]));
        float radius = Motion.Arena.Radius;
        Assert.Equal(2 * Stage.Arena.CenterX, map.Start(Seat.One).X + map.Start(Seat.Two).X);
        Assert.True(map.Bonus(Pickup.Ammo).Y < 0);
        Assert.True(map.Bonus(Pickup.Shield).Y > 300);
        foreach (var seat in Seat.All)
        {
            var drop = seat == Seat.One ? Passage.WestDrop : Passage.EastDrop;
            float x = map.Start(seat).X - Arena.Origin.X;
            Assert.InRange(x, drop.Offset + radius, drop.Offset + drop.Span - radius);
            Assert.True(map.Start(seat, roof: true).Y < 0);
            foreach (bool roof in new[] { false, true })
            {
                var start = map.Start(seat, roof);
                Assert.False(map.Contact(start, radius, false, out _));
                Assert.True(map.Contact(start + new Vector2(0, 12), radius, false, out var contact));
                Assert.True(contact.Normal.Y < -0.8f);
            }
        }
        foreach (var pickup in Pickup.All)
            Assert.False(map.Contact(map.Bonus(pickup), 18, false, out _), $"Buried {pickup.Name}.");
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
