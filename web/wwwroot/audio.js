const clips = [];
let context, master;
let available = typeof AudioContext !== 'undefined', muted = false;

function unavailable(error) {
  available = false;
  console.warn('Ricochet Post is continuing without sound.', error);
}

export const audio = {
  available: () => available,
  load: (wave, volume) => clips.push({ wave, volume }) - 1,
  unlock() {
    if (!available) return;
    try {
      if (!context) {
        context = new AudioContext();
        master = context.createGain();
        master.gain.value = muted ? 0 : 1;
        master.connect(context.destination);
      }
      if (context.state === 'suspended') context.resume().catch(unavailable);
    } catch (error) {
      unavailable(error);
    }
  },
  mute(value) {
    muted = value;
    if (master) master.gain.value = muted ? 0 : 1;
  },
  play(id) {
    if (!context || muted || !available) return;
    const clip = clips[id];
    clip.decoded ??= context.decodeAudioData(clip.wave.buffer);
    clip.decoded.then(buffer => {
      if (muted) return;
      const source = context.createBufferSource();
      source.buffer = buffer;
      const volume = context.createGain();
      volume.gain.value = clip.volume;
      source.connect(volume).connect(master);
      source.start();
    }).catch(unavailable);
  }
};
