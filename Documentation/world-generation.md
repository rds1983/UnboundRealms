# World Generation

## Parameters

`WorldParameters` (`UnboundRealmsSharp/World/WorldParameters.cs`) defines the user-facing inputs
for generating a world.

| Parameter | Type | Default | Validation |
|---|---|---|---|
| `Seed` | `int` | `1` | Any seed; deterministic generator seed |
| `Size` | `int` | `64` | `1..256` chunks per side (~4 km default world) |
| `Elevation` | `float` | `120` | Positive finite meters of vertical relief |
| `WaterLevel` | `float` | `0.35` | `0..1`, normalized height threshold for water |
| `BiomeWeights` | `BiomeWeights` | all `1` | Finite, non-negative per biome, sum > 0 |

`BiomeWeights` has a weight per biome: `Forest`, `Snow`, `Tundra`, `Desert`, `Ocean`, `Ice`.

Each chunk is `WorldParameters.ChunkSizeMeters` (64 m) on a side, so `WorldSizeMeters` is
`Size * ChunkSizeMeters`.

`WorldParameters.Validate()` throws `ArgumentOutOfRangeException` / `ArgumentException` on
invalid values.

## WorldMap and Tile

All world state lives in one mutable `WorldMap` (`UnboundRealmsSharp/World/WorldMap.cs`)
holding a row-major `Tile[]`. `WorldGenerator.Generate(WorldParameters)` creates the map and
passes it to every generator.

- Grid size: `Width = Height = Size * WorldMap.SamplesPerChunk + 1` (`SamplesPerChunk = 16`).
- `SpacingMeters = WorldSizeMeters / (Width - 1)` (4 m per sample for 16 samples per 64 m chunk).
- Custom sizes for tests/synthetic maps: `new WorldMap(parameters, width, height)`.

`WorldMap` members:

- `Parameters`, `Width`, `Height`, `SpacingMeters`, `Tiles` (`IReadOnlyList<Tile>`).
- `this[x, y]` indexer; `InBounds(x, y)`.
- `TryGetDownhill(x, y, out nx, out ny)` — follows `Tile.RiverDirection` (8 directions).
- `RiverThreshold`, `GetRiverStrength(x, y)` (0..1 scaled by threshold × 8).
- `Count(MapTileType)` — number of tiles of a visual tile type.
- Water bodies: `WaterBodies` (`IReadOnlyList<WaterBody>`), `WaterBodyCount`, `GetWaterBody(id)`,
  `LakeCount` (count of lake bodies).
- Regions: `Regions` (`IReadOnlyList<Region>`), `RegionCount`, `GetRegion(id)`.
- Rivers: `RiverNames` (`IReadOnlyDictionary<int, string>`), `RiverCount`,
  `HasRiverName`/`GetRiverName`, `GetRiverNameAt(x, y)`.

`Tile` (`UnboundRealmsSharp/World/Tile.cs`) properties:

| Property | Meaning |
|---|---|
| `Height` | normalized `0..1` surface height (carved in lake basins) |
| `Slope` | steepest downhill slope in meters/meter (0 for sinks/water) |
| `Biome` | `BiomeType` from climate classification |
| `RiverFlow` | accumulated flow in cell units |
| `IsRiver` | flow above threshold on land |
| `RiverDirection` | sbyte index into the 8 directions, `-1` if none |
| `RiverId` | river system id, `-1` if not a river |
| `WaterBody` | owning `WaterBody` reference (`null` for land/river); `IsLake`/`IsPond`/`IsInlandWater` |
| `IsWaterfall` / `WaterfallDropMeters` | steep river drop and its height in meters |
| `IsIce` | frozen sea/lake cell |
| `Region` | the tile's `Region` reference (`null` for water) |
| `MapTile` | `MapTileType` for the 2D map viewer |

`Region` (`UnboundRealmsSharp/World/Region.cs`) properties: `Id`, `Size` (tile count),
`Name`, `Theme` (`RegionTheme`: `Mixed`, `Frozen`, `Woodland`, `Arid`), and `HasName`.
`Tile.Region` exposes them directly (e.g., `tile.Region?.Theme`).

`WaterBody` (`UnboundRealmsSharp/World/WaterBody.cs`) represents one lake, pond, or ocean:
`Id`, `Kind` (`WaterBodyKind.Lake` / `WaterBodyKind.Pond` / `WaterBodyKind.Ocean`),
`SurfaceLevel` (normalized 0..1), `SampleCount`, inclusive sample bounds `MinX/MinY/MaxX/MaxY`,
and `Name`/`HasName` for lakes. Tiles point to their body through `Tile.WaterBody`;
`WaterBody.Contains(tile)` checks reference equality.

## Noise and Randomness

Noise is provided by the MIT-licensed [FastNoiseLite](https://github.com/Auburn/FastNoiseLite)
library (NuGet package `Udun.FastNoiseLite` 1.0.1, a mirror of the official C# source).

`ProceduralNoise` (`UnboundRealmsSharp/World/ProceduralNoise.cs`) is a thin seeded wrapper:

- Algorithms: `OpenSimplex2`, `OpenSimplex2S`, `Perlin`, `ValueCubic`, `Value`, `Cellular`.
- `Get2D(x, y)` / `Get3D(x, y, z)` return values in `-1..1`; `GetNormalized2D/3D` return `0..1`.
- `EnableFbm`, `EnableRidged`, `EnablePingPong` configure fractal octaves/lacunarity/gain;
  `DisableFractal` turns fractals off; `EnableDomainWarp` / `Warp` configure twisted coordinates.
- `Frequency` is configurable and validated.

`WorldRandom` (`UnboundRealmsSharp/World/WorldRandom.cs`) wraps `System.Random` for seeded,
reproducible gameplay randomness: `NextInt(min, max)`, `NextFloat()` (`0..1`), `NextBool()`,
`NextSeed()`, and `Range(min, max)`. Same seed yields the same sequence.

## Heightmap

`HeightmapGenerator.Generate(WorldMap)` fills `Tile.Height` with values normalized to `0..1`.
Layers (all seeded from `WorldParameters.Seed`):

1. **Domain warp** — progressive OpenSimplex2 warp (`ProceduralNoise.EnableDomainWarp`).
2. **Continental base** — FBm OpenSimplex2 (5 octaves, ~1000 m wavelength).
3. **Mountain ridges** — ridged Perlin (4 octaves, ~450 m wavelength) blended in via a
   smoothstep mountain mask driven by low-frequency FBm noise.
4. **Detail** — low-amplitude FBm detail noise.

Raw values are min/max-normalized to `0..1` per world, so `WaterLevel` remains comparable
between seeds. Heights are scaled by `Elevation` when meshing later.

## Biomes

`BiomeClassifier.Classify(WorldMap)` sets `Tile.Biome` (`Ocean`, `Ice`, `Snow`, `Tundra`,
`Forest`, `Desert`):

- **Temperature** — latitude gradient (cold at top/bottom poles, warm at the equator) plus
  seeded FBm noise (~2000 m) minus altitude cooling above the effective water level.
- **Moisture** — seeded FBm noise (~600 m).
- **Classification order**:
  1. At/below effective water level → `Ocean`, or `Ice` below the freezing threshold.
     Effective water level is `WaterLevel * (0.5 + 0.5 * OceanWeight)` clamped `0..1`.
  2. `Snow` below the snow temperature threshold or above the snow line altitude.
  3. `Tundra` below the tundra threshold.
  4. `Desert` below the moisture threshold, else `Forest`.

`BiomeWeights` scale thresholds so larger weights expand that biome:

| Biome | Threshold |
|---|---|
| Ocean | effective water level multiplier `0.5 + 0.5 * weight` |
| Ice | freezing temperature `0.15 * weight` |
| Snow | snow temp `0.25 * weight`; snow line `1 - 0.25 * weight` |
| Tundra | tundra temp `0.45 * weight` |
| Desert | moisture threshold `0.35 * Desert / Forest` |
| Forest | divides the desert threshold (higher forest weight → less desert) |

## Rivers

`RiverNetworkGenerator.Generate(WorldMap)` runs a D8 steepest-descent flow model and writes
per-tile river data:

1. A priority flood starts from ocean-level tiles and map boundaries, filling depressions to
   their spill elevation and recording a flood parent tree/order. This gives every land tile a
   drainage route to the sea (or map edge) instead of stopping at local sink pits.
2. Flow directions use the filled surface: steepest lower filled neighbour where possible, or
   the flood parent across flat depression/lake surfaces. Rivers therefore continue through lake
   basins to their outlets and stay connected to lakes and seas.
3. Every tile contributes 1 unit of flow; tiles are processed in reverse flood order and pass flow
   to their downstream neighbour (`Tile.RiverFlow`).
4. `Tile.IsRiver` is initially true when `Height > WaterLevel` and `RiverFlow >= threshold`.
   Unless an explicit threshold is supplied, it is derived from land area —
   `DefaultRiverThresholdFraction = 0.0036` (~2,993 on the default 4 km world). `WorldMap.RiverThreshold`
   is updated for `GetRiverStrength(x, y)`.
5. **River system filter** — 8-connected river tiles form systems; systems whose *visible*
   (non-lake) river length is shorter than `MinRiverLengthFraction` of the map width
   (default `0.08`, 8%; `0` disables filtering) are removed. Lake cells bridge systems for
   connectivity/names but do not count toward visible length, so brief lake inlets are not named
   rivers. The default 4 km world ends up with 8 connected river systems (all reaching the sea,
   2 routed through lakes).

Water tiles and sinks have no `RiverDirection` and zero `Slope`.

## Lake Basins

`LakeBasinShaper.Generate(WorldMap)` runs after the heightmap and before biome/river/lake
classification to guarantee Ilinalta-scale lakes on large worlds:

- Basin count scales with world edge length (`round(WorldSizeMeters / 1200)`, clamped `1..4` —
  four basins at ~1.2 km intervals; 3 in the default 4 km world).
- Each basin is a seeded ellipse: radius `4%..10%` of the world edge (164–410 m in the default
  world), random aspect `0.55..1` and rotation, with shoreline wobble from two sine harmonics.
- A 48-point rim sample must sit at least `0.08` above `WaterLevel`; the basin surface is set
  `0.01` below the rim minimum and the interior is carved to a bowl `surface - depth * (1 - r²)`
  with depth `0.025..0.06` normalized, clamped to keep the floor `0.02` above water level.
- Basins are placed with deterministic rejection sampling so they do not overlap or sit near
  map edges/ocean-level terrain.

The existing priority-flood `LakeGenerator` then computes each basin's actual spill surface and
classifies/carves it along with natural depressions.

## Lakes and Ponds

`LakeGenerator.Generate(WorldMap)` finds basins with a priority-flood and carves them:

1. Boundary and water tiles seed a min-heap flood; each unvisited neighbor gets
   `fill = max(neighborHeight, poppedFill)`. Tiles whose fill exceeds their height are
   depressions.
2. 8-connected depression cells form basins. Basin area uses the map's physical sample cell area:
   basins below `MinPondArea` (default `4000 m²`, ~64 m equivalent diameter) are ignored; basins
   at or above `MinLakeArea` (default `20000 m²`, ~141 m diameter) become
   `WaterBodyKind.Lake`, and those in between become `WaterBodyKind.Pond`.
3. Each accepted body gets a `WaterBody` with surface equal to its highest fill (spill) level,
   count, and sample bounds; it is added to `WorldMap.WaterBodies` and assigned to every
   component tile through `Tile.WaterBody`.
4. Lake and pond tiles are carved: `Tile.Height = min(Height, body.SurfaceLevel - MinLakeDepth)`
   (default depth 0.01 normalized). Non-inland-water tiles are unchanged.

`WaterBodyGenerator.Generate(WorldMap)` then creates the ocean body: every non-lake/non-pond tile
with `Height <= WaterLevel` is counted and bounds-accumulated; if any exist, one `WaterBody`
(`WaterBodyKind.Ocean`, surface `WaterLevel`) is added and assigned to those tiles through
`Tile.WaterBody`. Running it again replaces the ocean body without affecting inland bodies.

## Waterfalls

`WaterfallGenerator.Generate(WorldMap)` marks steep river drops:

1. Reset `Tile.IsWaterfall` / `Tile.WaterfallDropMeters` for all tiles.
2. For river tiles with `Tile.Slope >= MinSlope` (default `0.5`, ~26.5°) and a downhill
   neighbor, compute `drop = (Height - neighbor.Height) * Elevation`.
3. Positive drops set `IsWaterfall = true` and `WaterfallDropMeters = drop`.

## Sea Ice

`IceMaskGenerator.Generate(WorldMap)` sets `Tile.IsIce` for open sea (`Height <= WaterLevel`)
and lake tiles (land tiles are skipped):

- **Temperature** = `latitudeTemp * 0.9 + temperatureNoise (±0.175) + floeNoise (±0.075)` minus
  lake altitude cooling `0.4` (lake surface above water level, normalized).
  `latitudeTemp = 1 - |2 * latitude - 1|` is cold at poles, warm at the equator.
- A water/lake tile freezes when temperature < `clamp(0.15 * IceWeight, 0, 1)`.
  `IceWeight <= 0` disables ice.

## Regions

`RegionPartitioner.Generate(WorldMap)` splits all land tiles (`Tile.IsInlandWater || Height > WaterLevel`)
into contiguous regions and sets `Tile.Region` (`null` for open water tiles):

- **Desired count** — constructor `RegionPartitioner(int? desiredRegionCount = null)`;
  when null, derived from total land area with `DefaultTargetRegionArea` (1.5 km² per hold,
  clamped `1..MaxAutoRegions = 16`) — 9 holds in the default 4 km world.
- **Land components** — 8-connected land components are found first. Components smaller than
  25% of an average hold are treated as minor islands and omitted from seed selection.
- **Seeds** — regions are allocated across major components by area (at least one each), then
  each component receives deterministic farthest-point seeds from `WorldRandom(Seed + 1009)`
  followed by two Lloyd relaxation passes (move each seed to the tile nearest its Voronoi
  centroid) to spread seeds relative to land shape.
- **Growth** — seeds grow in lockstep round-robin BFS waves with equal per-region cell quotas,
  then a boundary-transfer pass moves removable border cells between adjacent unequal regions so
  final sizes stay within ~1 tile of each other while preserving connectivity.
- **Islands** — every minor island component is attached to the region nearest its centroid,
  eliminating tiny one-island holds; open-water tiles keep `Tile.Region == null`.

Results are stored as `Region` objects on the map (`WorldMap.Regions`, `GetRegion(id)`,
`RegionCount`) and assigned to each land tile via `Tile.Region` (`null` for water). The naming
pass sets `Region.Name` and `Region.Theme`; `Region.Theme` is chosen from the region's tile
composition (Frozen for ≥50% snow/ice, Arid for ≥50% desert, Woodland for ≥35% forest, else
Mixed).

## Chunks

`WorldMap` partitions itself into `WorldChunk` views on construction:

- `ChunksPerRow = ceil((Width - 1) / SamplesPerChunk)`, `ChunksPerColumn` likewise for `Height`.
- Each chunk covers `SamplesPerChunk × SamplesPerChunk` cells and up to `(SamplesPerChunk + 1)²`
  tile samples (17×17 for a standard map), including border samples shared with neighboring
  chunks; partial edge chunks are smaller for custom map sizes.
- Chunks reference the same `Tile` objects as the map (no tile data duplication).

`WorldMap` chunk API: `Chunks` (`IReadOnlyList<WorldChunk>`), `ChunkCount`, `ChunksPerRow`,
`ChunksPerColumn`, `GetChunk(chunkX, chunkY)` (bounds-checked), and `GetChunkAt(x, y)` (returns
the chunk owning a sample coordinate).

`WorldChunk` API: `ChunkX`, `ChunkY`, `OriginX`/`OriginY` (sample coordinates), `Width`/`Height`
(sample counts, including shared borders), `SampleCount`, `OriginWorldX`/`OriginWorldY`
(meters), `WorldWidthMeters`/`WorldHeightMeters`, `World` (parent map), `this[localX, localY]`
(bounds-checked), `Tiles` (row-major enumeration), and `ContainsSample(x, y)`.
