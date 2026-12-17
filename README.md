# Ricochet Post

Fire off the right edge of Soldat's Arena 3 and watch the left.

Choose Jazz or Spaz for a two-player duel on one screen, then lock in with **F** and **Enter** (or **A** on each controller). Shoot through the floor to escape, or dash into an incoming shot to send it back and race to five knockouts.

## Playing locally

Open `play\local\RicochetPost.exe` on Windows. Both players can pick the same fighter. This is local PvP: one game window, no server or online matchmaking.

| | Choose / move | Ready / fire | Jump | Dash | Aim |
|---|---|---|---|---|---|
| P1 | A / D | F | Space | Left Shift or right click | W / S or left click |
| P2 | Left / Right | Enter | Right Shift | Right Ctrl | Up / Down |
| Controller | D-pad or left stick | A to ready, X or RT to fire | A or LB | B | Right stick |

One connected controller goes to P2; two controllers work together. Hold jump to glide as Jazz, or tap it again in midair as Spaz. Hold fire for automatic aim along the shortest route, including through a screen edge. Aim up or down to override it; P1 can also hold the left mouse button to aim and fire freely.

Follow the yellow arrows to run out one side or fall through the bottom and come back at the top. Players and shots keep their momentum. You can blast tunnels through the terrain and cut the striped runways out from under a rival. The gold line under your player tag means your dash is ready to return one shot.

Each fighter starts with four health. A blaster hit costs one. Jump around the outside of the upper platform for six Bouncers that bank off terrain and hit for two, or drop down the middle for a 3.5-second shield.

The arena rebuilds for each point. A simultaneous knockout scores nothing: replay on the roof with one Bouncer each. Players swap ends after every scored point, even across rematches. After a win, release and press fire to pick again.

**Esc / Start** pauses or resumes. **Backspace / B** while paused returns to character selection. **Esc** at selection quits. **F11** toggles fullscreen, **M** toggles sound and **F8** during a fight saves just the game image under `captures` beside the executable.

## Required local copies

The prototype reads the map, scenery, collision, spawn points and sounds from **Soldat 1.7.1.1** and animations, palette, pickups and sounds from **Jazz Jackrabbit 2 1.23 Full**. Both installations are required. Neither game's files are changed or bundled.

For a source checkout, copy `play\games.example.json` to `play\games.local.json` and set the folders containing `soldat.exe` and `Jazz2.exe`. Paths can be absolute or relative to the Windows user profile. A launcher can instead pass both `--soldat "<Soldat folder>" --jj2 "<Jazz Jackrabbit 2 folder>"` at runtime. Explicit arguments never fall back to a different local copy.

Build with the .NET 10 SDK and Node.js 24.2 or newer using `dotnet build .\game\RicochetPost.csproj -c Release -o .\play\local`. The build checks `sheets\` against the two installations and generates typed game data. Run `node --test .\tests\preflight.test.mjs` and `dotnet test .\tests\Duel.Tests.csproj -c Release` for windowless checks.

`.\play\local\RicochetPost.exe --playtest .\play\replay` runs the actual renderer in a hidden, muted window and saves game-only images of the moves, terrain damage, wraparound and scoring. It uses scripted inputs, not the Windows mouse or keyboard.

Personal prototype by Ofekw, built with [Raylib-cs](https://github.com/raylib-cs/raylib-cs) and [raylib](https://www.raylib.com/) (zlib). Not a Melty release. The intended remix terms are MIT for original code and CC BY 4.0 for future original art, not for either game's content. Replace the prototype art and confirm rights before distributing anything.
