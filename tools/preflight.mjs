import { mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { dirname, join, resolve, win32 } from 'node:path';

const root = resolve(import.meta.dirname, '..');
const schema = {
  Game: { Title: 'text', Option: 'switch', Marker: 'path' },
  Stage: { Host: 'Game', Name: 'text', Map: 'path', Version: 'count', Textures: 'path', Scenery: 'path', CenterX: 'int', CenterY: 'int', Cell: 'count' },
  Passage: { Horizontal: 'bool', Offset: 'index', Span: 'count', NearDepth: 'count', FarDepth: 'count' },
  Landing: { X: 'index', Y: 'index', Width: 'count' },
  Generator: { MaxSeed: 'count', Inset: 'count', Ceiling: 'count', Floor: 'count', HighRoof: 'count', LowRoof: 'count', MinGap: 'count', MaxGap: 'count', MinWing: 'count', MaxWing: 'count' },
  Archive: { Companion: 'Game', Library: 'path', Palette: 'path', SetCount: 'count' },
  Pose: { Index: 'index', Rate: 'positive' },
  Art: { Set: 'index', Index: 'index' },
  Sample: { Set: 'index', Index: 'index', Volume: 'unit' },
  Cue: { Game: 'Game', File: 'path', Volume: 'unit' },
  Fighter: { Name: 'text', Set: 'index', Ability: 'text', Hint: 'text', AirPose: 'Pose', GlideLimit: 'amount', ExtraImpulse: 'amount' },
  Motion: { TickHz: 'count', Radius: 'positive', MuzzleLift: 'amount', Gravity: 'positive', Jump: 'positive', Run: 'positive', Acceleration: 'positive', AirControl: 'positive', FallLimit: 'positive', Grace: 'positive', Buffer: 'positive', GroundSlope: 'unit' },
  Dash: { Speed: 'positive', Duration: 'positive', Cooldown: 'positive' },
  Cpu: { Name: 'text', Hint: 'text', Opening: 'amount', Think: 'positive', Burst: 'positive', Rest: 'amount', Spread: 'unit', Lead: 'unit', Dodge: 'unit', Jump: 'unit', Collect: 'amount' },
  Weapon: { Name: 'text', Sprite: 'Art', Sound: 'Sample', Damage: 'count', Speed: 'positive', Radius: 'positive', Gravity: 'amount', Cooldown: 'positive', Lifetime: 'positive', Bounces: 'index', Restitution: 'unit', Crater: 'amount' },
  Station: { SpawnKind: 'index', Delay: 'amount', Respawn: 'amount', Choice: 'index' },
  Pickup: { Name: 'text', Icon: 'Art', Station: 'Station', Size: 'positive', Rounds: 'index' },
  Rules: { Stage: 'Stage', Target: 'count', Lives: 'count', Hearts: 'count', Respawn: 'positive', Protection: 'amount', Countdown: 'positive', Restart: 'positive', Break: 'positive', HitGrace: 'positive', Kick: 'amount', BaseWeapon: 'Weapon', BonusWeapon: 'Weapon', Arsenal: 'index', StartingAmmo: 'index', Ammo: 'count', TradeAmmo: 'count', ShieldTime: 'positive', PowerTime: 'positive', PickupReach: 'positive' },
  Category: { Name: 'text', Hint: 'text' },
  Choice: { Name: 'text', Hint: 'text' },
  Guide: { Name: 'text', Hint: 'text' },
  Navigation: { InitialDelay: 'positive', Repeat: 'positive', Threshold: 'unit', Shuffle: 'key', PadShuffle: 'button' },
  Dial: { Group: 'Category', Label: 'text', Initial: 'field', Min: 'amount', Max: 'positive', Step: 'positive', Unit: 'text', Hint: 'text' },
  Seat: { Label: 'text', Tint: 'color', First: 'Fighter', Spawn: 'index', RoofSpawn: 'index', Left: 'key', Right: 'key', Up: 'key', Down: 'key', Jump: 'key', Fire: 'key', Dash: 'key', Mouse: 'bool' },
  Pad: { DeadZone: 'unit', Jump: 'button', AltJump: 'button', Fire: 'button', Trigger: 'button', Dash: 'button', Back: 'button', Start: 'button' },
  Screen: { Title: 'text', Width: 'count', Height: 'count', WindowWidth: 'count', WindowHeight: 'count', FrameLimit: 'count', SpriteScale: 'positive', Flash: 'positive', Trail: 'positive' },
  Style: { Ink: 'color', Paper: 'color', Bonus: 'color', Route: 'color', Steel: 'color', Brick: 'color', DisplayFont: 'path', TextFont: 'path' },
  Hotkey: { Pause: 'key', Lobby: 'key', Fullscreen: 'key', Mute: 'key', Capture: 'key' }
};

const text = v => typeof v === 'string' && v.trim().length > 0;
const integer = v => Number.isInteger(v) && Math.abs(v) <= 2147483647;
const number = v => Number.isFinite(v) && v <= 1e6;
const types = {
  text: ['string', text],
  field: ['float', v => text(v) && /^[A-Z]\w*\.[A-Z]\w*\.[A-Z]\w*$/.test(v), v => `Sheets.${v}`],
  switch: ['string', v => text(v) && /^--[a-z][a-z0-9-]*$/.test(v)],
  path: ['string', v => text(v) && !win32.isAbsolute(v) && !v.includes(':') && !v.split(/[\\/]/).includes('..')],
  color: ['uint', v => text(v) && /^[0-9A-Fa-f]{6}$/.test(v), v => `0x${v}FFu`],
  bool: ['bool', v => typeof v === 'boolean'],
  int: ['int', integer],
  index: ['int', v => integer(v) && v >= 0],
  count: ['int', v => integer(v) && v > 0],
  positive: ['float', v => number(v) && v > 0, v => `${v}f`],
  amount: ['float', v => number(v) && v >= 0, v => `${v}f`],
  unit: ['float', v => number(v) && v >= 0 && v <= 1, v => `${v}f`],
  key: ['KeyboardKey', v => text(v) && /^(?:[A-Z]|Left|Right|Up|Down|Space|Enter|LeftShift|RightShift|RightControl|Escape|Backspace|F8|F11)$/.test(v), v => `KeyboardKey.${v}`],
  button: ['GamepadButton', v => text(v) && /^(?:RightFace(?:Left|Down|Right|Up)|(?:Left|Right)Trigger[12]|MiddleRight)$/.test(v), v => `GamepadButton.${v}`]
};

export function readSheets() {
  const sheets = {};
  const folder = join(root, 'sheets');
  for (const name of readdirSync(folder).filter(n => n.endsWith('.json'))) {
    const group = JSON.parse(readFileSync(join(folder, name), 'utf8'));
    for (const [table, rows] of Object.entries(group)) {
      if (Object.hasOwn(sheets, table)) throw new Error(`Duplicate sheet: ${table}`);
      sheets[table] = rows;
    }
  }
  return sheets;
}

export function validate(sheets) {
  const issues = [];
  const dials = new Set();
  const weapons = Object.keys(sheets.Weapon ?? {});
  const stock = id => Object.values(sheets.Pickup ?? {}).filter(item => item?.Station === id);
  if (weapons[0] !== 'Blaster' || weapons[1] !== 'Bouncer')
    issues.push('Weapon: Blaster and Bouncer must keep loadout numbers 1 and 2');
  for (const id of weapons.slice(2)) {
    if (!(sheets.Pickup?.[id]?.Rounds > 0)) issues.push(`Weapon.${id}: missing ammo pack Pickup.${id}`);
  }
  for (const table of Object.keys(sheets)) {
    if (!Object.hasOwn(schema, table)) issues.push(`${table}: unknown sheet`);
  }
  for (const [table, columns] of Object.entries(schema)) {
    const rows = Object.entries(sheets[table] ?? {});
    if (!rows.length) issues.push(`${table}: missing or empty sheet`);
    for (const [id, row] of rows) {
      const path = `${table}.${id}`;
      if (!/^[A-Z][A-Za-z0-9]*$/.test(id) || id === 'All' || id === table)
        issues.push(`${path}: invalid row name`);
      for (const name of Object.keys(row ?? {})) {
        if (!Object.hasOwn(columns, name)) issues.push(`${path}.${name}: unknown column`);
      }
      for (const [name, type] of Object.entries(columns)) {
        const value = row?.[name];
        if (value == null || (typeof value === 'string' && !value.trim()))
          issues.push(`${path}.${name}: unfilled`);
        else if (types[type] && !types[type][1](value))
          issues.push(`${path}.${name}: invalid ${type} (${value})`);
        else if (!types[type] && (!text(value) || !Object.hasOwn(sheets[type] ?? {}, value)))
          issues.push(`${path}.${name}: no such row ${type}.${value}`);
      }
      if (table === 'Fighter' && (row?.GlideLimit > 0) === (row?.ExtraImpulse > 0))
        issues.push(`${path}: choose exactly one airborne ability`);
      if (table === 'Dash' && row?.Duration >= row?.Cooldown)
        issues.push(`${path}.Cooldown: must leave time between dashes`);
      if (table === 'Rules' && row?.TradeAmmo > row?.Ammo)
        issues.push(`${path}.TradeAmmo: must fit a full ammo pickup`);
      if (table === 'Pickup' && (['Crate', 'Rack'].includes(row?.Station) ? !(row.Rounds > 0 && weapons.includes(id)) : row?.Rounds > 0))
        issues.push(`${path}: only a weapon station can hold rounds and it needs a matching weapon`);
      if (table === 'Station' && (!stock(id).length || row?.Choice > stock(id).length))
        issues.push(`${path}: no pickup for the chosen slot`);
      if (table === 'Dial' && types.field[1](row?.Initial)) {
        const [source, key, column] = row.Initial.split('.');
        const value = sheets[source]?.[key]?.[column];
        const type = types[schema[source]?.[column]];
        const fits = n => Math.abs(n - Math.round(n)) < 1e-5;
        if (!['float', 'int'].includes(type?.[0]) || !number(value))
          issues.push(`${path}.Initial: no numeric cell ${row.Initial}`);
        else if (!type[1](row.Min) || !type[1](row.Max))
          issues.push(`${path}: range contains invalid values for ${row.Initial}`);
        else if (value < row.Min || value > row.Max || row.Min >= row.Max ||
                 !fits((value - row.Min) / row.Step) || !fits((row.Max - row.Min) / row.Step) ||
                 (type[0] === 'int' && !integer(row.Step)))
          issues.push(`${path}: range must contain the default and use whole steps`);
        if (id === 'Loadout' && (row.Initial !== 'Rules.Duel.Arsenal' || row.Unit !== 'loadout' ||
            row.Min !== 0 || row.Max !== weapons.length || row.Step !== 1))
          issues.push(`${path}: expected Mixed and every weapon exactly once`);
        if (source === 'Station' && column === 'Choice' && (row.Min !== 0 || row.Step !== 1 ||
            row.Max !== stock(key).length || row.Unit !== key.toLowerCase()))
          issues.push(`${path}: expected Cycle and every ${key} pickup exactly once`);
        if (dials.has(row.Initial)) issues.push(`${path}.Initial: duplicate dial for ${row.Initial}`);
        dials.add(row.Initial);
      }
    }
  }
  if (Object.keys(sheets.Seat ?? {}).length !== 2) issues.push('Seat: a duel requires two seats');
  if (sheets.Dial?.DashLength?.Max >= sheets.Dial?.DashRate?.Min)
    issues.push('Dial.DashLength: even the longest return window must end before the shortest recharge');
  for (const group of Object.keys(sheets.Category ?? {})) {
    if (!Object.values(sheets.Dial ?? {}).some(dial => dial?.Group === group))
      issues.push(`Category.${group}: no controls in this menu`);
  }
  const screen = sheets.Screen?.Shared;
  const cell = sheets.Stage?.[sheets.Rules?.Duel?.Stage]?.Cell;
  if (screen && cell) {
    if (screen.Width % cell || screen.Height % cell) issues.push('Stage.Cell: must divide the shared screen');
    for (const [id, p] of Object.entries(sheets.Passage ?? {})) {
      if (!p) continue;
      const [across, along] = p.Horizontal ? [screen.Height, screen.Width] : [screen.Width, screen.Height];
      for (const key of ['Offset', 'Span', 'NearDepth', 'FarDepth'])
        if (p[key] % cell) issues.push(`Passage.${id}.${key}: must align with the ${cell}px terrain grid`);
      if (p.Offset + p.Span + (p.Horizontal ? cell : 0) > across || p.NearDepth + p.FarDepth > along)
        issues.push(`Passage.${id}: outside the shared screen`);
      if (p.Span <= 2 * sheets.Motion?.Arena?.Radius) issues.push(`Passage.${id}.Span: no room for a player`);
    }
    const runway = sheets.Passage?.Runway;
    let covered = 0;
    for (const [id, p] of Object.entries(sheets.Landing ?? {}).filter(([, p]) => p).sort((a, b) => a[1].X - b[1].X)) {
      if (p.X % cell || p.Y % cell || p.Width % cell || p.X + p.Width > screen.Width || p.Y + cell > screen.Height)
        issues.push(`Landing.${id}: must fit the terrain grid`);
      if (p.Y < runway?.Offset) {
        const exit = p.X < screen.Width / 2 ? p.X - 4 * cell : p.X + p.Width;
        if (exit < 0 || exit + 4 * cell > screen.Width || p.Y < 4 * cell || p.Y + 7 * cell > screen.Height)
          issues.push(`Landing.${id}: no room for the exit beside the upper ledge`);
      }
      if (p.X > covered) issues.push(`Landing.${id}: unprotected drop at x=${covered}`);
      covered = Math.max(covered, p.X + p.Width);
    }
    if (covered < screen.Width) issues.push(`Landing: unprotected drop at x=${covered}`);
    const gen = sheets.Generator?.Remix;
    if (gen) {
      for (const [key, value] of Object.entries(gen))
        if (key !== 'MaxSeed' && value % cell) issues.push(`Generator.Remix.${key}: must align with terrain`);
      if (gen.MaxSeed !== 9999) issues.push('Generator.Remix.MaxSeed: the arena menu accepts all four-digit seeds');
      if (gen.Floor < runway?.Offset + runway?.Span + 6 * cell || gen.Floor >= screen.Height)
        issues.push('Generator.Remix.Floor: leave room below the runway for the lower shelves');
      if (gen.HighRoof - gen.Ceiling < 3 * cell || gen.HighRoof + 2 * cell > gen.LowRoof ||
          gen.LowRoof > runway?.Offset ||
          gen.MinWing > gen.MaxWing || gen.MaxWing + gen.Inset > sheets.Passage?.WestDrop?.Offset ||
          gen.MinGap > gen.MaxGap || gen.MaxGap > screen.Width / 4 || gen.MinGap < 3 * cell)
        issues.push('Generator.Remix: invalid range or insufficient space between routes');
    }
  }
  return issues;
}

function checkSources(s) {
  const issues = [];
  const config = join(root, 'play', 'games.local.json');
  if (!statSync(config, { throwIfNoEntry: false })?.isFile())
    return ['Copy play\\games.example.json to play\\games.local.json and set both installed game folders.'];
  const paths = JSON.parse(readFileSync(config, 'utf8'));
  function file(game, name, cell, directory = false) {
    const base = paths[game];
    const path = text(base) && resolve(homedir(), base, name);
    const info = path && statSync(path, { throwIfNoEntry: false });
    if (directory ? info?.isDirectory() : info?.isFile()) return path;
    issues.push(`${cell}: missing ${game} ${name}`);
  }
  for (const [id, row] of Object.entries(s.Game)) file(id, row.Marker, `Game.${id}.Marker`);
  for (const [id, row] of Object.entries(s.Cue)) file(row.Game, row.File, `Cue.${id}.File`);
  for (const [id, row] of Object.entries(s.Stage)) {
    const map = file(row.Host, row.Map, `Stage.${id}.Map`);
    for (const name of ['Textures', 'Scenery']) file(row.Host, row[name], `Stage.${id}.${name}`, true);
    if (map && readFileSync(map).readInt32LE() !== row.Version) issues.push(`Stage.${id}.Version: wrong PMS version`);
  }
  for (const [id, row] of Object.entries(s.Archive)) {
    const pal = file(row.Companion, row.Palette, `Archive.${id}.Palette`);
    if (pal && readFileSync(pal).toString('ascii', 180, 184) !== 'TILE') issues.push(`Archive.${id}.Palette: expected TILE`);
    const library = file(row.Companion, row.Library, `Archive.${id}.Library`);
    if (!library) continue;
    const data = readFileSync(library);
    if (data.toString('ascii', 0, 4) !== 'ALIB' || data.readUInt32LE(24) !== row.SetCount) {
      issues.push(`Archive.${id}: not the expected JJ2 animation library`);
      continue;
    }
    function check(set, index, path, sound = false) {
      const offset = set < row.SetCount && data.readUInt32LE(28 + set * 4);
      if (!offset || data.toString('ascii', offset, offset + 4) !== 'ANIM' || !(index < data[offset + (sound ? 5 : 4)]))
        issues.push(`${path}: missing ${sound ? 'sample' : 'animation'} ${set}:${index}`);
    }
    for (const [key, art] of Object.entries(s.Art)) check(art.Set, art.Index, `Art.${key}`);
    for (const [key, sample] of Object.entries(s.Sample)) check(sample.Set, sample.Index, `Sample.${key}`, true);
    for (const [key, fighter] of Object.entries(s.Fighter))
      for (const [name, pose] of Object.entries(s.Pose)) check(fighter.Set, pose.Index, `Fighter.${key} / Pose.${name}`);
  }
  return issues;
}

function generate(sheets) {
  const lines = ['// Generated by tools/preflight.mjs. Edit sheets, not this file.', 'using Raylib_cs;', 'namespace RicochetPost;'];
  lines.push(`public enum Loadout { Mixed, ${Object.keys(sheets.Weapon).map(id => `${id}Only`).join(', ')} }`);
  for (const [table, columns] of Object.entries(schema)) {
    const fields = Object.entries(columns).map(([name, type]) => `${types[type]?.[0] ?? type + 'Row'} ${name}`);
    lines.push(`public readonly partial record struct ${table}Row(string Id, ${fields.join(', ')});`);
  }
  lines.push('public static class Sheets {');
  for (const [table, columns] of Object.entries(schema)) {
    lines.push(`public static class ${table} {`);
    for (const [id, row] of Object.entries(sheets[table])) {
      const args = Object.entries(columns).map(([name, type]) => {
        const value = row[name];
        if (!types[type]) return `Sheets.${type}.${value}`;
        return types[type][2]?.(value) ?? JSON.stringify(value);
      });
      lines.push(`public static readonly ${table}Row ${id} = new("${id}", ${args.join(', ')});`);
      const edits = Object.entries(sheets.Dial)
        .filter(([, d]) => d.Initial.startsWith(`${table}.${id}.`))
        .map(([name, d]) => {
          const field = d.Initial.split('.')[2];
          const cast = types[columns[field]][0] === 'int' ? '(int)' : '';
          return `${field} = ${cast}settings[Sheets.Dial.${name}]`;
        });
      if (edits.length)
        lines.push(`public static ${table}Row ${id}For(GameSettings settings) => ${id} with { ${edits.join(', ')} };`);
    }
    lines.push(`public static readonly ${table}Row[] All = [${Object.keys(sheets[table]).join(', ')}];`, '}');
  }
  return [...lines, '}'].join('\n') + '\n';
}

if (import.meta.main) {
  const output = process.argv[2];
  const local = output === '--check-local';
  const sheets = readSheets();
  const issues = validate(sheets);
  if (process.argv.length > 3 || (!local && output?.startsWith('--')))
    issues.push('Usage: node tools/preflight.mjs [output.cs | --check-local]');
  if (!issues.length && local) issues.push(...checkSources(sheets));
  if (issues.length) {
    console.error('Sheet preflight failed:\n' + issues.join('\n'));
    process.exitCode = 1;
  } else {
    const rows = Object.values(sheets).flatMap(table => Object.values(table));
    console.log(`Preflight: ${rows.length} rows, ${rows.reduce((n, row) => n + Object.keys(row).length, 0)} cells, ${local ? 'both game sources' : 'standalone sheets'} verified.`);
    if (output && !local) {
      mkdirSync(dirname(output), { recursive: true });
      writeFileSync(output, generate(sheets));
    }
  }
}
