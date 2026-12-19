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

