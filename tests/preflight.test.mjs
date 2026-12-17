import test from 'node:test';
import assert from 'node:assert/strict';
import { readSheets, validate } from '../tools/preflight.mjs';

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
