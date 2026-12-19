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
