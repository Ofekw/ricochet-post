using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed class MatchAudio : IDisposable
{
    private readonly Dictionary<CueRow, Sound> cues = [];
    private readonly Dictionary<SampleRow, Sound> samples = [];
    private readonly Dictionary<WeaponCue, Sound> weaponCues = [];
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
            samples.Add(sample, Decode(sample.Id, bank.Wave(sample), sample.Volume));
        foreach (var cue in Enum.GetValues<WeaponCue>())
            weaponCues.Add(cue, Decode(cue.ToString(), MonoWave.Synthesize(cue), 0.32f));
        void Play(CueRow cue) { if (!Muted) PlaySound(cues[cue]); }
        menu.Click += () => Play(Cue.Change);
        menu.Match.PlayCue += Play;
        menu.Match.PlaySample += sample => { if (!Muted) PlaySound(samples[sample]); };
        menu.Match.PlayWeaponCue += cue => { if (!Muted) PlaySound(weaponCues[cue]); };
    }

    private static Sound Decode(string id, byte[] data, float volume)
    {
        var wave = LoadWaveFromMemory(".wav", data);
        if (!IsWaveValid(wave)) throw new InvalidDataException($"Cannot decode {id}.");
        var sound = LoadSoundFromWave(wave);
        UnloadWave(wave);
        if (!IsSoundValid(sound)) throw new InvalidDataException($"Cannot play {id}.");
        SetSoundVolume(sound, volume);
        return sound;
    }

    public void Dispose()
    {
        if (!Available) return;
        foreach (var sound in cues.Values) UnloadSound(sound);
        foreach (var sound in samples.Values) UnloadSound(sound);
        foreach (var sound in weaponCues.Values) UnloadSound(sound);
        CloseAudioDevice();
    }
}
