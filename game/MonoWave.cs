using static RicochetPost.Sheets;

namespace RicochetPost;

public static class MonoWave
{
    internal static byte[] Encode(int rate, ReadOnlySpan<byte> pcm)
    {
        int padding = pcm.Length & 1;
        using var stream = new MemoryStream();
        using var wave = new BinaryWriter(stream);
        wave.Write("RIFF"u8);
        wave.Write(36 + pcm.Length + padding);
        wave.Write("WAVEfmt "u8);
        wave.Write(16);
        wave.Write((short)1);
        wave.Write((short)1);
        wave.Write(rate);
        wave.Write(rate);
        wave.Write((short)1);
        wave.Write((short)8);
        wave.Write("data"u8);
        wave.Write(pcm.Length);
        wave.Write(pcm);
        if (padding != 0) wave.Write((byte)0);
        return stream.ToArray();
    }

    public static byte[] Synthesize(SampleRow sample) => sample.Id switch
    {
        nameof(Sample.Zap) => Render(115, t => 0.8 * Slide(t, 1190, -9100, 23) + 0.2 * Click(t)),
        nameof(Sample.Boing) => Render(205, t => Math.Exp(-13 * t) *
            Math.Sin(Math.Tau * 286 * t + 8 * Math.Sin(Math.Tau * 14 * t))),
        _ => throw new ArgumentOutOfRangeException(nameof(sample))
    };

    public static byte[] Synthesize(CueRow cue)
    {
        var noise = new Random(523);
        double rustle = 0;
        double Paper(double t, double decay)
        {
            rustle = 0.45 * rustle + 0.55 * (2 * noise.NextDouble() - 1);
            return Math.Min(1, t * 800) * Math.Exp(-decay * t) * rustle;
        }

        // A stamp lands twice; the sorting bell answers at the start and end of each point.
        return cue.Id switch
        {
            nameof(Cue.Change) => Render(65, t => 0.65 * Slide(t, 490, -4500, 84) + 0.35 * Click(t - 0.023)),
            nameof(Cue.Start) => Render(290, t => 0.5 * Bell(t, 523) + 0.5 * Bell(t - 0.078, 784)),
            nameof(Cue.Jump) => Render(148, t => Slide(t, 235, 2800, 15)),
            nameof(Cue.Dash) => Render(137, t => 0.75 * Paper(t, 17) + 0.25 * Slide(t, 550, -3600, 15)),
            nameof(Cue.Return) => Render(173, t => 0.6 * Slide(t, 510, 7000, 24) + 0.4 * Bell(t - 0.024, 1397)),
            nameof(Cue.Chip) => Render(70, t => 0.65 * Paper(t, 61) + 0.35 * Click(t)),
            nameof(Cue.Collect) => Render(220, t => 0.5 * Bell(t, 988) + 0.5 * Bell(t - 0.054, 1319)),
            nameof(Cue.Block) => Render(166, t => 0.5 * Bell(t, 315) + 0.5 * Slide(t, 175, -610, 32)),
            nameof(Cue.Hit) => Render(131, t => 0.36 * Paper(t, 55) + 0.64 * Slide(t, 156, -940, 26)),
            nameof(Cue.Point) => Render(473, t => 0.32 * Bell(t, 784) + 0.3 * Bell(t - 0.085, 659)
                + 0.38 * Bell(t - 0.17, 1047)),
            _ => throw new ArgumentOutOfRangeException(nameof(cue))
        };
    }

    public static byte[] Synthesize(WeaponCue cue) => cue switch
    {
        WeaponCue.PinLock => Render(56, t => 0.55 * Click(t) + 0.85 * Click(t - 0.016)),
        WeaponCue.HookRecall => Render(92, Reel),
        _ => throw new ArgumentOutOfRangeException(nameof(cue))
    };

    private static double Slide(double t, double hz, double hzPerSecond, double decay)
    {
        double phase = Math.Tau * t * (hz + 0.5 * hzPerSecond * t);
        return Math.Exp(-decay * t) * (0.75 * Math.Sin(phase) + 0.25 * Math.Sin(2 * phase));
    }

    private static double Bell(double t, double hz)
    {
        if (t <= 0) return 0;
        double phase = Math.Tau * hz * t;
        return 0.73 * Math.Exp(-13 * t) * Math.Sin(phase) + 0.27 * Math.Exp(-39 * t) * Math.Sin(2.71 * phase);
    }

    private static double Click(double t) => t <= 0 ? 0 : Math.Exp(-118 * t) *
        (0.67 * Math.Sin(Math.Tau * 2060 * t) + 0.33 * Math.Sin(Math.Tau * 3320 * t));

    private static double Reel(double t)
    {
        // Dip, then climb as the line pulls taut.
        double turn = t - 0.03;
        double phase = Math.Tau * turn * (420 + 6800 * Math.Abs(turn));
        return Math.Min(1, t / 0.003) * (0.76 * Math.Sin(phase) + 0.24 * Math.Sin(2 * phase));
    }

    private static byte[] Render(int milliseconds, Func<double, double> signal)
    {
        const int rate = 24000;
        var pcm = new byte[rate * milliseconds / 1000];
        for (int i = 0; i < pcm.Length; i++)
        {
            double fade = Math.Min(1, (pcm.Length - 1 - i) / (rate * 0.02));
            pcm[i] = checked((byte)(128 + Math.Round(127 * fade * signal((double)i / rate))));
        }
        return Encode(rate, pcm);
    }
}
