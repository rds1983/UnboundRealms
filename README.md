# Unbound Realms

Procedurally generated Skyrim-like worlds: forests, lakes, rivers, waterfalls, mountains, snowy areas, oceans, and ice — generate a world from parameters, traverse it, and fast-travel via the world map.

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
| UnboundRealmsSharp | 18 | 1004 | 35.5 KB |
| UnboundRealmsSharp.Tests | 8 | 1052 | 35.3 KB |
| **Total** | **26** | **2056** | **70.8 KB** |

Updated periodically as the project grows.

## Screenshots

_No screenshots yet — captured periodically as the project progresses._
