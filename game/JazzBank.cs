using System.Buffers.Binary;
using System.IO.Compression;
using Raylib_cs;
using static RicochetPost.Sheets;

namespace RicochetPost;

public sealed record SpriteFrame(int Width, int Height, int OffsetX, int OffsetY, Color[] Pixels);
public sealed record Animation(SpriteFrame[] Frames, float Fps)
{
    public SpriteFrame At(float seconds) => Frames[(int)(seconds * Fps) % Frames.Length];
}

public sealed class JazzBank
{
    private readonly Dictionary<(int Set, int Index), Animation> clips = [];
    private readonly Dictionary<SampleRow, byte[]> waves = [];

    public Animation Get(FighterRow fighter, PoseRow pose) => clips[(fighter.Set, pose.Index)];
    public Animation Get(ArtRow art) => clips[(art.Set, art.Index)];
    public byte[] Wave(SampleRow sample) => waves[sample];

    private static void Require(bool valid, string part)
    {
        if (!valid) throw new InvalidDataException($"Invalid {part}. Use the unmodified {Archive.Sprites.Companion.Title} files.");
    }

    private static byte[] Inflate(BinaryReader file, int compressed, int size)
    {
        Require(compressed is > 0 and <= 16_777_216 && size is > 0 and <= 16_777_216, "compressed block");
        using var data = new MemoryStream(file.ReadBytes(compressed));
        using var z = new ZLibStream(data, CompressionMode.Decompress);
        byte[] bytes = new byte[size];
        z.ReadExactly(bytes);
        Require(z.ReadByte() == -1, "block size");
        return bytes;
    }

    private static int Int(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadInt32LittleEndian(data[at..]);
    private static int Short(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadInt16LittleEndian(data[at..]);

    private static Color[] ReadPalette(string file)
    {
        using var tiles = new BinaryReader(File.OpenRead(file));
        tiles.BaseStream.Position = 180;
        Require(tiles.ReadUInt32() == 0x454C4954, "TILE palette");
        tiles.BaseStream.Position = 230;
        int packed = tiles.ReadInt32(), plain = tiles.ReadInt32();
        tiles.BaseStream.Position = 262;
        var bytes = Inflate(tiles, packed, plain);
        Require(bytes.Length >= 1024, "palette length");
        // Transparency is carried by skipped pixels in ALIB, not the fourth palette byte.
        var palette = new Color[256];
        for (int i = 0; i < 256; i++)
            palette[i] = new Color(bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], (byte)255);
        return palette;
    }

    internal static JazzBank CreateOriginal()
    {
        var bank = new JazzBank();
        foreach (var fighter in Fighter.All)
        foreach (var pose in Pose.All)
            bank.clips.Add((fighter.Set, pose.Index), OriginalSprites.Courier(fighter.Set, pose));
        foreach (var art in Art.All)
            bank.clips.Add((art.Set, art.Index), OriginalSprites.Icon(art));
        foreach (var sample in Sample.All)
            bank.waves.Add(sample, MonoWave.Synthesize(sample));
        return bank;
    }

    public static JazzBank Load(GameFiles files)
    {
        if (files.IsStandalone) return CreateOriginal();
        var source = Archive.Sprites;
        var palette = ReadPalette(files.Require(source.Companion, source.Palette));
        using var file = new BinaryReader(File.OpenRead(files.Require(source.Companion, source.Library)));
        Require(file.ReadUInt32() == 0x42494C41, "ALIB header");
        file.BaseStream.Position = 24;
        Require(file.ReadInt32() == source.SetCount, "animation set count");
        var bank = new JazzBank();
        var poses = from fighter in Fighter.All from pose in Pose.All select (fighter.Set, pose.Index);
        var requests = poses.Concat(Art.All.Select(art => (art.Set, art.Index))).Distinct().ToLookup(key => key.Set);
        foreach (var set in requests.Select(g => g.Key).Union(Sample.All.Select(s => s.Set)))
        {
            Require(set >= 0 && set < source.SetCount, "animation set number");
            file.BaseStream.Position = 28 + 4 * set;
            file.BaseStream.Position = file.ReadUInt32();
            Require(file.ReadUInt32() == 0x4D494E41, "ANIM header");
            int anims = file.ReadByte(), sampleCount = file.ReadByte(), frameCount = file.ReadUInt16();
            file.ReadInt32(); // cumulative sample count from earlier sets
            var sizes = new (int Packed, int Plain)[4];
            for (int i = 0; i < 4; i++) sizes[i] = (file.ReadInt32(), file.ReadInt32());
            byte[] Block(int i) => Inflate(file, sizes[i].Packed, sizes[i].Plain);
            var info = Block(0);
            var frames = Block(1);
            var pixels = Block(2);
            Require(info.Length == 8 * anims && frames.Length == 24 * frameCount, "frame directory");
            int first = 0;
            var wanted = requests[set].Select(key => key.Index).ToHashSet();
            Require(wanted.All(i => i >= 0 && i < anims), "animation number");
            for (int i = 0; i < anims; i++)
            {
                int count = Short(info, i * 8), fps = Short(info, i * 8 + 2);
                Require(count >= 0 && first + count <= frameCount, "frame range");
                if (wanted.Contains(i))
                {
                    Require(count > 0 && fps > 0, "animation timing");
                    var clip = new SpriteFrame[count];
                    for (int j = 0; j < count; j++)
                        clip[j] = Decode(frames.AsSpan((first + j) * 24, 24), pixels, palette);
                    bank.clips.Add((set, i), new(clip, fps));
                }
                first += count;
            }
            var samples = Sample.All.Where(s => s.Set == set).ToArray();
            if (samples.Length == 0) continue;
            var audio = Block(3);
            foreach (var sample in samples)
            {
                Require(sample.Index < sampleCount, "sample number");
                int start = 0;
                for (int j = 0; j < sample.Index; j++)
                {
                    Require(start <= audio.Length - 4, "sample offset");
                    int length = Int(audio, start);
                    Require(length > 0 && length <= audio.Length - start, "sample length");
                    start += length;
                }
                bank.waves.Add(sample, ToWave(audio.AsSpan(start)));
            }
        }
        return bank;
    }

    private static SpriteFrame Decode(ReadOnlySpan<byte> frame, ReadOnlySpan<byte> image, Color[] palette)
    {
        int width = Short(frame, 0), height = Short(frame, 2), pos = Int(frame, 16);
        Require(width is > 0 and <= 512 && height is > 0 and <= 512 &&
            pos >= 0 && pos <= image.Length - 4 && (Short(image, pos) & 0x7fff) == width &&
            Short(image, pos + 2) == height, "sprite size");
        pos += 4;
        var output = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            int x = 0;
            while (true)
            {
                Require(pos < image.Length, "sprite row");
                int code = image[pos++];
                if (code == 128) break;
                int run = code & 127;
                Require(x + run <= width, "sprite run length");
                if (code < 128) x += run;
                else
                {
                    Require(run <= image.Length - pos, "sprite color run");
                    for (int i = 0; i < run; i++) output[y * width + x++] = palette[image[pos++]];
                }
            }
        }
        return new(width, height, Short(frame, 8), Short(frame, 10), output);
    }

    private static byte[] ToWave(ReadOnlySpan<byte> record)
    {
        Require(record.Length >= 88 && record[4..8].SequenceEqual("RIFF"u8) &&
            record[12..20].SequenceEqual("AS  SAMP"u8) && Short(record, 64) == 0, "8-bit sound");
        int length = Int(record, 68), rate = Int(record, 80);
        Require(length > 0 && length <= record.Length - 88 && length <= Int(record, 0) - 88 &&
            rate is >= 4000 and <= 96000, "sample data");
        // JJ2 stores signed 8-bit PCM; WAV uses unsigned samples.
        var pcm = record.Slice(84, length).ToArray();
        for (int i = 0; i < pcm.Length; i++) pcm[i] ^= 128;
        return MonoWave.Encode(rate, pcm);
    }
}
