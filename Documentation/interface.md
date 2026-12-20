# Main Menu, New World, and World Saves

## Startup flow

`Program.cs` parses command-line flags and passes an optional pre-loaded `WorldMap` (and optional
startup camera) to `UnboundRealmsGame`. On a normal launch no world is generated: the game shows
the main menu. CLI modes:

- `--world <name>` — skips the main menu and loads the saved world file directly (console error
  and exit code 1 if it cannot be loaded).
- `--camera <x,y,z>` or `--camera <x,y,z,yaw,pitch>` — requires `--world`; opens directly in the
  3D terrain view with the camera at the given world-space position (meters). Optional yaw/pitch
  are degrees (yaw 0 looks toward -Z; positive yaw turns right, positive pitch looks up).
- `--terrain` — development shortcut: generates the default 4 km world (`Seed = 1234`,
  `Size = 64`) before creating the game and starts directly in the 3D terrain view. Without
  `--world`, this still works standalone; with both flags `--world` supplies the loaded world.

`UnboundRealmsGame` is a minimal shell: it owns the Myra `Desktop`, the viewer-rendering state
(`Renderer`, `Scene`, camera), keyboard/mouse handling, and a main-thread action queue. Menu
logic, world generation/loading orchestration, validation, progress display, and persistence live
in the UI forms under `UnboundRealmsSharp/Ui/`.

`UR` is the application singleton: `UR.Game` references the active `UnboundRealmsGame` and
`UR.GraphicsDevice` proxies `Game.GraphicsDevice`. Background workers post UI updates with
`UR.Game.QueueUIAction(action)`; `UnboundRealmsGame.Update` drains the queue at the start of each
frame. Button handlers run on the main thread and call screen/game methods directly.

## Forms (Myra)

All layouts are authored in `.xmmp` files and exported with `myra-export <Form>.xmmp` into
`*.Generated.cs`; behavior lives in the matching `*.cs` code-behind.

- **`MainMenu`** — a header label and a `VerticalMenu` with three items: **Create New World**,
  **Load Existing World**, **Quit**. The load item is disabled when `Worlds/` contains no saved
  worlds. `MainMenu.Refresh` checks the storage folder whenever the menu is shown.
- **`NewWorld`** — fields: world name (must be unique, valid file name), seed (pre-filled random
  with a **Random** re-roll button), world size combo (**Small 2x2 km** → `Size = 32`,
  **Normal 4x4 km** → `Size = 64`, **Large 8x8 km** → `Size = 128`), elevation (meters), and water
  level (0..1). Inline validation errors appear in a red label; **Back** returns to the menu.
- **`LoadWorld`** — list of saved world names with **Load**, **Delete**, and **Back** buttons.
  **Delete** opens a confirmation dialog before deleting the JSON file. **Load** and **Delete**
  are enabled only when an entry is selected; errors are shown in message boxes.

## Background generation and progress

Clicking **Create** validates the form and starts `Task.Run` in `NewWorld`. The worker calls
`WorldGenerator.Generate(parameters, progress)`; each generation pass reports a
`WorldGenerationProgress(stage, step, totalSteps)` value (8 stages: climate maps, tiles,
rivers, biomes, water bodies, map tiles, regions, naming). The worker queues a
`SetProgress(...)` action for each stage with `UR.Game.QueueUIAction`, so the progress label
(`Generating stage (step/total, percent%)`) is updated only in `Update` on the main thread. After
generation the worker reports `Saving world...`, saves the full snapshot, and queues completion.
On success the form calls `UR.Game.LaunchWorld(world)`; any exception is shown in a Myra message
box and the form is re-enabled.

Loading a saved world does the same background work in `LoadWorld`: `WorldStorage.Load` reports
`Reading world file...`, `Restoring water bodies...`, `Restoring regions...`, `Restoring names...`,
and `Restoring terrain...` statuses through queued actions, then launches the world. Load and save
errors are shown in message boxes.

## World save format

`WorldStorage` (`UnboundRealmsSharp/World/WorldStorage.cs`) saves complete `WorldMap` snapshots to:

```
{ApplicationFolder}/Worlds/{WorldName}.json
```

`{ApplicationFolder}` is `AppContext.BaseDirectory` (the game output folder). Names are trimmed and
validated as safe file names (no invalid characters, path separators, `.`/`..`); duplicate names are
rejected case-insensitively. Saves write to a temporary file and move into place, never overwriting an
existing world.

The JSON contains:

- `version` (1), `name`, `width`, `height`, `riverThreshold`
- `parameters` — `seed`, `size`, `elevation`, `waterLevel`, and all six `biomeWeights`
- `waterBodies` — id, kind (`Lake`/`Pond`/`Ocean`), surface level, sample count, bounds, name
- `regions` — id, size, name, theme
- `riverNames` — id/name pairs
- `tileData` — all row-major `Tile` records packed into a fixed 32-byte binary record
  (height, slope, river flow, waterfall drop, river id, water body id, region id, biome, map tile,
  river direction, flags), gzip-compressed and base64-encoded by the JSON serializer

Loading deserializes the JSON and unpacks the tile records directly into a new `WorldMap`,
reconnecting each `Tile.WaterBody` and `Tile.Region` by id. No world regeneration is performed.
A default 4 km world produces a ~16.5 MB JSON file (save ~1.5 s, load ~1.7 s).

## Tests

`UnboundRealmsSharp.Tests/World/WorldStorageTests.cs` covers JSON contents, duplicate/case-insensitive
name rejection, invalid names, sorted world listing, complete world round-trip (all tile, body,
region, and name fields plus reference reconnection), delete, missing files, corrupt JSON, and
unsupported versions. `WorldGeneratorTests.Generate_ReportsIncreasingStageProgress` covers stage
progress ordering.
