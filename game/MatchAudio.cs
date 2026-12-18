using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed class MatchAudio : IDisposable
{
    private readonly Dictionary<CueRow, Sound> cues = [];
    private readonly Dictionary<SampleRow, Sound> samples = [];
    public bool Available { get; }
    public bool Muted
    {
        get;
        set
        {
            field = value;
            if (Available) SetMasterVolume(value ? 0 : 1);
        }
    }

    public MatchAudio(GameFiles files, JazzBank bank, GameMenu menu)
    {
        InitAudioDevice();
        Available = IsAudioDeviceReady();
        if (!Available)
        {
            Console.Error.WriteLine("No audio output available. Playing without sound.");
            return;
        }
        foreach (var cue in Cue.All)
        {
            var sound = LoadSound(files.Require(cue.Game, cue.File));
            if (!IsSoundValid(sound)) throw new InvalidDataException($"Cannot play {cue.File}.");
            SetSoundVolume(sound, cue.Volume);
            cues.Add(cue, sound);
        }
        foreach (var sample in Sample.All)
        {
            var wave = LoadWaveFromMemory(".wav", bank.Wave(sample));
            if (!IsWaveValid(wave)) throw new InvalidDataException($"Cannot decode {sample.Id}.");
            var sound = LoadSoundFromWave(wave);
            UnloadWave(wave);
            if (!IsSoundValid(sound)) throw new InvalidDataException($"Cannot play {sample.Id}.");
            SetSoundVolume(sound, sample.Volume);
            samples.Add(sample, sound);
        }
        void Play(CueRow cue) { if (!Muted) PlaySound(cues[cue]); }
        menu.Click += () => Play(Cue.Change);
        menu.Match.PlayCue += Play;
        menu.Match.PlaySample += sample => { if (!Muted) PlaySound(samples[sample]); };
    }

    public void Dispose()
    {
        if (!Available) return;
        foreach (var sound in cues.Values) UnloadSound(sound);
        foreach (var sound in samples.Values) UnloadSound(sound);
        CloseAudioDevice();
    }
}
