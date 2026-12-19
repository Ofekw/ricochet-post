import { audio } from './audio.js';
import { controls } from './input.js';
import { drawing } from './canvas.js';

const canvas = document.querySelector('canvas');
const status = document.querySelector('[role=status]');
const input = controls(canvas, audio.unlock);

function failed(error) {
  console.error(error);
  canvas.hidden = true;
  status.textContent = 'Ricochet Post stopped. Reload the page in a WebAssembly-capable browser to try again.';
  status.hidden = false;
}

function run(width, height, draw, samplePlay) {
  canvas.width = width;
  canvas.height = height;
  let previous, lostFocus = false;
  function blur() {
    input.reset();
    lostFocus = true;
    previous = undefined;
  }
  window.addEventListener('blur', blur);
  document.addEventListener('visibilitychange', () => { if (document.hidden) blur(); });

  function frame(now) {
    try {
      // Background tabs can stop painting entirely. Deliver the pause even after refocus.
      const focused = !lostFocus && !document.hidden && document.hasFocus();
      lostFocus = false;
      input.poll();
      const playing = draw((now - (previous ?? now)) / 1000, focused, Boolean(document.fullscreenElement));
      previous = now;
      input.endFrame(playing ? samplePlay : undefined);
      if (canvas.hidden) {
        status.hidden = true;
        canvas.hidden = false;
      }
      requestAnimationFrame(frame);
    } catch (error) {
      failed(error);
    }
  }
  requestAnimationFrame(frame);
}

function fullscreen(enabled) {
  if (!document.fullscreenEnabled) {
    console.warn('Fullscreen is unavailable in this browser.');
    return;
  }
  const request = enabled ? document.documentElement.requestFullscreen() : document.exitFullscreen();
  request.catch(error => console.warn('The browser declined the fullscreen change.', error));
}

function capture() {
  canvas.toBlob(blob => {
    if (!blob) {
      console.error('Could not capture the game image.');
      return;
    }
    const link = document.createElement('a');
    link.download = `ricochet-post-${Date.now()}.png`;
    link.href = URL.createObjectURL(blob);
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  });
}

async function start() {
  const { dotnet } = await import('./_framework/dotnet.js');
  const runtime = await dotnet.create();
  runtime.setModuleImports('game', { run, input, canvas: drawing(canvas), audio, fullscreen, capture });
  await runtime.runMain();
}

start().catch(failed);
