using Microsoft.Xna.Framework;
using TinkerWorX.AccidentalNoiseLibrary;
using UnboundRealms.World;

namespace UnboundRealms.Rendering.Landscape;

/// <summary>
/// Builds per-patch terrain splat weights (R = grass, G = rock, B = snow, A = sand) from
/// <see cref="MapTileType"/> painting. Each patch evaluates tile weights bilinearly at its own
/// high resolution and adds noise-driven variation (accent patches and channel modulation), so
/// transitions are smooth and every heightfield tile still has variation inside it.
/// </summary>
public static class TerrainSplatMapBuilder
{
	private const float MacroNoiseFrequency = 1f / 40f;
	private const float DetailNoiseFrequency = 1f / 6f;
	private const float MacroNoiseWeight = 0.3f;
	private const float DetailNoiseWeight = 0.7f;

	/// <summary>
	/// Builds an RGBA splat texture covering the heightfield sample rectangle
	/// [sampleX1..sampleX2] x [sampleZ1..sampleZ2]. Texels sample continuous world positions with
	/// edge texels exactly on the rectangle borders, so adjacent patches evaluate identical
	/// weights along their shared edge.
	/// </summary>
	public static Color[] BuildPatchColors(
		WorldMap map,
		int sampleX1,
		int sampleZ1,
		int sampleX2,
		int sampleZ2,
		int resolution)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));
		if (resolution < 2)
			throw new ArgumentOutOfRangeException(nameof(resolution), resolution, "Splat resolution must be at least 2.");
		if (sampleX1 < 0 || sampleX2 >= map.Width || sampleX1 >= sampleX2)
			throw new ArgumentOutOfRangeException(nameof(sampleX1), sampleX1, "Sample X range is invalid.");
		if (sampleZ1 < 0 || sampleZ2 >= map.Height || sampleZ1 >= sampleZ2)
			throw new ArgumentOutOfRangeException(nameof(sampleZ1), sampleZ1, "Sample Z range is invalid.");

		var spacing = Constants.TileSizeMeters;
		var context = new SplatContext(map);
		var colors = new Color[resolution * resolution];
		var spanX = sampleX2 - sampleX1;
		var spanZ = sampleZ2 - sampleZ1;
		var last = resolution - 1;

		for (var row = 0; row < resolution; row++)
		{
			var worldZ = (sampleZ1 + spanZ * (row / (float)last)) * spacing;
			for (var column = 0; column < resolution; column++)
			{
				var worldX = (sampleX1 + spanX * (column / (float)last)) * spacing;
				var weights = context.ComputeWeights(worldX, worldZ);
				colors[row * resolution + column] = Pack(weights);
			}
		}

		return colors;
	}

	private static Vector4 TileWeights(MapTileType tile) => tile switch
	{
		MapTileType.Forest or MapTileType.Grassland => new Vector4(1f, 0f, 0f, 0f),
		MapTileType.Hill => new Vector4(0.5f, 0.5f, 0f, 0f),
		MapTileType.Mountain => new Vector4(0f, 1f, 0f, 0f),
		MapTileType.Snow or MapTileType.Ice => new Vector4(0f, 0f, 1f, 0f),
		MapTileType.Desert => new Vector4(0f, 0f, 0f, 1f),
		MapTileType.Tundra => new Vector4(0.6f, 0f, 0f, 0.4f),
		_ => new Vector4(0f, 0f, 0f, 1f)
	};

	private static bool IsWaterSurface(MapTileType tile) => tile is
		MapTileType.DeepWater or MapTileType.Water or MapTileType.Lake or
		MapTileType.River or MapTileType.Waterfall;

	private static Color Pack(Vector4 weights) => new(
		ToByte(weights.X),
		ToByte(weights.Y),
		ToByte(weights.Z),
		ToByte(weights.W));

	private static byte ToByte(float value) =>
		(byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);

	private static float SmoothStep(float edge0, float edge1, float value)
	{
		var t = Math.Clamp((value - edge0) / (edge1 - edge0), 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	private static float Bilinear(float v00, float v10, float v01, float v11, float fx, float fz)
	{
		var top = v00 + (v10 - v00) * fx;
		var bottom = v01 + (v11 - v01) * fx;
		return top + (bottom - top) * fz;
	}

	private sealed class SplatContext
	{
		private readonly WorldMap _map;
		private readonly ImplicitFractal _macroNoise;
		private readonly ImplicitFractal _detailNoise;

		public SplatContext(WorldMap map)
		{
			_map = map;
			_macroNoise = CreateNoise(unchecked(map.Parameters.Seed + 911), MacroNoiseFrequency);
			_detailNoise = CreateNoise(unchecked(map.Parameters.Seed + 1013), DetailNoiseFrequency);
		}

		private static ImplicitFractal CreateNoise(int seed, float frequency) =>
			new(FractalType.FractionalBrownianMotion, BasisType.Simplex, InterpolationType.Quintic)
			{
				Octaves = 2,
				Frequency = frequency,
				Seed = seed
			};

		public Vector4 ComputeWeights(float worldX, float worldZ)
		{
			var spacing = Constants.TileSizeMeters;
			var column = Math.Clamp(worldX / spacing, 0f, _map.Width - 1);
			var row = Math.Clamp(worldZ / spacing, 0f, _map.Height - 1);
			var x1 = (int)column;
			var z1 = (int)row;
			var x2 = Math.Min(x1 + 1, _map.Width - 1);
			var z2 = Math.Min(z1 + 1, _map.Height - 1);
			var fx = column - x1;
			var fz = row - z1;

			var w00 = TileWeights(_map[x1, z1].MapTile);
			var w10 = TileWeights(_map[x2, z1].MapTile);
			var w01 = TileWeights(_map[x1, z2].MapTile);
			var w11 = TileWeights(_map[x2, z2].MapTile);
			var baseGrass = Bilinear(w00.X, w10.X, w01.X, w11.X, fx, fz);
			var baseRock = Bilinear(w00.Y, w10.Y, w01.Y, w11.Y, fx, fz);
			var baseSnow = Bilinear(w00.Z, w10.Z, w01.Z, w11.Z, fx, fz);
			var baseSand = Bilinear(w00.W, w10.W, w01.W, w11.W, fx, fz);
			var land = Bilinear(
				IsWaterSurface(_map[x1, z1].MapTile) ? 0f : 1f,
				IsWaterSurface(_map[x2, z1].MapTile) ? 0f : 1f,
				IsWaterSurface(_map[x1, z2].MapTile) ? 0f : 1f,
				IsWaterSurface(_map[x2, z2].MapTile) ? 0f : 1f,
				fx,
				fz);

			var macro = (float)_macroNoise.Get(worldX, worldZ) * 0.5f + 0.5f;
			var detail = (float)_detailNoise.Get(worldX, worldZ) * 0.5f + 0.5f;
			var variation = macro * MacroNoiseWeight + detail * DetailNoiseWeight - 0.5f;
			var accent = SmoothStep(0.35f, 0.85f, detail);

			var grass = baseGrass * (1f + variation * 0.5f);
			var rock = baseRock * (1f - variation * 0.5f);
			var snow = baseSnow * (1f + variation * 0.25f);
			var sand = baseSand * (1f - variation * 0.25f);

			// Noise-driven accent patches keep single-material tiles from being flat:
			// rock/dirt in grass and desert, grass on rock, exposed rock in snow.
			rock += accent * land * 0.3f * (baseGrass + baseSand);
			grass += accent * land * 0.12f * baseRock;
			rock += accent * land * 0.15f * baseSnow;

			grass = MathF.Max(0f, grass);
			rock = MathF.Max(0f, rock);
			snow = MathF.Max(0f, snow);
			sand = MathF.Max(0f, sand);

			var sum = grass + rock + snow + sand;
			return sum > 0f
				? new Vector4(grass / sum, rock / sum, snow / sum, sand / sum)
				: new Vector4(1f, 0f, 0f, 0f);
		}
	}
}
