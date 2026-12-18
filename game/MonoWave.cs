namespace RicochetPost;

internal static class MonoWave
{
    public static byte[] Encode(int rate, ReadOnlySpan<byte> pcm)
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

    public static byte[] Synthesize(WeaponCue cue) => cue switch
    {
        WeaponCue.PinLock => Render(56, t => 0.55 * Click(t) + 0.85 * Click(t - 0.016)),
        WeaponCue.HookRecall => Render(92, Reel),
        _ => throw new ArgumentOutOfRangeException(nameof(cue))
    };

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
