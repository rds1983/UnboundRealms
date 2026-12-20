# Unbound Realms

Procedurally generated Skyrim-like worlds: forests, lakes, rivers, waterfalls, mountains, snowy areas, oceans, and ice — generate a world from parameters, traverse it, and fast-travel via the world map.

![World map viewer](Documentation/Images/map-viewer.png)

![Terrain rendering](Documentation/Images/terrain-view.png)

## Stack

- C# / MonoGame
- DigitalRise Model (3D modelling)
- Myra (UI), with XNAssets as a transitive dependency
- efscriptgen (shaders)

Rendering: forward rendering. Shadows (cascaded shadow maps) come last.

## Quick Start

See [Documentation/](./Documentation/) for architecture and setup guides.

Roadmap and active work: [TASKS.md](./TASKS.md)
Agent workflow: [AGENTS.md](./AGENTS.md)

## Project Layout

- `UnboundRealmsSharp/` — game code and `.csproj`
  - `Assets/` — non-shader assets, one folder per asset type (`Textures/`, `Models/`, `Audio/`, `Fonts/`)
  - `Effects/` — shaders
- `UnboundRealmsSharp.Tests/` — xUnit unit tests
- `UnboundRealmsSharp.slnx` — solution
- `Documentation/` — project documentation
- `Licenses/` — license tracking for libraries and assets
- `TASKS.md` — development roadmap
- `AGENTS.md` — agent workflow

## Code Metrics

| Project | Files | LOC | Size |
|---------|-------|-----|------|
| UnboundRealmsSharp | 63 | 5488 | 184.7 KB |
| UnboundRealmsSharp.Tests | 28 | 4078 | 151.7 KB |
| **Total** | **91** | **9566** | **336.4 KB** |

Updated periodically as the project grows. Metrics cover C# source files only.

Screenshots are captured periodically as the project progresses.
