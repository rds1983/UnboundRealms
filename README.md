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

```
Documentation/          Docs in markdown
UnboundRealmsSharp/     Game code + csproj, Assets/ (non-shader assets by type), Effects/ (shaders)
UnboundRealmsSharp.Tests/ xunit tests
UnboundRealmsSharp.slnx Solution
README.md / TASKS.md / AGENTS.md
```

## Code Metrics

| Project | Files | LOC | Size |
|---------|-------|-----|------|
| UnboundRealmsSharp | 0 | 0 | 0 B |
| UnboundRealmsSharp.Tests | 0 | 0 | 0 B |
| **Total** | **0** | **0** | **0 B** |

Updated periodically as the project grows.

## Screenshots

_No screenshots yet — captured periodically as the project progresses._
