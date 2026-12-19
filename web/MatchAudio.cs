using System.Runtime.InteropServices.JavaScript;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed partial class MatchAudio
{
    [JSImport("audio.available", "game")]
    private static partial bool IsAvailable();
    [JSImport("audio.load", "game")]
    private static partial int Load(byte[] wave, float volume);
    [JSImport("audio.play", "game")]
    private static partial void Play(int id);
    [JSImport("audio.mute", "game")]
    private static partial void Mute(bool muted);

    public bool Available => IsAvailable();
    public bool Muted
    {
        get;
        set
        {
            field = value;
            Mute(value);
        }
    }

    public MatchAudio(JazzBank bank, GameMenu menu)
    {
        if (!Available) return;
        var cues = Cue.All.ToDictionary(c => c, c => Load(MonoWave.Synthesize(c), c.Volume));
        var samples = Sample.All.ToDictionary(s => s, s => Load(bank.Wave(s), s.Volume));
        var weapons = Enum.GetValues<WeaponCue>().ToDictionary(c => c, c => Load(MonoWave.Synthesize(c), 0.32f));
        menu.Click += () => Play(cues[Cue.Change]);
        menu.Match.PlayCue += cue => Play(cues[cue]);
        menu.Match.PlaySample += sample => Play(samples[sample]);
        menu.Match.PlayWeaponCue += cue => Play(weapons[cue]);
    }
}
