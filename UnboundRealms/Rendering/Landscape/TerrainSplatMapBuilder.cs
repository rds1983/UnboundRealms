using Microsoft.Xna.Framework;
using TinkerWorX.AccidentalNoiseLibrary;
using UnboundRealms.World;

namespace UnboundRealms.Rendering.Landscape;

/// <summary>
/// Builds per-patch terrain splat weights (R = grass, G = rock, B = snow, A = sand) from the
/// tile's height, slope, biome, water body kind, and map tile classification. Weights are
/// computed per heightfield tile, smoothed across a 3x3 tile neighborhood to avoid abrupt
/// material jumps, and bilinearly sampled at each patch texel; noise adds natural variation.
/// </summary>
public static class TerrainSplatMapBuilder
{
	private const float MacroNoiseFrequency = 1f / 40f;
	private const float DetailNoiseFrequency = 1f / 6f;
	private const float MacroNoiseWeight = 0.3f;
	private const float DetailNoiseWeight = 0.7f;

	private static readonly Vector4 GrassAxis = new(1f, 0f, 0f, 0f);
	private static readonly Vector4 SnowAxis = new(0f, 0f, 1f, 0f);
	private static readonly Vector4 SandAxis = new(0f, 0f, 0f, 1f);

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

		var mapping = BuildTileWeights(map, sampleX1, sampleZ1, sampleX2, sampleZ2);
		var context = new SplatContext(map);
		var colors = new Color[resolution * resolution];
		var spanX = sampleX2 - sampleX1;
		var spanZ = sampleZ2 - sampleZ1;
		var last = resolution - 1;
		var spacing = Constants.TileSizeMeters;

		for (var row = 0; row < resolution; row++)
		{
			var worldZ = (sampleZ1 + spanZ * (row / (float)last)) * spacing;
			for (var column = 0; column < resolution; column++)
			{
				var worldX = (sampleX1 + spanX * (column / (float)last)) * spacing;
				var weights = context.ComputeWeights(worldX, worldZ, mapping);
				colors[row * resolution + column] = Pack(weights);
			}
		}

		return colors;
	}

	/// <summary>
	/// Computes raw material weights for every tile in the patch plus one tile of surrounding
	/// context, then smooths them with a 3x3 kernel so material boundaries transition gradually.
	/// </summary>
	private static WeightMapping BuildTileWeights(
		WorldMap map,
		int sampleX1,
		int sampleZ1,
		int sampleX2,
		int sampleZ2)
	{
		var rawMinX = Math.Max(0, sampleX1 - 1);
		var rawMinZ = Math.Max(0, sampleZ1 - 1);
		var rawMaxX = Math.Min(map.Width - 1, sampleX2 + 1);
		var rawMaxZ = Math.Min(map.Height - 1, sampleZ2 + 1);
		var rawWidth = rawMaxX - rawMinX + 1;
		var rawHeight = rawMaxZ - rawMinZ + 1;

		var raw = new Vector4[rawWidth * rawHeight];
		var rawLand = new float[rawWidth * rawHeight];
		for (var z = rawMinZ; z <= rawMaxZ; z++)
		{
			for (var x = rawMinX; x <= rawMaxX; x++)
			{
				var index = (z - rawMinZ) * rawWidth + (x - rawMinX);
				raw[index] = ComputeRawTileWeights(map, x, z);
				rawLand[index] = IsWaterSurface(map[x, z]) ? 0f : 1f;
			}
		}

		var spanX = sampleX2 - sampleX1;
		var spanZ = sampleZ2 - sampleZ1;
		var width = spanX + 1;
		var height = spanZ + 1;
		var smoothed = new Vector4[width * height];
		var smoothedLand = new float[width * height];

		for (var localZ = 0; localZ <= spanZ; localZ++)
		{
			var globalZ = sampleZ1 + localZ;
			for (var localX = 0; localX <= spanX; localX++)
			{
				var globalX = sampleX1 + localX;
				var sum = Vector4.Zero;
				var landSum = 0f;
				var weightSum = 0f;

				for (var dz = -1; dz <= 1; dz++)
				{
					var sampleZ = Math.Clamp(globalZ + dz, rawMinZ, rawMaxZ);
					for (var dx = -1; dx <= 1; dx++)
					{
						var sampleX = Math.Clamp(globalX + dx, rawMinX, rawMaxX);
						var weight = (dx == 0 ? 2f : 1f) * (dz == 0 ? 2f : 1f);
						var rawIndex = (sampleZ - rawMinZ) * rawWidth + (sampleX - rawMinX);
						sum += raw[rawIndex] * weight;
						landSum += rawLand[rawIndex] * weight;
						weightSum += weight;
					}
				}

				var smoothIndex = localZ * width + localX;
				smoothed[smoothIndex] = sum / weightSum;
				smoothedLand[smoothIndex] = landSum / weightSum;
			}
		}

		return new WeightMapping(sampleX1, sampleZ1, spanX, spanZ, width, smoothed, smoothedLand);
	}

	/// <summary>
	/// Derives a tile's unsmoothed material weights from all tile data:
	/// height above water (shore sand and altitude snow), slope (exposed rock), biome, water body
	/// kind (frozen ice vs open water), and the map tile classification.
	/// </summary>
	private static Vector4 ComputeRawTileWeights(WorldMap map, int x, int z)
	{
		var tile = map[x, z];
		var kind = tile.WaterBodyKind;
		var mapTile = tile.MapTile;
		var biome = tile.Biome;

		var isWater = IsWaterSurface(tile);
		if (biome == BiomeType.Ice || mapTile is MapTileType.Ice or MapTileType.Snow ||
			(isWater && tile.Temperature < Constants.FreezingTemperature))
		{
			var frozen = isWater ? SnowAxis : new Vector4(0f, 0.10f, 0.90f, 0f);
			if (!isWater)
				ApplySlope(map, x, z, ref frozen);
			return Normalize(ApplyTemperature(frozen, tile.Temperature));
		}

		if (isWater)
		{
			return Normalize(ApplyTemperature(SandAxis, tile.Temperature));
		}

		var weights = biome switch
		{
			BiomeType.Desert => new Vector4(0.05f, 0.05f, 0f, 0.90f),
			BiomeType.Savanna => new Vector4(0.40f, 0.05f, 0f, 0.55f),
			BiomeType.Tundra => new Vector4(0.50f, 0.05f, 0.15f, 0.30f),
			BiomeType.Ice => new Vector4(0f, 0.10f, 0.90f, 0f),
			BiomeType.Grassland => new Vector4(0.85f, 0.10f, 0f, 0.05f),
			BiomeType.Woodland or BiomeType.SeasonalForest or
				BiomeType.TemperateRainforest or BiomeType.TropicalRainforest =>
				new Vector4(0.85f, 0.10f, 0f, 0.05f),
			BiomeType.BorealForest => new Vector4(0.75f, 0.10f, 0.15f, 0f),
			_ => new Vector4(0.05f, 0.05f, 0f, 0.90f)
		};

		weights = mapTile switch
		{
			MapTileType.Forest or MapTileType.Grassland => Vector4.Lerp(weights, GrassAxis, 0.6f),
			MapTileType.Hill => Vector4.Lerp(weights, new Vector4(0.40f, 0.50f, 0f, 0.10f), 0.55f),
			MapTileType.Mountain => Vector4.Lerp(weights, new Vector4(0f, 0.90f, 0.10f, 0f), 0.8f),
			MapTileType.Desert => Vector4.Lerp(weights, new Vector4(0f, 0.05f, 0f, 0.95f), 0.6f),
			MapTileType.Tundra => Vector4.Lerp(weights, new Vector4(0.50f, 0.05f, 0.15f, 0.30f), 0.6f),
			_ => weights
		};

		var altitude = Math.Clamp(
			(tile.Height - map.Parameters.WaterLevel) / MathF.Max(1f - map.Parameters.WaterLevel, 0.0001f),
			0f,
			1f);

		// Low shoreline blends toward sand; cold high ground blends toward snow.
		var shore = (1f - SmoothStep(0.01f, 0.12f, altitude)) * 0.6f;
		weights = Vector4.Lerp(weights, SandAxis, shore);

		var coldness = 1f - SmoothStep(0.10f, 0.90f, tile.Temperature);
		var snowLine = SmoothStep(0.35f, 0.92f, altitude) * coldness * 0.85f;
		weights = Vector4.Lerp(weights, SnowAxis, snowLine);

		// Steep slopes expose rock last so cliffs stay rocky even near the shore or snow line.
		ApplySlope(map, x, z, ref weights);
		return Normalize(ApplyTemperature(weights, tile.Temperature));
	}

	/// <summary>
	/// Polar temperatures force snow cover regardless of height, slope, or biome; warmer areas
	/// blend out of the forced snow toward their normal material mix.
	/// </summary>
	private static Vector4 ApplyTemperature(Vector4 weights, float temperature)
	{
		var polarSnow = 1f - SmoothStep(0.08f, 0.28f, temperature);
		return polarSnow > 0f ? Vector4.Lerp(weights, SnowAxis, polarSnow) : weights;
	}

	/// <summary>Shifts material weights toward rock according to the heightfield slope.</summary>
	private static void ApplySlope(WorldMap map, int x, int z, ref Vector4 weights)
	{
		var slope = ComputeSlope(map, x, z);
		var rockShift = SmoothStep(0.12f, 0.55f, slope) * 0.85f;
		if (rockShift <= 0f)
			return;

		var nonRock = weights.X + weights.Y + weights.Z + weights.W - weights.Y;
		var keep = 1f - rockShift;
		weights.X *= keep;
		weights.Y = weights.Y * keep + nonRock * rockShift;
		weights.Z *= keep;
		weights.W *= keep;
	}

	/// <summary>Heightfield gradient magnitude in meters per meter at a tile.</summary>
	private static float ComputeSlope(WorldMap map, int x, int z)
	{
		var spacing = Constants.TileSizeMeters;
		var elevation = map.Parameters.Elevation;
		var leftX = Math.Max(0, x - 1);
		var rightX = Math.Min(map.Width - 1, x + 1);
		var upZ = Math.Max(0, z - 1);
		var downZ = Math.Min(map.Height - 1, z + 1);

		var dx = (map[rightX, z].Height - map[leftX, z].Height) * elevation /
			MathF.Max((rightX - leftX) * spacing, spacing);
		var dz = (map[x, downZ].Height - map[x, upZ].Height) * elevation /
			MathF.Max((downZ - upZ) * spacing, spacing);
		return MathF.Sqrt(dx * dx + dz * dz);
	}

	private static Vector4 Normalize(Vector4 weights)
	{
		weights.X = MathF.Max(0f, weights.X);
		weights.Y = MathF.Max(0f, weights.Y);
		weights.Z = MathF.Max(0f, weights.Z);
		weights.W = MathF.Max(0f, weights.W);
		var sum = weights.X + weights.Y + weights.Z + weights.W;
		return sum > 0f ? weights / sum : GrassAxis;
	}

	private static bool IsWaterSurface(Tile tile) =>
		tile.WaterBodyKind is WaterBodyKind.Ocean or WaterBodyKind.Lake or WaterBodyKind.Pond ||
		tile.MapTile is MapTileType.DeepWater or MapTileType.Water or MapTileType.Lake;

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

	private sealed class WeightMapping
	{
		private readonly int _sampleX1;
		private readonly int _sampleZ1;
		private readonly int _spanX;
		private readonly int _spanZ;
		private readonly int _width;
		private readonly Vector4[] _weights;
		private readonly float[] _land;

		public WeightMapping(
			int sampleX1,
			int sampleZ1,
			int spanX,
			int spanZ,
			int width,
			Vector4[] weights,
			float[] land)
		{
			_sampleX1 = sampleX1;
			_sampleZ1 = sampleZ1;
			_spanX = spanX;
			_spanZ = spanZ;
			_width = width;
			_weights = weights;
			_land = land;
		}

		public void Sample(float worldX, float worldZ, out Vector4 weights, out float land)
		{
			var spacing = Constants.TileSizeMeters;
			var column = Math.Clamp(worldX / spacing - _sampleX1, 0f, _spanX);
			var row = Math.Clamp(worldZ / spacing - _sampleZ1, 0f, _spanZ);
			var x1 = Math.Min((int)column, _spanX - 1);
			var z1 = Math.Min((int)row, _spanZ - 1);
			var x2 = x1 + 1;
			var z2 = z1 + 1;
			var fx = column - x1;
			var fz = row - z1;

			var i00 = z1 * _width + x1;
			var i10 = z1 * _width + x2;
			var i01 = z2 * _width + x1;
			var i11 = z2 * _width + x2;

			var top = Vector4.Lerp(_weights[i00], _weights[i10], fx);
			var bottom = Vector4.Lerp(_weights[i01], _weights[i11], fx);
			weights = Vector4.Lerp(top, bottom, fz);

			var topLand = _land[i00] + (_land[i10] - _land[i00]) * fx;
			var bottomLand = _land[i01] + (_land[i11] - _land[i01]) * fx;
			land = topLand + (bottomLand - topLand) * fz;
		}
	}

	private sealed class SplatContext
	{
		private readonly ImplicitFractal _macroNoise;
		private readonly ImplicitFractal _detailNoise;

		public SplatContext(WorldMap map)
		{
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

		public Vector4 ComputeWeights(float worldX, float worldZ, WeightMapping mapping)
		{
			mapping.Sample(worldX, worldZ, out var baseWeights, out var land);
			var baseGrass = baseWeights.X;
			var baseRock = baseWeights.Y;
			var baseSnow = baseWeights.Z;
			var baseSand = baseWeights.W;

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

			return Normalize(new Vector4(grass, rock, snow, sand));
		}
	}
}
