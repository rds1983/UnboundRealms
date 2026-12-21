# Tasks

Roadmap toward a Skyrim-like procedural world generator and explorer.

## Phase 0 — Project Setup

- [x] Create `UnboundRealms.slnx` with the game and test projects
- [x] Create `UnboundRealms/UnboundRealms.csproj` (net8+, MonoGame desktop)
- [x] Create `UnboundRealms.Tests/UnboundRealms.Tests.csproj` (xunit)
- [x] Add and verify packages: MonoGame, DigitalRise Model, Myra (pulls XNAssets), efscriptgen
- [x] Set up asset pipeline: `Assets/` folders by type, `Effects/` for shaders
- [x] Smoke-test window: MonoGame app boots and renders a clear color
- [x] Create `Documentation/setup.md` describing build, run, and tool prerequisites
- [x] Upgrade game and test projects to .NET 10

## Phase 1 — World Generation Core

- [x] World parameters model: seed, size, elevation, water level
- [x] Deterministic noise: separate AccidentalNoiseLibrary project (4D simplex/fractals) for wrapped world generation and terrain splat noise
- [x] Move AccidentalNoiseLibrary into a separate root project referenced by the game; replace Udun.FastNoiseLite/ProceduralNoise with it for terrain splat noise
- [x] Replace world generation with WorldGeneratorFinal's Wrapped generator: wrapped 4D height, heat, and moisture maps; height/heat/moisture tile bands
- [x] Climate biome table (moisture x heat) mapped to game biomes, ocean water body, and sea ice on frozen water
- [x] Retain region partitioning, naming, and tile storage on top of the Wrapped generator
- [ ] Restore inland lakes/ponds on the Wrapped heightmap if desired
- [x] High-fantasy (Skyrim-like) name generator for regions and lakes
- [x] Lake naming
- [x] Region partitioning: split the final map into contiguous regions (Skyrim hold-style)
- [x] Balanced region sizing: area-based hold count (~9 on 4 km world), Lloyd-relaxed seeds, equal-size growth with connectivity-preserving rebalancing, minor islands attached to nearest region
- [x] Region naming
- [x] Biome-themed region naming (Frozen/Woodland/Arid naming styles from tile composition; Region class exposed via Tile.Region)
- [x] Keep RegionTheme naming-only (computed locally in WorldNaming); remove stored Region.Theme and saved region theme
- [x] Tile-based world data store (world partitioned into tiles)
- [x] World size defined in 4 m tiles with an exact Size×Size grid; removed WorldChunk view layer
- [x] Centralized meter-scale dimensions in Constants and removed WorldMap.SpacingMeters
- [x] Latitude-based temperature climate (cold poles, warm equator) and terrain splatting from height, slope, temperature, biome, water body, and map tile
- [x] Removed Ice water body kind; frozen water uses Ocean with pure white terrain
- [x] Removed unfinished terrain water features and simplified generation passes
- [x] Unit tests for determinism, wrapped generation, biomes, regions, and names

## Phase 2 — Rendering (Forward)

- [x] Camera system (free-fly + first/third-person)
- [x] Terrain mesh generation per patch with LOD
- [x] Terrain shader (efscriptgen) with splat/height-blended materials (grass, rock, snow, sand)
- [x] Low-level Renderer service (BaseEffect effects, DrModelMeshPart drawing, frame state and statistics)
- [x] Patch-based terrain with shared-sample LOD and skirts (GPlayEngine-adapted, Nursia LOD selection, indexed triangle lists)
- [x] Sky and sun/atmosphere
- [x] Terrain texturing: compute the existing grass/rock/snow/sand splat weights from terrain slope, altitude, noise, and biome/water data instead of map-tile colors
- [x] Terrain material rules: slope-driven rock, altitude-driven snow, shoreline sand/mud, and smooth layer transitions using the existing simple four-layer height-blended shader
- [x] Water rendering: lakes and ocean (animated normals, reflections/fresnel)
- [x] Water shoreline transition: depth-based alpha fade from the scene depth buffer (projected depth + Edge linearization, Nursia-style)
- [x] Water transparency and murkiness: ScreenMap refraction pass with depth-based absorption into deep water color (Skyrim-style opaque deep water)
- [x] Debug render types: Depth Buffer and off-screen Screen Buffer visualisation (`--depth-buffer`, `--screen-buffer`)
- [x] Water normal map: tileable generated normal texture sampled in `Water.fx` (two scrolling layers, Fresnel/reflection input)
- [x] Per-water-body water surfaces: one DigitalRiseModel plane per body at its surface level (`Tile.WaterBody` references, per-body settings and lake/ocean normal maps)
- [ ] Foliage/vegetation: procedural trees, grass, snow cover
- [ ] Icebergs
- [ ] Fog / distance culling

## Phase 3 — Assets

- [ ] Decide which assets are procedural in-code vs. authored (Blender) vs. generated textures
- [ ] Generate textures (terrain splats, water normals, foliage)
- [ ] Generate 3D models via Blender (trees, rocks, structures)
- [ ] Import pipeline with XNAssets/DigitalRise Model
- [ ] Documentation of asset sources and generation scripts

## Phase 4 — Traversal & Gameplay

- [x] Walking camera mode: F1 toggles free fly / walking, lands on terrain at the current point, and follows the surface height
- [ ] Player controller (walk, run, jump, gravity)
- [ ] Terrain collision / height sampling
- [ ] Water interaction (swim, buoyancy) if in scope
- [ ] Streaming terrain around the player

## Phase 5 — UI & World Map (Myra)

- [x] Main menu and New World screen: world name validation, seed, size combo (2x2/4x4/8x8 km), elevation, water level; background generation with stage progress and JSON save/load/delete
- [x] Main menu VerticalMenu and CLI startup options: `--world <name>` direct load and `--camera x,y,z[,yaw,pitch]` direct 3D view placement
- [x] Debug overlay via Myra form (FPS, time, position, yaw/pitch, mode, draw calls, triangles; F2 toggle)
- [x] Controls block via Myra form listing key bindings
- [ ] HUD enhancements (compass, status info)
- [x] Simple 2D tile map viewer (custom Myra widget) with tile classification and color legend
- [ ] World map view enhancements (interactive pan/zoom, labels, fast travel integration)
- [x] Display region names on the world map
- [x] Display lake names on the world map
- [x] Map click travel: click map tile to enter 3D terrain at that location; M returns to map
- [x] Keyboard camera rotation (arrow keys)
- [x] Loading/progress overlay during generation

## Phase 6 — Polish

- [ ] Performance profiling and terrain generation budget
- [ ] Day/night cycle (optional)
- [ ] Weather/particles (snow, rain — optional)
- [ ] Save/load world seed & player position

## Phase 7 — Shadows (Lowest Priority)

- [ ] Cascaded shadow maps (sun directional light)
- [ ] Terrain/foliage shadow receivers and casters
- [ ] Cascade fitting, peter-panning/ACNE mitigation, PCF filtering
- [ ] Quality settings

## Documentation

- [ ] Architecture overview
- [ ] World generation algorithm explanation
- [ ] Rendering pipeline notes (forward + shaders)
- [ ] Keep `README.md` metrics and screenshots current
