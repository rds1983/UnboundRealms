# World Generation

## Parameters

`WorldParameters` (`UnboundRealmsSharp/World/WorldParameters.cs`) defines the user-facing inputs
for generating a world.

| Parameter | Type | Default | Validation |
|---|---|---|---|
| `Seed` | `int` | `1` | Any seed; deterministic generator seed |
| `Size` | `int` | `16` | `1..256` chunks per side |
| `Elevation` | `float` | `120` | Positive finite meters of vertical relief |
| `WaterLevel` | `float` | `0.35` | `0..1`, normalized height threshold for water |
| `BiomeWeights` | `BiomeWeights` | all `1` | Finite, non-negative per biome, sum > 0 |

`BiomeWeights` has a weight per biome: `Forest`, `Snow`, `Tundra`, `Desert`, `Ocean`, `Ice`.

Each chunk is `WorldParameters.ChunkSizeMeters` (64 m) on a side, so `WorldSizeMeters` is
`Size * ChunkSizeMeters`.

`WorldParameters.Validate()` throws `ArgumentOutOfRangeException` / `ArgumentException` on
invalid values.

## Noise and Randomness

Noise is provided by the MIT-licensed [FastNoiseLite](https://github.com/Auburn/FastNoiseLite)
library (NuGet package `Udun.FastNoiseLite` 1.0.1, a mirror of the official C# source).

`ProceduralNoise` (`UnboundRealmsSharp/World/ProceduralNoise.cs`) is a thin seeded wrapper:

- Algorithms: `OpenSimplex2`, `OpenSimplex2S`, `Perlin`, `ValueCubic`, `Value` (via `NoiseAlgorithm`).
- `Get2D(x, y)` / `Get3D(x, y, z)` return values in `-1..1`; `GetNormalized2D/3D` return `0..1`.
- `EnableFbm`, `EnableRidged`, `EnablePingPong` configure fractal octaves/lacunarity/gain;
  `DisableFractal` turns fractals off.
- `Frequency` is configurable and validated.

`WorldRandom` (`UnboundRealmsSharp/World/WorldRandom.cs`) wraps `System.Random` for seeded,
reproducible gameplay randomness: `NextInt(min, max)`, `NextFloat()` (`0..1`), `NextBool()`,
`NextSeed()`, and `Range(min, max)`. Same seed yields the same sequence.

## Heightmap

`HeightmapGenerator.Generate(WorldParameters)` (`UnboundRealmsSharp/World/HeightmapGenerator.cs`)
builds a normalized (`0..1`) heightmap of size
`(Size * Heightmap.SamplesPerChunk + 1)²`, where `SamplesPerChunk = 16` (4 m grid spacing per
64 m chunk). Heights are scaled by `Elevation` when meshing later; `WaterLevel` is compared
against normalized heights.

Layers (all seeded from `WorldParameters.Seed`, so identical parameters reproduce identical
terrain):

1. **Domain warp** — a progressive OpenSimplex2 warp (`ProceduralNoise.EnableDomainWarp`)
   distorts sample coordinates for organic coastlines.
2. **Continental base** — FBm OpenSimplex2 (5 octaves, ~1000 m wavelength).
3. **Mountain ridges** — ridged Perlin (4 octaves, ~450 m wavelength), blended in via a
   smoothstep mountain mask driven by a low-frequency FBm mask.
4. **Detail** — low-amplitude FBm detail noise for surface roughness.

The combined raw values are min/max-normalized to `0..1` per world, so `WaterLevel` thresholds
remain comparable between seeds.

`Heightmap` (`UnboundRealmsSharp/World/Heightmap.cs`) stores the square grid and exposes
`Width`, `Height`, `MinHeight`, `MaxHeight`, and the `this[x, y]` indexer.

## Biomes

`BiomeClassifier.Classify(WorldParameters, Heightmap)` produces a `BiomeMap` of the same
dimensions with a `BiomeType` per sample: `Ocean`, `Ice`, `Snow`, `Tundra`, `Forest`, `Desert`.

Climate model:

- **Temperature** — latitude gradient (cold at top/bottom of the map, warm at the equator),
  plus seeded FBm temperature noise (~2000 m wavelength), minus altitude cooling above the
  effective water level.
- **Moisture** — seeded FBm moisture noise (~600 m wavelength).
- **Classification order**:
  1. At or below the effective water level → `Ocean`, or `Ice` when temperature is below the
     freezing threshold. Effective water level is `WaterLevel * (0.5 + 0.5 * OceanWeight)`
     clamped to `0..1`.
  2. `Snow` when temperature is below the snow temperature threshold or normalized altitude
     exceeds the snow line.
  3. `Tundra` when temperature is below the tundra threshold.
  4. `Desert` when moisture is below the desert moisture threshold, else `Forest`.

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

`RiverNetworkGenerator.Generate(WorldParameters, Heightmap)` builds a `RiverMap` using a D8
steepest-descent flow model:

1. Each land cell (height > `WaterLevel`) picks its steepest downhill neighbor among its 8
   neighbors (slope = drop / distance; diagonal distance ≈ 1.414). Water cells and cells with
   no lower neighbor are outlets/sinks and do not flow further.
2. Every cell contributes 1 unit of flow; cells are processed from highest to lowest and pass
   their accumulated flow to their downhill neighbor. This yields flow accumulation in cell
   units, flowing from highlands toward water/sinks.
3. A land cell is a river cell when accumulated flow ≥ `RiverThreshold`
   (`RiverNetworkGenerator.DefaultRiverThreshold = 96`, configurable via the constructor).

`RiverMap` exposes `Width`, `Height`, `GetFlow(x, y)`, `HasRiver(x, y)`,
`GetRiverStrength(x, y)` (0..1 scaled by threshold × 8), `TryGetDownhill(x, y, out nx, out ny)`,
and `CountRiverCells()`.

Rivers are rendered as water later; depressions/sinks are addressed by the lake-basin pass and
steep drops by waterfall detection.

## Lakes

`LakeGenerator.Generate(WorldParameters, Heightmap)` returns a `LakeResult` containing a
`LakeMap` and a carved `Heightmap`:

1. **Priority-flood** — boundary cells and water cells (height ≤ `WaterLevel`) seed a min-heap
   flood. Each unvisited neighbor gets a fill level of `max(neighborHeight, currentFillLevel)`.
   Cells whose fill level exceeds their original height are depressions.
2. **Basins** — 8-connected depression cells are grouped into lakes. Basins smaller than
   `MinLakeCells` (default 16) are discarded.
3. **Water surfaces** — each lake gets a surface level equal to its highest fill (spill) level,
   stored per cell; lakes can sit above the global ocean/river water level (mountain lakes).
4. **Carving** — lake cells in the returned heightmap are lowered to at most
   `surface - MinLakeDepth` (default 0.01 normalized), guaranteeing a minimum water depth while
   leaving other cells unchanged. The original heightmap is not modified.

`LakeMap` exposes `Width`, `Height`, `LakeCount`, `HasLake(x, y)`, `GetLakeId(x, y)`,
`GetSurfaceLevel(x, y)`, `GetLakeSize(id)`, `GetLakeSurface(id)`, and `CountLakeCells()`.

## Waterfalls

`WaterfallGenerator.Generate(WorldParameters, Heightmap, RiverMap)` detects steep drops along
river cells:

1. For each river cell with a downhill target, compute the vertical drop to its downhill
   neighbor; ignore it if the drop is not positive.
2. Horizontal distance is the sample spacing for cardinal steps or `spacing * sqrt(2)` for
   diagonal steps (spacing = `WorldSizeMeters / (heightmap width - 1)`).
3. `dropMeters = drop * Elevation`; `slope = dropMeters / horizontalDistance`.
4. The cell is a waterfall when `slope >= MinSlope` (default `0.5`, about 26.5°).

`WaterfallMap` stores the mask and per-cell drop in meters and exposes `MinSlope`,
`HasWaterfall(x, y)`, `GetDropMeters(x, y)`, and `CountWaterfalls()`.

`WorldGenerator` runs this after river and lake generation and passes the map to
`MapTileClassifier`, so waterfalls appear as their own tile type on the map.

## Sea Ice

`IceMaskGenerator.Generate(WorldParameters, Heightmap, LakeMap)` produces an `IceMap` for open
sea (`height <= WaterLevel`) and lake cells; land cells are skipped.

- **Temperature** — `latitudeTemp * 0.9 + temperatureNoise (±0.175) + floeNoise (±0.075)`
  minus altitude cooling `0.4` for lakes (lake surface height normalized above water level).
  `latitudeTemp` is `1 - |2 * latitude - 1|`: cold at the top/bottom poles, warm at the equator.
- **Freezing** — a water/lake cell is frozen when temperature is below
  `clamp(0.15 * IceWeight, 0, 1)`. `IceWeight <= 0` disables ice entirely.
- `IceMap` exposes `Width`, `Height`, `HasIce(x, y)`, and `CountIceCells()`.

`WorldGenerator` passes the mask to `MapTileClassifier`, which uses it as the authoritative
freezing source for lakes and sea (replacing the biome-based fallback when no mask is given).





