import assert from 'node:assert/strict';
import { once } from 'node:events';
import { readFile, readdir } from 'node:fs/promises';
import { createServer } from 'node:http';
import { extname, join, relative, sep } from 'node:path';
import test from 'node:test';
import { chromium } from 'playwright-core';

test('the published WebAssembly game plays below the Pages project path', async t => {
  const root = process.argv[2];
  assert.ok(root, 'Pass the published wwwroot directory.');
  const prefix = '/ricochet-post/';
  const types = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm' };
  const notices = ['LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT'].map(name => `${prefix}_framework/${name}`);
  const assets = new Map();
  for (const entry of await readdir(root, { recursive: true, withFileTypes: true })) {
    if (entry.isDirectory()) continue;
    const path = join(entry.parentPath, entry.name);
    const url = prefix + relative(root, path).split(sep).join('/');
    const type = notices.includes(url) ? 'text/plain' : types[extname(entry.name)];
    assert.ok(entry.isFile() && type, `Unexpected site file: ${url}`);
    assets.set(url, { type, data: await readFile(path) });
  }
  for (const url of notices) assert.ok(assets.get(url)?.data.length, `Missing runtime notice: ${url}`);
  const server = createServer((req, res) => {
    const asset = assets.get(req.url === prefix ? prefix + 'index.html' : req.url);
    if (!asset) return res.writeHead(404).end();
    if (req.url === prefix + 'index.html') res.setHeader('Permissions-Policy', 'gamepad=()');
    res.writeHead(200, { 'Content-Type': asset.type }).end(asset.data);
  });
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  t.after(() => server.close());
  const browser = await chromium.launch({ channel: 'chrome' });
  t.after(() => browser.close());
  const page = await browser.newPage({ viewport: { width: 1024, height: 768 } });
  page.setDefaultTimeout(25000);
  const url = `http://127.0.0.1:${server.address().port}${prefix}`;
  const errors = [], wasm = [];
  page.on('pageerror', error => errors.push(error.message));
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
  page.on('requestfailed', request => errors.push(request.url()));
  page.on('response', response => {
    if (!response.ok() || !response.url().startsWith(url)) errors.push(response.url());
    if (response.url().endsWith('.wasm')) wasm.push(response.url());
  });

  // Observe the game's output at the browser boundary, without a debug API in the build.
  await page.addInitScript(() => {
    const draw = CanvasRenderingContext2D.prototype.fillText;
    window.labels = new Set();
    CanvasRenderingContext2D.prototype.fillText = function (label, ...args) {
      window.labels.add(label);
      return draw.call(this, label, ...args);
    };
    const start = AudioBufferSourceNode.prototype.start;
    window.sounds = [];
    AudioBufferSourceNode.prototype.start = function (...args) {
      start.apply(this, args);
      if (this.context.state === 'running' && this.buffer.getChannelData(0).some(value => value !== 0))
        window.sounds.push(Math.round(this.buffer.duration * 1000));
    };
  });
  const screen = page.locator('canvas');
  const painted = async (...labels) => {
    await page.waitForFunction(values => values.some(value => window.labels.has(value)), labels);
    await page.evaluate(() => window.labels.clear());
  };
  const point = async (x, y) => {
    const box = await screen.boundingBox();
    const viewport = page.viewportSize();
    const scale = Math.min(viewport.width / 1600, viewport.height / 900);
    assert.ok(Math.abs(box.width - scale * 1600) < 1 && Math.abs(box.height - scale * 900) < 1);
    return [box.x + x * box.width / 1600, box.y + y * box.height / 900];
  };
  const click = async (x, y) => page.mouse.click(...await point(x, y));
  const press = key => page.keyboard.press(key);
  const loadout = async () => {
    await click(260, 552);
    await painted('MATCH RULES');
    await click(280, 249);
    await painted('WEAPON TYPES');
  };
  // The synthesized cues have distinct lengths, even when Chrome resamples them.
  const heard = (...durations) => page.waitForFunction(
    values => window.sounds.find(ms => values.includes(ms)), durations);
  try {
    await page.goto(url);
    await screen.waitFor();
    await page.waitForFunction(() => window.labels.has('SOLO'));
    assert.equal(await page.evaluate(() => window.labels.has('QUIT')), false, 'Browser tabs have no desktop Quit action');
    assert.ok(wasm.some(path => path.includes('/dotnet.native.')), 'Missing .NET WebAssembly runtime');
    assert.ok(wasm.some(path => path.includes('/RicochetPost.Web.')), 'Missing game assembly');
    assert.deepEqual(await page.evaluate(() => window.sounds), []);

    await loadout();
    await page.mouse.move(...await point(600, 240));
    await page.evaluate(() => new Promise(requestAnimationFrame));
    await click(1340, 140);
    await painted('BLASTER ONLY');
    await page.setViewportSize({ width: 1450, height: 650 });
    await click(1340, 140);
    await painted('BOUNCER ONLY');
    await page.waitForFunction(() => window.sounds.length > 0);
    await press('r');
    await painted('MIXED');
    await press('Escape');
    await painted('MATCH RULES');
    await press('Escape');
    await painted('SOLO');

    await click(350, 456);
    await painted('CHOOSE MAP');
    await page.keyboard.type('0713');
    await painted('MIX 0713');
    await click(315, 450);
    await painted('0000');
    await press('Escape');
    await painted('SOLO');

    await click(200, 230);
    await painted('DIFFICULTY');
    await press('Enter');
    await painted('PICK YOUR FIGHTER');
    await press('f');
    await painted('ESC / START   pause');
    await page.keyboard.down('f');
    await painted('+1', 'TRADE');
    await page.keyboard.up('f');
    await page.evaluate(() => window.dispatchEvent(new FocusEvent('blur')));
    await painted('PAUSED');
    await click(275, 674);
    await painted('LOCAL 2P');

    await click(190, 356);
    await painted('PICK FIGHTERS');
    await page.evaluate(() => {
      const pad = { connected: true, mapping: 'standard', axes: [0, 0, 0, 0],
        buttons: Array.from({ length: 17 }, () => ({ pressed: false, value: 0 })) };
      Object.defineProperty(navigator, 'getGamepads', { value: () => [pad] });
    });
    await painted('PAD 1');
    await press('f');
    await painted('READY');
    await page.evaluate(() => { navigator.getGamepads()[0].buttons[0].pressed = true; });
    await painted('ESC / START   pause');
    await page.evaluate(() => {
      const buttons = navigator.getGamepads()[0].buttons;
      buttons[0].pressed = false;
      buttons[7].value = 0.9;
    });
    await page.keyboard.down('f');
    await painted('TRADE');
    assert.ok(await screen.evaluate(canvas => {
      const frame = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
      const pixels = new Uint32Array(frame.data.buffer);
      return pixels.some(pixel => pixel !== pixels[0]);
    }), 'The visible game canvas was blank');
    await page.evaluate(() => { navigator.getGamepads()[0].buttons[7].value = 0; });
    await page.keyboard.up('f');
    await press('Escape');
    await painted('PAUSED');

    // Embedded browsers can deny gamepad access even on a secure origin.
    await page.goto(url + 'index.html');
    await painted('SOLO');
    await click(280, 640);
    await page.waitForFunction(() => window.labels.has('AUTO AIM'));
    assert.ok(await page.evaluate(() => window.labels.has('/') && !window.labels.has('R CTRL')),
      'P2 dash must not combine with P1 aim to form the browser shortcut Ctrl+W');
    await press('Escape');
    await painted('LOCAL 2P');
    await loadout();
    await click(987, 202);
    await painted('PIN ONLY');
    await press('Escape');
    await painted('MATCH RULES');
    await press('Escape');
    await painted('LOCAL 2P');
    await click(190, 356);
    await painted('PICK FIGHTERS');
    await press('f');
    await painted('READY');
    await press('Enter');
    await heard(290); // Starting bell.
    // Complete a downward Pin tap and start a second charge in one turn, before any paint.
    await page.evaluate(() => {
      for (const [type, code] of [['keydown', 'KeyS'], ['keydown', 'KeyF'], ['keyup', 'KeyF'],
        ['keyup', 'KeyS'], ['keydown', 'KeyF']]) window.dispatchEvent(new KeyboardEvent(type, { code }));
    });
    const first = await heard(115, 56);
    await page.keyboard.up('f');
    assert.equal(await first.jsonValue(), 115, 'The tap should fire before a Pin lock can sound');
    await heard(70); // The shot chipped the deck rather than auto-aiming across the yard.
    await page.keyboard.down('w');
    await press('Slash');
    await page.keyboard.up('w');
    await heard(137); // Dash.
  } finally {
    assert.deepEqual(errors, []);
  }
});
