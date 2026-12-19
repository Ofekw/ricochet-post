# Ricochet Post

Fire off the right edge of Dispatch Yard and watch the left.

**Browser:** After the first Pages deployment, [play Ricochet Post](https://ofekw.github.io/ricochet-post/) with a keyboard and mouse or a standard gamepad. Click the game or press a key to enable sound. Switching tabs pauses a match. Close the tab to quit.

On **Windows x64**, extract `RicochetPost.exe` from the ZIP and double-click it. You can move that one file to another PC. It includes the runtime, raylib, a built-in pixel font and the game's original art and sounds. No installer, launcher, game folders or .NET installation needed. Windows needs a writable temporary directory for the native library cache.

The executable carries its dependency licenses. To read them, run `.\RicochetPost.exe --notices .\notices.txt` in PowerShell with a new file name. This is optional and does not start the game.

Choose **Solo** to practice or **Local 2P** for a shared-screen duel. On Solo, press left or right to choose **Easy**, **Hard** or **Cracked**. Open Solo to pick a **CPU fighter** and confirm the difficulty. No server or online matchmaking is involved.

Pick Kite or Stamp. Both players can pick the same fighter. On the gold **Lock in** ribbon, press **F** for P1, **Enter** for P2 or **A** on a controller. A check and **Ready** confirm your pick. While waiting for the other player, press your jump key or controller **B** to change it. Back from fighter selection returns to the option that opened it.

## Set up a match

Use the arrow keys, WASD or a controller to move through the menus. Press **Enter / F / A on a controller** to select and **Esc / B on a controller** to go back. You can also click a row, its arrows, the bottom controls or the arena postcard.

Open **How to play** from home or while paused to see both keyboard layouts and the controller bindings. **Return a shot** shows the tag before and after a dash return. **Take the point** shows why only the last life scores. Select to advance the animated tip, use left or right to cycle, or go back to the menu you came from.

**Arena** shows the four-digit seed beside its arrows. Open it to preview the layout, starting positions and enabled pickups. Each pickup has the same mark on the map and in the match. Type a seed from `0001` to `9999` to replay a generated layout, or `0000` for Dispatch Yard. Press **R** or controller **Y** to roll a new map from the main menu, arena preview or CPU screen.

**Settings** lets you change the points to win, starting lives, health, respawns, movement and dash timing. **Loadout** sets the weapons for both players. On **Weapon types**, use left and right or left-click **MIX** or a weapon mark on the wheel without leaving the editor. Choosing a single weapon gives unlimited ammo and hides the weapon packs. Select a weapon or a fixed drop to see its mark and a tip for using it. Tune Blaster and Bouncer damage, speed and dig radius, or set a pickup's respawn to **Off** to remove it.

Move up or down past the visible rows or click a scroll arrow to see more rules. Click a row to focus it. Use left and right or the row's arrows to adjust its value. **Enter / F / controller A** keeps your edits and returns to the same category, as does Back. On a rule, **R / controller Y** resets only the highlighted value. You can also click **Keep edits** or **Reset one** at the bottom. **Reset all rules** asks for confirmation.

Changes last until you quit. Editing rules while paused leaves the current match alone until you restart or start another one. **Sound** and **Fullscreen** stay below the categories and change immediately: left turns them off, right turns them on.

## In the arena

| | Choose / move | Ready / fire | Jump | Dash | Aim |
|---|---|---|---|---|---|
| P1 | A / D | F | Space | Left Shift or right click | W / S or left click |
| P2 | Left / Right | Enter | Right Shift | `/` in browser, Right Ctrl on Windows | Up / Down |
| Controller | D-pad or left stick | A to ready, X or RT to fire | A or LB | B | Right stick |

One controller goes to P1 in solo or P2 in a two-player duel. Two controllers work together. Hold jump to glide as Kite, or tap it again in midair for Stamp's spring jump. Hold fire to track your rival, even through a screen edge. Aim up or down to override it; P1 can also hold the left mouse button to aim and fire freely.

A quick fire tap caught between game steps uses the aim from the press. A tap blocked by cooldown won't fire later. Releasing fire launches a charged Pin or splits an armed Cluster, even if you press again before the next step.

Follow the gold gates to run out one side or fall through the bottom and come back at the top. Players and shots keep their momentum. Light rims mark landing surfaces. Fire down to cut through the orange striped deck or the stacked parcels on generated maps. The riveted blue steel never breaks, so there's always somewhere to land. When the bar under your tag fills and the gold chevrons appear, dash into an incoming shot to send it back.

Match the tag above your fighter to the hearts in the top corner. A cracked heart beside the tag marks a hit. In a multi-life match, the portrait beside the hearts counts remaining lives. The number under the flag between the scores is the target. Shot trails follow the current owner's color. Watch for matching marks at both edges when a shot crosses. After a return, a solid gold tab flashes on your tag. Its arrow points in the shot's new direction.

The weapon mark beside your hearts shows what you'll fire next. A number counts shots left; the sideways eight means unlimited shots. The thin line under the mark fills as your weapon recovers. If a dash is keeping you from firing, the line turns steel blue. Spend your last round in Mixed and the mark switches to the Blaster. It disappears while you're knocked out.

By default, each fighter starts with four health and one life. A Blaster hit costs one. Grab the upper ammo pack for six Bouncers that bank off terrain and hit for two, or drop down the middle for a 3.5-second shield. Leave the shield pickup before trying to collect it again.

In Mixed, the left steel runway offers a limited weapon. The map seed sets the first pack shown in the preview. The pack changes each point and refill unless you choose a fixed **Left weapon** in **Runway drops**. Leave the crate and return to collect again. Picking up another weapon replaces the loaded one.

| First pack on Cycle | Weapon | How to use it |
|---|---|---|
| `0000` | Fork | Fire four three-way volleys. Each shot can bank once. |
| `0001` | Rime | Slow a runner for 0.85 seconds. Dash to break the chill. |
| `0002` | Hound | Send a guided shot after your rival. A dash can turn it back on you. |
| `0003` | Furnace | Fire down to lift off. The short jet works best up close. |
| `0004` | Spray | Tap for a straight shot or hold to fan three shots, then pause between bursts. |
| `0005` | Drill | Fire down to cut through successive layers. Follow the shot through the shaft to the steel catch. |

In Mixed, dig through the left deck and drop out the bottom to reach the upper-left rack. Cycle starts with **Fuse** on `0000`, **Cluster** on `0001`, **Pin** on `0002` and **Hook** on `0003`, then repeats every four seeds. Hook packs hold four shots; the other three packs hold three each. Use **Upper left weapon** in **Shaft drops** to keep getting the same pack.

A Fuse charge plants on contact. The small ring counts down for 0.45 seconds. The outer marks show the blast's reach and turn white when the opposing fighter's center is in range. Steel blocks the blast, which normally costs two hearts.

If a gold arrow and chevrons flank your tag, dash toward the arrow to kick the charge back. The timer restarts on its next landing. The chevrons mean your dash is ready. To escape instead, dash away early enough to clear the outer marks.

Hold fire to lob a Cluster and release to split it into five shards. If you dash into the lob, keep fire held to take over the split. Let go to send the shards back. A lob that hits terrain splits on impact.

Hold fire to charge a Pin. The sight snaps shut with a double click when aim locks. Release before the lock for a one-heart hit or after it for two. At full charge the Pin fires automatically for three. Dash to cancel without spending a shot. A returned Pin keeps its strength.

A Hook retraces its path after 0.36 seconds or as soon as it strikes terrain. Follow the point for its direction. A short reeling sound and a second barb mark the trip back. It costs one heart going out and two coming back. Catch your own Hook to recover a round and fire sooner, or dash into an enemy Hook to steal it.

The right runway cycles through powers. Set **Right power-up** in **Runway drops** to practice one. The ring beside your tag counts down the five seconds left on a timed power. Taking another timed power or the shield replaces it.

| First power on Cycle | Effect |
|---|---|
| `0000` Relay | Dash recharges twice as fast. Return a shot while you have Relay to dash again as soon as the current dash ends, even if Relay expires first. |
| `0001` Rapid Fire | Hold fire for a shorter wait between shots. |
| `0002` Patch | Walk over it while hurt to restore up to two hearts without losing a timed power. A one-heart match offers Relay instead. |
| `0003` Vest | The two plates stop two damage in total. Bank shots and returns go through without spending a plate. |
| `0004` Veil | Break your rival's auto-aim until you fire, dash or take a hit. They can still aim manually. |
| `0005` Shot Boost | Fire or return a shot to power it. A bank, wrap or return adds one heart of damage per shot if it deals less than three. The bonus never stacks. Shots set to three or more keep their damage. A shot stays powered after the timer ends, even if your rival returns it. |

Look for a split trail in the current owner's color. Return a powered shot and both tips turn your color. Blaster, Bouncer, Fork, Rime, Spray and Pin get one more bank without losing speed. Hound turns tighter. Furnace and Hook reach farther. Drill and Fuse cut wider holes. Fuse's damage radius stays the same. Cluster splits into seven shards instead of five.

Dig through the right deck to reach the upper-right ward. **Tide** blocks one hit and launches you upward. **Ember** blocks a hit and fires three shots where you're aiming. **Arc** sends an incoming shot back without spending a dash. A ward shares the power timer and replaces your previous power. Choose **Upper right ward** in **Shaft drops** to fix the drop.

Take your rival's last life to score. The tally changes on the hit. Between points, the card shows the finishing shot and **NEXT** shows who starts on each side. Players swap ends after each scored point, even across rematches.

Terrain damage lasts between lives, then the arena rebuilds for the next point. A simultaneous last-life knockout scores nothing: replay on the roof, then on split steel ledges across the screen edge if you tie again.

First to five points wins by default. **Esc / Start** pauses or resumes. **Resume** keeps the score and current rules. If you hold fire while paused and resume with a different button, your Pin stays charged or your Cluster stays in flight. A key or click used to resume won't fire until you release it and press again.

**Restart match** starts at 0-0 with your edits. After a win, **Rematch** keeps the map and **New map + rematch** rolls a fresh one. Both keep the fighters and apply the latest rules. If you changed the target, highlight a restart or rematch to see the new target below the current score.

**F11** toggles fullscreen where supported, **M** toggles sound and **F8** during a fight saves just the game image. The browser downloads a PNG; Windows saves it under `captures` beside the executable.

## Build and package

For development, install the .NET 10 SDK and Node.js 24.2 or newer. From the repository root:

```powershell
dotnet build .\game\RicochetPost.csproj -c Release
node --test .\tests\preflight.test.mjs
dotnet test .\tests\Duel.Tests.csproj -c Release
```

The build validates `sheets` and generates typed game data. To generate just the data for another .NET target, run `node .\tools\preflight.mjs <output.cs>`. Neither generation nor the windowless tests read private installations.

Publish a self-contained Windows build and zip **only** the executable:

```powershell
dotnet publish .\game\RicochetPost.csproj -c Release -r win-x64 -o .\play\win-x64
Compress-Archive -LiteralPath .\play\win-x64\RicochetPost.exe -DestinationPath .\play\RicochetPost-win-x64.zip
```

`.\play\win-x64\RicochetPost.exe --playtest .\play\replay` runs the renderer in a hidden, muted window and saves game-only images of the menus, generated arenas, CPU match, extra lives, rematch, terrain damage and wraparound scoring. It uses scripted inputs, not the Windows mouse or keyboard.

### WebAssembly and GitHub Pages

The browser build compiles the same C# match, menus and views against Canvas 2D and Web Audio. It uses built-in content only. Publish from the repository root and run the browser check with Google Chrome installed:

```powershell
dotnet publish .\web\RicochetPost.Web.csproj -c Release -o .\play\browser
npm ci --prefix web --ignore-scripts --no-audit --no-fund
node .\web\smoke.mjs .\play\browser\wwwroot
```

Serve `play\browser\wwwroot` over HTTP, not `file://`. For example, with Python 3, run `python -m http.server 8000 --bind 127.0.0.1 --directory .\play\browser\wwwroot` and open `http://127.0.0.1:8000/`. The browser check starts its own temporary server under `/ricochet-post/`, plays Solo and Local 2P, then exits.

With **Settings > Pages > Source** set to **GitHub Actions**, [Publish Ricochet Post](.github/workflows/pages.yml) runs on pushes to `main` or a manual run on `main`. It tests the game and uploads only the published `wwwroot` as `github-pages`. Deployments run one at a time and skip revisions that are no longer at the tip of the public `main` branch. No `gh-pages` branch or installed games are needed.

## Replay your own inputs

Save this as `play\return.json`. From the home menu it chooses two players, readies both, runs to opposite edges and has P1 dash into P2's shot.

```json
{
  "skip": 202, "every": 4,
  "steps": [
    { "key": "down" }, { "key": "accept" },
    { "p1": { "fire": true }, "p2": { "fire": true } },
    { "ticks": 199 },
    { "ticks": 76, "p1": { "move": -1 }, "p2": { "move": 1 } },
    { "ticks": 30 }, { "p2": { "fire": true } }, { "ticks": 37 },
    { "p1": { "dash": true } }, { "ticks": 63 },
    { "ticks": 260, "p1": { "fire": true } }
  ]
}
```

Run `.\play\win-x64\RicochetPost.exe --playtest .\play\take1 --replay .\play\return.json` with a new or empty output folder. Inspect `frame-000354.png`, change the dash timing and replay into `take2`. `frames.json` lists the sampled ticks, game state and exact impact ticks.

Each step holds the given `p1` and `p2` inputs for `ticks` (default 1); omitted controls release. Use `move` and `aim` (e.g. `{"x":0,"y":1}` for down) with axes from -1 to 1, and `jump`, `fire`, `dash` or `back` booleans. A menu `key` (`up`, `down`, `left`, `right`, `accept`, `back`, `resetRule`) or a map `digit` (0-9) uses the first tick of a step instead of advancing the match. For solo, start with two `accept` steps, then ready P1 alone.

On Rules, `accept` now keeps edits and goes back to the group. Replace any old `accept` step meant to reset the highlighted rule with `{"key":"resetRule"}`. This stays on the rule. Random map rolls (`shuffle` or selecting a new random map) cannot be replayed; use explicit digits instead.

Add `"pads": 1` or `"pads": 2` beside `steps` to show controller prompts for the simulated seats. One pad belongs to P2 in a local duel and P1 in Solo. The default (`0`) shows keyboard prompts. The commands still come only from the script.

Tick 0 is the first rendered input. At 120 ticks/s, `skip` (default 0) runs the lead-in without saving images and `every` (default 4) samples at 30 fps. All ticks still render. For a closer look, use `every: 1` over a short interval. Scripts are limited to 60 seconds; full-size PNGs can take significant space.

## Optional private loader

Only for private comparisons with the old prototype: pass **both** `--soldat "<Soldat 1.7.1.1 folder>" --jj2 "<Jazz Jackrabbit 2 1.23 Full folder>"` to the executable, or append them after the playtest or replay arguments. The folders must contain `soldat.exe` and `Jazz2.exe` respectively. Missing folders or files are errors, not a switch to another source. Without these arguments the game always uses the built-in content.

To validate those installations separately, copy `play\games.example.json` to `play\games.local.json`, set both folders (absolute or relative to the Windows user profile), and run `node .\tools\preflight.mjs --check-local`. Only that check reads the config. Keep the config, third-party game files and any captures made with them private.

Personal prototype by Ofekw, built with [Raylib-cs](https://github.com/raylib-cs/raylib-cs) and [raylib](https://www.raylib.com/) (zlib). Not a Melty release. The intended remix terms are MIT for original code and CC BY 4.0 for original art, not for either third-party game's content.
