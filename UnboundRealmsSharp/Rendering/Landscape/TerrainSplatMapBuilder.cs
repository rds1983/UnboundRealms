using Microsoft.Xna.Framework;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Landscape;

/// <summary>
/// Builds the RGBA terrain splat map (R = grass, G = rock, B = snow, A = sand) from terrain
/// data rather than map-tile colors: slope drives rock, altitude/biome drive snow, desert and
/// shorelines drive sand, and noise perturbs the thresholds for organic transitions. Water
/// beds use sand and frozen water uses snow.
/// </summary>
public static class TerrainSplatMapBuilder
{
	private const float NoiseFrequency = 1f / 110f;
	private const float RockSlopeStart = 0.35f;
	private const float RockSlopeEnd = 1.1f;
	private const float HighRockStart = 0.55f;
	private const float HighRockEnd = 0.85f;
	private const float HighRockStrength = 0.6f;
	private const float ShoreWidth = 0.03f;
	private const float ShoreStrength = 0.9f;

	public static Color[] BuildColors(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var parameters = map.Parameters;
		var width = map.Width;
		var height = map.Height;
		var waterLevel = parameters.WaterLevel;
		var snowLine = Math.Clamp(1f - 0.25f * parameters.BiomeWeights.Snow, 0f, 1f);
		var noise = new ProceduralNoise(unchecked(parameters.Seed + 911), NoiseAlgorithm.OpenSimplex2, NoiseFrequency);
		noise.EnableFbm(3);

		var colors = new Color[width * height];
		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var tile = map[x, y];
				Vector4 weights;

				if (tile.IsIce)
				{
					weights = new Vector4(0f, 0f, 1f, 0f);
				}
				else if (tile.IsLake || tile.IsRiver || tile.Height <= waterLevel)
				{
					weights = new Vector4(0f, 0f, 0f, 1f);
				}
				else
				{
					var noiseValue = noise.GetNormalized2D(x * map.SpacingMeters, y * map.SpacingMeters);
					var altitude = Math.Clamp(
						(tile.Height - waterLevel) / MathF.Max(1f - waterLevel, 0.0001f),
						0f,
						1f);
					var slope = ComputeSlope(map, x, y);

					var rock = MathF.Max(
						SmoothStep(RockSlopeStart, RockSlopeEnd, slope + (noiseValue - 0.5f) * 0.35f),
						SmoothStep(HighRockStart, HighRockEnd, altitude) * HighRockStrength);
					rock *= 0.8f + 0.2f * noiseValue;

					var snow = SmoothStep(
						snowLine - 0.05f,
						snowLine + 0.05f,
						altitude + (noiseValue - 0.5f) * 0.06f);
					var snowBiome = tile.Biome switch
					{
						BiomeType.Snow or BiomeType.Ice => 1f,
						BiomeType.Tundra => 0.35f,
						_ => 0f
					};
					snow = MathF.Max(snow, snowBiome * (0.75f + 0.25f * noiseValue));

					var sand = tile.Biome == BiomeType.Desert
						? 0.85f + 0.15f * noiseValue
						: 0f;
					var shore = (1f - SmoothStep(
						0f,
						ShoreWidth,
						tile.Height - waterLevel + (noiseValue - 0.5f) * 0.01f)) * ShoreStrength;
					sand = MathF.Max(sand, shore);

					// Remaining coverage is grass; normalize so the four channels sum to one.
					var grass = 1f - Math.Clamp(rock + snow + sand, 0f, 1f);
					var sum = grass + rock + snow + sand;
					weights = sum > 0f
						? new Vector4(grass / sum, rock / sum, snow / sum, sand / sum)
						: new Vector4(1f, 0f, 0f, 0f);
				}

				colors[y * width + x] = new Color(
					ToByte(weights.X),
					ToByte(weights.Y),
					ToByte(weights.Z),
					ToByte(weights.W));
			}
		}

		return colors;
	}

	/// <summary>
	/// Heightfield gradient magnitude (rise over run) from central differences in height map
	/// samples, converted to world units with the map's elevation and spacing.
	/// </summary>
	private static float ComputeSlope(WorldMap map, int x, int y)
	{
		var x0 = Math.Max(0, x - 1);
		var x1 = Math.Min(map.Width - 1, x + 1);
		var y0 = Math.Max(0, y - 1);
		var y1 = Math.Min(map.Height - 1, y + 1);
		var elevation = map.Parameters.Elevation;
		var spacing = map.SpacingMeters;

		var dx = (map[x1, y].Height - map[x0, y].Height) * elevation / ((x1 - x0) * spacing);
		var dy = (map[x, y1].Height - map[x, y0].Height) * elevation / ((y1 - y0) * spacing);
		return MathF.Sqrt(dx * dx + dy * dy);
	}

	private static float SmoothStep(float edge0, float edge1, float value)
	{
		var t = Math.Clamp((value - edge0) / (edge1 - edge0), 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	private static byte ToByte(float value) =>
		(byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);
}
