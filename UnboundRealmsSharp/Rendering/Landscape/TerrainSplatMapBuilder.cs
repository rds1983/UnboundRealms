using Microsoft.Xna.Framework;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Landscape;

/// <summary>
/// Builds per-patch terrain splat weights (R = grass, G = rock, B = snow, A = sand) from
/// continuous terrain data rather than map-tile colors. Every texel samples bilinearly
/// interpolated height, continuous climate/moisture noise matching BiomeClassifier, slope, and
/// multi-scale detail noise, so materials blend and vary within heightfield tiles.
/// </summary>
public static class TerrainSplatMapBuilder
{
	private const float TemperatureFrequency = 1f / 2000f;
	private const float MoistureFrequency = 1f / 600f;
	private const float MacroNoiseFrequency = 1f / 110f;
	private const float DetailNoiseFrequency = 1f / 8f;
	private const float MacroNoiseWeight = 0.55f;
	private const float DetailNoiseWeight = 0.45f;
	private const float RockSlopeStart = 0.35f;
	private const float RockSlopeEnd = 1.1f;
	private const float HighRockStart = 0.55f;
	private const float HighRockEnd = 0.85f;
	private const float HighRockStrength = 0.6f;
	private const float ShoreWidth = 0.03f;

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

		var spacing = map.SpacingMeters;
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

	private readonly struct TerrainSample
	{
		public float Height { get; init; }
		public float LakeRiver { get; init; }
		public float Ice { get; init; }
	}

	private sealed class SplatContext
	{
		private readonly WorldMap _map;
		private readonly ProceduralNoise _macroNoise;
		private readonly ProceduralNoise _detailNoise;
		private readonly ProceduralNoise _temperatureNoise;
		private readonly ProceduralNoise _moistureNoise;
		private readonly float _waterLevel;
		private readonly float _effectiveWaterLevel;
		private readonly float _landRange;
		private readonly float _snowLine;
		private readonly float _snowTempThreshold;
		private readonly float _tundraTempThreshold;
		private readonly float _desertMoistureThreshold;

		public SplatContext(WorldMap map)
		{
			_map = map;
			var parameters = map.Parameters;
			var weights = parameters.BiomeWeights;
			_waterLevel = parameters.WaterLevel;
			_effectiveWaterLevel = Math.Clamp(parameters.WaterLevel * (0.5f + 0.5f * weights.Ocean), 0f, 1f);
			_landRange = MathF.Max(1f - _effectiveWaterLevel, 0.0001f);
			_snowLine = Math.Clamp(1f - 0.25f * weights.Snow, 0f, 1f);
			_snowTempThreshold = Math.Clamp(0.25f * weights.Snow, 0f, 1f);
			_tundraTempThreshold = Math.Clamp(0.45f * weights.Tundra, 0f, 1f);
			_desertMoistureThreshold = Math.Clamp(
				0.35f * weights.Desert / MathF.Max(weights.Forest, 0.0001f),
				0f,
				1f);

			_macroNoise = new ProceduralNoise(
				unchecked(parameters.Seed + 911),
				NoiseAlgorithm.OpenSimplex2,
				MacroNoiseFrequency);
			_macroNoise.EnableFbm(3);
			_detailNoise = new ProceduralNoise(
				unchecked(parameters.Seed + 1013),
				NoiseAlgorithm.OpenSimplex2,
				DetailNoiseFrequency);
			_detailNoise.EnableFbm(2);
			_temperatureNoise = new ProceduralNoise(
				unchecked(parameters.Seed + 503),
				NoiseAlgorithm.OpenSimplex2,
				TemperatureFrequency);
			_temperatureNoise.EnableFbm(3);
			_moistureNoise = new ProceduralNoise(
				unchecked(parameters.Seed + 607),
				NoiseAlgorithm.OpenSimplex2,
				MoistureFrequency);
			_moistureNoise.EnableFbm(4);
		}

		public Vector4 ComputeWeights(float worldX, float worldZ)
		{
			var sample = SampleTerrain(worldX, worldZ);
			var slope = ComputeSlope(worldX, worldZ);
			var macro = _macroNoise.GetNormalized2D(worldX, worldZ);
			var detail = _detailNoise.GetNormalized2D(worldX, worldZ);
			var noiseValue = macro * MacroNoiseWeight + detail * DetailNoiseWeight;
			var detailPerturb = detail - 0.5f;

			var altitude = Math.Clamp(
				(sample.Height - _effectiveWaterLevel) / _landRange,
				0f,
				1f);

			// Continuous climate matching BiomeClassifier, plus detail-noise perturbation so
			// snow/tundra/desert edges break up organically within heightfield tiles.
			var latitude = Math.Clamp(
				worldZ / MathF.Max((_map.Height - 1) * _map.SpacingMeters, 0.0001f),
				0f,
				1f);
			var latitudeTemp = 1f - MathF.Abs(latitude * 2f - 1f);
			var temperature = latitudeTemp * 0.9f +
				(_temperatureNoise.GetNormalized2D(worldX, worldZ) - 0.5f) * 0.35f -
				altitude * 0.4f;
			var temperatureNoisy = temperature + detailPerturb * 0.12f;
			var moistureNoisy =
				_moistureNoise.GetNormalized2D(worldX, worldZ) + detailPerturb * 0.15f;

			var snowClimate = 1f - SmoothStep(
				_snowTempThreshold - 0.05f,
				_snowTempThreshold + 0.05f,
				temperatureNoisy);
			var tundra = 1f - SmoothStep(
				_tundraTempThreshold - 0.05f,
				_tundraTempThreshold + 0.05f,
				temperatureNoisy);
			var snowBiome = MathF.Max(snowClimate, tundra * 0.35f);
			var warm = 1f - tundra;
			var desert = warm * (1f - SmoothStep(
				_desertMoistureThreshold - 0.04f,
				_desertMoistureThreshold + 0.04f,
				moistureNoisy));

			var rock = MathF.Max(
				SmoothStep(
					RockSlopeStart,
					RockSlopeEnd,
					slope + (noiseValue - 0.5f) * 0.45f),
				SmoothStep(
					HighRockStart,
					HighRockEnd,
					altitude + (noiseValue - 0.5f) * 0.08f) * HighRockStrength);
			rock *= 0.8f + 0.2f * noiseValue;

			var snow = SmoothStep(
				_snowLine - 0.05f,
				_snowLine + 0.05f,
				altitude + (noiseValue - 0.5f) * 0.08f);
			snow = MathF.Max(snow, snowBiome * (0.8f + 0.2f * noiseValue));

			var sand = desert * (0.75f + 0.25f * noiseValue);
			var shore = 1f - SmoothStep(
				0f,
				ShoreWidth,
				sample.Height - _waterLevel + (noiseValue - 0.5f) * 0.015f);
			sand = MathF.Max(sand, shore);

			var grass = MathF.Max(0f, 1f - (rock + snow + sand));

			// Lake/river beds and submerged ground use sand; frozen water uses snow.
			var lakeRiver = SmoothStep(0.35f, 0.65f, sample.LakeRiver + detailPerturb * 0.25f);
			var submerged = sample.Height <= _waterLevel ? 1f : 0f;
			var waterBed = MathF.Max(lakeRiver, submerged);
			if (waterBed > 0f)
			{
				var keep = 1f - waterBed;
				grass *= keep;
				rock *= keep;
				snow *= keep;
				sand = sand * keep + waterBed;
			}

			var ice = SmoothStep(0.35f, 0.65f, sample.Ice + detailPerturb * 0.25f);
			if (ice > 0f)
			{
				var keep = 1f - ice;
				grass *= keep;
				rock *= keep;
				sand *= keep;
				snow = snow * keep + ice;
			}

			var sum = grass + rock + snow + sand;
			return sum > 0f
				? new Vector4(grass / sum, rock / sum, snow / sum, sand / sum)
				: new Vector4(1f, 0f, 0f, 0f);
		}

		private TerrainSample SampleTerrain(float worldX, float worldZ)
		{
			var spacing = _map.SpacingMeters;
			var column = Math.Clamp(worldX / spacing, 0f, _map.Width - 1);
			var row = Math.Clamp(worldZ / spacing, 0f, _map.Height - 1);
			var x1 = (int)column;
			var z1 = (int)row;
			var x2 = Math.Min(x1 + 1, _map.Width - 1);
			var z2 = Math.Min(z1 + 1, _map.Height - 1);
			var fx = column - x1;
			var fz = row - z1;

			var t00 = _map[x1, z1];
			var t10 = _map[x2, z1];
			var t01 = _map[x1, z2];
			var t11 = _map[x2, z2];

			return new TerrainSample
			{
				Height = Bilinear(t00.Height, t10.Height, t01.Height, t11.Height, fx, fz),
				LakeRiver = Bilinear(
					t00.IsLake || t00.IsRiver ? 1f : 0f,
					t10.IsLake || t10.IsRiver ? 1f : 0f,
					t01.IsLake || t01.IsRiver ? 1f : 0f,
					t11.IsLake || t11.IsRiver ? 1f : 0f,
					fx,
					fz),
				Ice = Bilinear(
					t00.IsIce ? 1f : 0f,
					t10.IsIce ? 1f : 0f,
					t01.IsIce ? 1f : 0f,
					t11.IsIce ? 1f : 0f,
					fx,
					fz)
			};
		}

		private float SampleHeight(float worldX, float worldZ)
		{
			var spacing = _map.SpacingMeters;
			var column = Math.Clamp(worldX / spacing, 0f, _map.Width - 1);
			var row = Math.Clamp(worldZ / spacing, 0f, _map.Height - 1);
			var x1 = (int)column;
			var z1 = (int)row;
			var x2 = Math.Min(x1 + 1, _map.Width - 1);
			var z2 = Math.Min(z1 + 1, _map.Height - 1);
			var fx = column - x1;
			var fz = row - z1;

			var h00 = _map[x1, z1].Height;
			var h10 = _map[x2, z1].Height;
			var h01 = _map[x1, z2].Height;
			var h11 = _map[x2, z2].Height;
			var top = h00 + (h10 - h00) * fx;
			var bottom = h01 + (h11 - h01) * fx;
			return top + (bottom - top) * fz;
		}

		private float ComputeSlope(float worldX, float worldZ)
		{
			var step = _map.SpacingMeters * 0.5f;
			var elevation = _map.Parameters.Elevation;
			var dx = (SampleHeight(worldX + step, worldZ) - SampleHeight(worldX - step, worldZ)) *
				elevation / (2f * step);
			var dz = (SampleHeight(worldX, worldZ + step) - SampleHeight(worldX, worldZ - step)) *
				elevation / (2f * step);
			return MathF.Sqrt(dx * dx + dz * dz);
		}
	}
}
