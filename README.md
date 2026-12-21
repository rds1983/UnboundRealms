# Unbound Realms

Procedurally generated Skyrim-like worlds: forests, lakes, rivers, waterfalls, mountains, snowy areas, oceans, and ice — generate a world from parameters, traverse it, and fast-travel via the world map.

![World map viewer](Documentation/Images/map-viewer.png)

![Terrain rendering](Documentation/Images/terrain-view.png)

## Stack

- C# / MonoGame
- DigitalRise Model (3D modelling)
- Myra (UI), with XNAssets as a transitive dependency
- efscriptgen (shaders)
- AccidentalNoiseLibrary (separate `.csproj`, 4D noise/fractals)

Rendering: forward rendering. Shadows (cascaded shadow maps) come last.

## Quick Start

See [Documentation/](./Documentation/) for architecture and setup guides.

Roadmap and active work: [TASKS.md](./TASKS.md)
Agent workflow: [AGENTS.md](./AGENTS.md)

## Project Layout

- `AccidentalNoiseLibrary/` — 4D noise library project (MIT)
- `UnboundRealms/` — game code and `.csproj`
  - `Assets/` — non-shader assets, one folder per asset type (`Textures/`, `Models/`, `Audio/`, `Fonts/`)
  - `Effects/` — shaders
- `UnboundRealms.Tests/` — xUnit unit tests
- `UnboundRealms.slnx` — solution
- `Documentation/` — project documentation
- `Licenses/` — license tracking for libraries and assets
- `TASKS.md` — development roadmap
- `AGENTS.md` — agent workflow

## Code Metrics

| Project | Files | LOC | Size |
|---------|-------|-----|------|
| AccidentalNoiseLibrary | 13 | 4780 | 195.3 KB |
| UnboundRealms | 68 | 8823 | 252.9 KB |
| UnboundRealms.Tests | 21 | 3717 | 120.1 KB |
| **Total** | **102** | **17320** | **568.3 KB** |

Updated periodically as the project grows. Metrics cover C# source files only;
`AccidentalNoiseLibrary` is the separate noise project at the repo root.

Screenshots are captured periodically as the project progresses.
