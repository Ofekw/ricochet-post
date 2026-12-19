import test from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { copyFileSync, cpSync, mkdirSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { readSheets, validate } from '../tools/preflight.mjs';

test('a clean build generates playable sheets without a local installation', t => {
  const root = mkdtempSync(join(tmpdir(), 'ricochet sheets '));
  t.after(() => rmSync(root, { recursive: true }));
  const script = join(root, 'tools', 'preflight.mjs');
  mkdirSync(join(root, 'tools'));
  copyFileSync(join(import.meta.dirname, '..', 'tools', 'preflight.mjs'), script);
  cpSync(join(import.meta.dirname, '..', 'sheets'), join(root, 'sheets'), { recursive: true });

  const source = join(root, 'obj', 'Sheets.g.cs');
  execFileSync(process.execPath, [script, source], { cwd: root, stdio: 'pipe' });
  const generated = readFileSync(source, 'utf8');
  assert.match(generated, /public static class Sheets/);
  assert.match(generated, /public enum Loadout \{ Mixed, BlasterOnly, BouncerOnly/);
});

test('all unfinished cells and bad cross-sheet links are reported together', () => {
  const sheets = readSheets();
  delete sheets.Seat.One.Jump;
  sheets.Fighter.Spaz.Hint = '   ';
  sheets.Weapon.Bouncer.Sprite = 'Missing';
  sheets.Rules.Duel.BonusWeapon = 'NoGun';
  const issues = validate(sheets);
  for (const path of ['Seat.One.Jump', 'Fighter.Spaz.Hint', 'Weapon.Bouncer.Sprite', 'Rules.Duel.BonusWeapon']) {
    assert.ok(issues.some(issue => issue.includes(path)), `${path} was not reported`);
  }
});

test('invalid passage, dash and roof replay settings cannot reach the game', () => {
  const sheets = readSheets();
  sheets.Passage.Runway.Span = sheets.Stage.Arena.Cell;
  sheets.Dash.Return.Cooldown = sheets.Dash.Return.Duration;
  sheets.Rules.Duel.TradeAmmo = sheets.Rules.Duel.Ammo + 1;
  const issues = validate(sheets);
  for (const path of ['Passage.Runway.Span', 'Dash.Return.Cooldown', 'Rules.Duel.TradeAmmo']) {
    assert.ok(issues.some(issue => issue.includes(path)), `${path} was not reported`);
  }
});

test('a typed seed, upper exit and generated lower shelves must fit the arena', () => {
  const sheets = readSheets();
  sheets.Generator.Remix.MaxSeed = 9000;
  sheets.Generator.Remix.Floor = sheets.Passage.Runway.Offset;
  sheets.Landing.WestCatch.Y = sheets.Stage.Arena.Cell;
  sheets.Landing.Basin.Width -= sheets.Stage.Arena.Cell;
  const issues = validate(sheets);
  for (const path of ['Generator.Remix.MaxSeed', 'Generator.Remix.Floor', 'Landing.WestCatch', 'unprotected drop']) {
    assert.ok(issues.some(issue => issue.includes(path)), `${path} was not reported`);
  }
});

test('every reachable setting has a playable range and every category has controls', () => {
  const sheets = readSheets();
  sheets.Dial.Lives.Min = 0;
  sheets.Dial.BouncerCarry.Max = 1.02;
  sheets.Dial.DashLength.Max = 0.46;
  sheets.Dial.Loadout.Max = 3;
  sheets.Category.Empty = { Name: 'Empty', Hint: 'Nothing to select.' };
  sheets.Weapon.Blaster.Crater = 0;
  const issues = validate(sheets);
  for (const path of ['Dial.Lives', 'Dial.BouncerCarry', 'Dial.DashLength', 'Dial.Loadout', 'Category.Empty']) {
    assert.ok(issues.some(issue => issue.includes(path)), `${path} was not reported`);
  }
  assert.ok(!issues.some(issue => issue.includes('Crater')), 'zero must be a valid no-dig default');
});

test('gun packs and their selectable stations have complete, consistent stock', () => {
  const sheets = readSheets();
  sheets.Pickup.Rime.Rounds = 0;
  sheets.Pickup.Relay.Rounds = 1;
  sheets.Dial.Crate.Max -= 1;
  const issues = validate(sheets);
  for (const path of ['Weapon.Rime', 'Pickup.Rime', 'Pickup.Relay', 'Dial.Crate'])
    assert.ok(issues.some(issue => issue.includes(path)), `${path} was not reported`);
});
