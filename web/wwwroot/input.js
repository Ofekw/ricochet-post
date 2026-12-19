const keyNames = {
  ArrowLeft: 'Left', ArrowRight: 'Right', ArrowUp: 'Up', ArrowDown: 'Down',
  ShiftLeft: 'LeftShift', ShiftRight: 'RightShift', Slash: 'Slash',
  Space: 'Space', Enter: 'Enter', NumpadEnter: 'Enter', Escape: 'Escape',
  Backspace: 'Backspace', F8: 'F8', F11: 'F11'
};

export function controls(canvas, unlockAudio) {
  const down = new Set(), pressed = new Set(), characters = [];
  const point = [0, 0], previous = [0, 0];
  let buttons = 0, clicks = 0, wheel = 0;
  let samplePlay;
  let pads = [], padsAllowed = true;
  const held = new Uint16Array(4), tapped = new Uint16Array(4);

  function keyboard(event) {
    const name = keyNames[event.code] ?? (/^Key[A-Z]$/.test(event.code) ? event.code[3] : null);
    const digit = /^[0-9]$/.test(event.key);
    if (!name && !digit) return;
    if (event.type === 'keyup') {
      if (down.delete(name)) samplePlay?.();
      return;
    }
    if (event.metaKey || event.altKey || event.ctrlKey) return;
    event.preventDefault();
    if (event.repeat) return;
    unlockAudio();
    if (digit) characters.push(event.key.charCodeAt(0));
    if (name) {
      down.add(name);
      pressed.add(name);
      samplePlay?.();
    }
  }
  window.addEventListener('keydown', keyboard);
  window.addEventListener('keyup', keyboard);

  function pointer(event) {
    if (!event.isPrimary) return;
    if (event.type === 'pointerdown') {
      unlockAudio();
      canvas.setPointerCapture(event.pointerId);
    }
    const box = canvas.getBoundingClientRect();
    point[0] = (event.clientX - box.left) * canvas.width / box.width;
    point[1] = (event.clientY - box.top) * canvas.height / box.height;
    if (buttons !== event.buttons) {
      clicks |= event.buttons & ~buttons;
      buttons = event.buttons;
      samplePlay?.();
    }
  }
  for (const event of ['pointerdown', 'pointermove', 'pointerup']) canvas.addEventListener(event, pointer);
  canvas.addEventListener('pointercancel', () => {
    buttons = clicks = 0;
    samplePlay?.();
  });
  canvas.addEventListener('contextmenu', event => event.preventDefault());
  canvas.addEventListener('wheel', event => {
    event.preventDefault();
    wheel -= event.deltaY;
  }, { passive: false });

  function endFrame(onChange) {
    samplePlay = onChange;
    pressed.clear();
    characters.length = 0;
    clicks = wheel = 0;
    previous[0] = point[0];
    previous[1] = point[1];
  }

  return {
    poll() {
      if (!padsAllowed) return;
      try {
        pads = navigator.getGamepads?.() ?? [];
      } catch (error) {
        if (error.name !== 'SecurityError') throw error;
        console.warn('Gamepad access is blocked. Keyboard and mouse controls are still available.', error);
        padsAllowed = false;
        pads = [];
      }
      for (let i = 0; i < held.length; i++) {
        let mask = 0;
        const pad = pads[i];
        if (pad?.connected) {
          for (let j = 0; j < Math.min(pad.buttons.length, 16); j++)
            if (pad.buttons[j].pressed) mask |= 1 << j;
        }
        tapped[i] = mask & ~held[i];
        held[i] = mask;
      }
    },
    endFrame,
    reset() {
      endFrame();
      down.clear();
      buttons = 0;
    },
    // Menu navigation polls once per frame; gameplay also samples each transition.
    key: (name, edge) => edge ? pressed.has(name) : down.has(name) || (!samplePlay && pressed.has(name)),
    character: () => characters.shift() ?? 0,
    button: (mask, edge) => Boolean(mask & (edge ? clicks : buttons)),
    pointer: (axis, delta) => point[axis] - (delta ? previous[axis] : 0),
    wheel: () => wheel,
    time: () => performance.now() / 1000,
    pad: i => Boolean(pads[i]?.connected),
    padButton: (i, j, edge) => Boolean((edge ? tapped : held)[i] & (1 << j)),
    axis: (i, j) => j === 4 ? 2 * (pads[i].buttons[7]?.value ?? 0) - 1 : pads[i].axes[j] ?? 0
  };
}
