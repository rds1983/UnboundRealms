# World Generation

The world generation pipeline is adapted from
[WorldGeneratorFinal](https://github.com/jongallant/WorldGeneratorFinal) (the **Wrapped** variant;
MIT, see `Licenses/libraries.md`). It generates wrapped 4D height/heat/moisture maps, terrain
tiles, and climate biomes. Region partitioning and naming remain our own passes
(`RegionPartitioner`, `WorldNaming`).

## Pipeline

`WorldGenerator.Generate(WorldParameters)` (`UnboundRealms/World/WorldGenerator.cs`)
creates a `WorldMap` and runs the passes, reporting each stage to the progress callback:

1. `WorldGenerator` — **Climate maps**: samples the wrapped 4D noise maps.
2. `WorldGenerator` — **Tiles**: normalizes the maps and classifies tiles (height types,
   moisture/heat types).
3. `WorldGenerator` — **Biomes**: maps each collidable tile's moisture/heat pair through the 6×6
   climate biome table.
4. `WorldGenerator` — **Water bodies**: creates one Ocean `WaterBody` at the waterline for all
   DeepWater/ShallowWater tiles, including frozen polar water.
5. `MapTileClassifier` — **Map tiles**: sets `Tile.MapTile` for the 2D map viewer/splat mapping.
6. `RegionPartitioner` — **Regions**: splits land into balanced, contiguous holds.
7. `WorldNaming` — **Naming**: assigns region names (choosing a naming style from each region's
   tile composition) and lake names (when lakes exist on loaded/synthetic maps).

`WorldGenerator.Generate(map, reportStage)` runs passes 1–5 and reports exactly
`WorldGenerator.StageCount` (5) stages; `WorldGenerator.Generate(WorldParameters, progress)`
creates the map and adds the retained regions and naming passes.

## Parameters

`WorldParameters` (`UnboundRealms/World/WorldParameters.cs`) defines the user-facing inputs
for generating a world.

| Parameter | Type | Default | Validation |
|---|---|---|---|
| `Seed` | `int` | `1` | Any seed; deterministic generator seed |
| `Size` | `int` | `1024` | `2..4096` tiles per side (~4 km default world) |
| `Elevation` | `float` | `120` | Positive finite meters of vertical relief |
| `WaterLevel` | `float` | `0.35` | `0..1`, normalized height threshold for water |

The generator uses WorldGeneratorFinal's fixed climate thresholds.

Each tile is `Constants.TileSizeMeters` (4 m) on a side, so `WorldSizeMeters` is
`Size * Constants.TileSizeMeters`.

`WorldParameters.Validate()` throws `ArgumentOutOfRangeException` / `ArgumentException` on
invalid values.

## WorldMap and Tile

All world state lives in one mutable `WorldMap` (`UnboundRealms/World/WorldMap.cs`)
holding a row-major `Tile[]`. `WorldGenerator.Generate(WorldParameters)` creates the map and
passes it to every generator.

- Grid size: `Width = Height = Size`; dimensions are determined solely by
  `WorldParameters.Size`.
- Adjacent tiles are `Constants.TileSizeMeters` apart.

`WorldMap` members:

- `Parameters`, `Width`, `Height`, `Tiles` (`IReadOnlyList<Tile>`), `X`/`Y` on
  each tile matching its grid position.
- `this[x, y]` indexer; `InBounds(x, y)`.
- `Count(MapTileType)` — number of tiles of a visual tile type.
- Water bodies: `WaterBodies` (`IReadOnlyList<WaterBody>`), `WaterBodyCount`, `GetWaterBody(id)`,
  `LakeCount` (count of lake bodies).
- Regions: `Regions` (`IReadOnlyList<Region>`), `RegionCount`, `GetRegion(id)`.

`Tile` (`UnboundRealms/World/Tile.cs`) properties:

| Property | Meaning |
|---|---|
| `X`, `Y` | Sample grid coordinates |
| `Height` | Normalized `0..1` surface height |
| `Temperature` | Normalized `0..1` temperature (0 = pole, 1 = equator) |
| `Biome` | `BiomeType` assigned directly from the wrapped climate biome table |
| `WaterBody` | Owning ocean/lake/pond body reference, or `null` for land |
| `WaterBodyKind` | Convenience accessor for `WaterBody?.Kind` |
| `Region` | The tile's `Region` reference (`null` for water) |
| `MapTile` | `MapTileType` for the 2D map viewer |

`Region` (`UnboundRealms/World/Region.cs`) properties: `Id`, `Size` (tile count),
`Name`, and `HasName`. `Tile.Region` exposes them directly (e.g., `tile.Region?.Name`).
`RegionTheme` is a naming-only enum (`Mixed`, `Frozen`, `Woodland`, `Arid`); `WorldNaming`
computes a style locally from each region's tile composition and passes it to `NameGenerator`,
without storing it on `Region` or in saves.

`WaterBody` (`UnboundRealms/World/WaterBody.cs`) represents one lake, pond, or ocean:
`Id`, `Kind` (`WaterBodyKind.Lake` / `Pond` / `Ocean`),
`SurfaceLevel` (normalized 0..1), `SampleCount`, inclusive sample bounds `MinX/MinY/MaxX/MaxY`,
and `Name`/`HasName` for lakes. Tiles point to their body through `Tile.WaterBody`;
`WaterBody.Contains(tile)` checks reference equality. The Wrapped generator creates a single
Ocean body covering all water tiles at `WaterLevel`; lake/pond kinds remain supported for saved
and synthetic maps.

## Noise

All procedural noise uses the
[AccidentalNoiseLibrary](https://github.com/TinkerWorX/AccidentalNoiseLibrary) separate project
(`AccidentalNoiseLibrary/`, MIT; see `Licenses/libraries.md`): `ImplicitFractal` (simplex/FBm
and related fractals), `ImplicitCombiner`, and `ImplicitGradient`. The library is seeded
deterministically through `ImplicitFractal.Seed`. The wrapped world generator samples 4D noise
from it, and `TerrainSplatMapBuilder` uses 2D `FractionalBrownianMotion` simplex noise for
terrain splat variation.

`WorldRandom` (`UnboundRealms/World/WorldRandom.cs`) wraps `System.Random` for seeded,
reproducible randomness: `NextInt(min, max)`, `NextFloat()` (`0..1`), `NextBool()`,
`NextSeed()`, and `Range(min, max)`. Same seed yields the same sequence.

## Wrapped Maps and Tiles

`WorldGenerator` assigns a 4D toroidal coordinate to each grid sample:
`nx = cos(s·2π)·dx/2π`, `nz = sin(s·2π)·dx/2π`, `ny = cos(t·2π)·dy/2π`,
`nw = sin(t·2π)·dy/2π`, where `s = x / Width` and `t = y / Height` so the grid wraps
periodically across the first and last samples. The three maps are sampled at those coordinates:

- **Height** — `ImplicitFractal(Multi, Simplex, Quintic)`, 6 octaves, frequency 1.25.
- **Temperature** — latitude bands: `0.05 + 0.85 * pow(max(0, sin(π·y/(Height-1))), 2)`
  (broad cold caps at the top/bottom poles, warm at the equatorial middle band), perturbed by a
  wrapped 4-octave `ImplicitFractal(Multi, Simplex, Quintic)` noise map (±0.12), clamped to
  `0..1`.
- **Moisture** — `ImplicitFractal(Multi, Simplex, Quintic)`, 4 octaves, frequency 3.0.

Raw height and moisture values are min/max-normalized to `0..1` per world. Height thresholds
are adapted so `ShallowWater = WaterLevel` and `DeepWater = WaterLevel * 0.5` (WorldGeneratorFinal's
0.4/0.2 ratio); the remaining height bands match the original: `Sand = 0.5`, `Grass = 0.7`,
`Forest = 0.8`, `Rock = 0.9`, else `Snow`. During tile loading:

- Water tiles (`DeepWater`, `ShallowWater`) add `8`/`3` × height to moisture; `Sand` adds
  `0.2` × height.
- `Forest`/`Rock`/`Snow` subtract `0.1`/`0.25`/`0.4` × height from temperature; other tiles add
  `0.01` × height. The clamped result is stored in `Tile.Temperature`.
- Moisture bands use thresholds `0.27/0.4/0.6/0.8/0.9`; heat bands use
  `0.05/0.18/0.4/0.6/0.8`.

## Biomes

The climate biome table indexes `[MoistureType, HeatType]` (6×6):

| Moisture \ Heat | Coldest | Colder | Cold | Warm | Warmer | Warmest |
|---|---|---|---|---|---|---|
| Dryest | Ice | Tundra | Grassland | Desert | Desert | Desert |
| Dryer | Ice | Tundra | Grassland | Desert | Desert | Desert |
| Dry | Ice | Tundra | Woodland | Woodland | Savanna | Savanna |
| Wet | Ice | Tundra | BorealForest | Woodland | Savanna | Savanna |
| Wetter | Ice | Tundra | BorealForest | SeasonalForest | TropicalRainforest | TropicalRainforest |
| Wettest | Ice | Tundra | BorealForest | TemperateRainforest | TropicalRainforest | TropicalRainforest |

The table values are `BiomeType` members directly (`Ice`, `Tundra`, `Desert`, `Grassland`,
`Savanna`, `Woodland`, `BorealForest`, `SeasonalForest`, `TemperateRainforest`,
`TropicalRainforest`). Only collidable tiles are assigned from the table; water tiles get
`BiomeType.Ocean`, and water tiles with `Temperature < Constants.FreezingTemperature` are frozen
(`MapTileType.Ice` and pure white terrain).

## Map Tiles

`MapTileClassifier.Classify(WorldMap)` sets `Tile.MapTile` (`MapTileType`), checked in order:

1. **Frozen water** — `Tile.Height <= WaterLevel` and
   `Tile.Temperature < Constants.FreezingTemperature` becomes `Ice`.
2. **Water bodies** — `Lake` and `Pond` become `Lake`; otherwise water becomes `DeepWater` when
   `Height < WaterLevel * 0.5`, else `Water`.
3. **Land** — `Snow` when `Biome` is `Ice`; `Mountain` when normalized altitude above
   water `>= 0.62`; `Hill` when `>= 0.32`; otherwise by biome: forest/woodland variants →
   `Forest`, `Desert`, `Tundra`, `Grassland`/`Savanna` → `Grassland` (Ocean fallback →
   `Grassland`).

## Regions

`RegionPartitioner.Generate(WorldMap)` splits all land tiles (`Tile.Height > WaterLevel` or
lake/pond water bodies) into contiguous regions and sets `Tile.Region` (`null` for open water tiles):

- **Desired count** — constructor `RegionPartitioner(int? desiredRegionCount = null)`;
  when null, derived from total land area with `Constants.DefaultRegionAreaSquareMeters` (1.5 km² per hold,
  clamped `1..MaxAutoRegions = 16`).
- **Land components** — 8-connected land components are found first. Components smaller than
  25% of an average hold are treated as minor islands and omitted from seed selection.
- **Seeds** — regions are allocated across major components by area (at least one each), then
  each component receives deterministic farthest-point seeds from `WorldRandom(Seed + 1009)`
  followed by two Lloyd relaxation passes (move each seed to the tile nearest its Voronoi
  centroid) to spread seeds relative to land shape.
- **Growth** — seeds grow in lockstep round-robin BFS waves with equal per-region cell quotas,
  then a boundary-transfer pass moves removable border cells between adjacent unequal regions so
  final sizes stay within ~1 tile of each other while preserving connectivity.
- **Islands** — every minor island component is attached to the region nearest its centroid.

Results are stored as `Region` objects on the map (`WorldMap.Regions`, `GetRegion(id)`,
`RegionCount`) and assigned to each land tile via `Tile.Region` (`null` for water). The naming
pass sets `Region.Name`; it derives the naming style locally from the region's tile composition
(Frozen for ≥50% ice, Arid for ≥50% desert, Woodland for ≥35% forest biomes/tiles, else Mixed) and does
not persist that style.
