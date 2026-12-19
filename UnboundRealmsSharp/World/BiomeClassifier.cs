namespace UnboundRealmsSharp.World;

public sealed class BiomeClassifier
{
	private const float TemperatureFrequency = 1f / 2000f;
	private const float MoistureFrequency = 1f / 600f;

	public void Classify(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var parameters = map.Parameters;
		var width = map.Width;
		var height = map.Height;
		var spacing = map.SpacingMeters;
		var weights = parameters.BiomeWeights;

		var effectiveWaterLevel = Math.Clamp(parameters.WaterLevel * (0.5f + 0.5f * weights.Ocean), 0f, 1f);
		var freezingThreshold = Math.Clamp(0.15f * weights.Ice, 0f, 1f);
		var snowTempThreshold = Math.Clamp(0.25f * weights.Snow, 0f, 1f);
		var snowLine = Math.Clamp(1f - 0.25f * weights.Snow, 0f, 1f);
		var tundraTempThreshold = Math.Clamp(0.45f * weights.Tundra, 0f, 1f);
		var desertMoistureThreshold = Math.Clamp(0.35f * weights.Desert / MathF.Max(weights.Forest, 0.0001f), 0f, 1f);

		var temperatureNoise = new ProceduralNoise(unchecked(parameters.Seed + 503), NoiseAlgorithm.OpenSimplex2, TemperatureFrequency);
		temperatureNoise.EnableFbm(3);

		var moistureNoise = new ProceduralNoise(unchecked(parameters.Seed + 607), NoiseAlgorithm.OpenSimplex2, MoistureFrequency);
		moistureNoise.EnableFbm(4);

		var landRange = MathF.Max(1f - effectiveWaterLevel, 0.0001f);

		for (var y = 0; y < height; y++)
		{
			var latitude = y / (float)(height - 1);
			var latitudeTemp = 1f - MathF.Abs(latitude * 2f - 1f);
			var worldY = y * spacing;

			for (var x = 0; x < width; x++)
			{
				var tile = map[x, y];
				var surfaceHeight = tile.Height;
				var worldX = x * spacing;
				var temperatureNoiseValue = temperatureNoise.GetNormalized2D(worldX, worldY) - 0.5f;
				var altitude = surfaceHeight > effectiveWaterLevel
					? Math.Clamp((surfaceHeight - effectiveWaterLevel) / landRange, 0f, 1f)
					: 0f;
				var temperature = latitudeTemp * 0.9f + temperatureNoiseValue * 0.35f - altitude * 0.4f;

				BiomeType biome;
				if (surfaceHeight <= effectiveWaterLevel)
				{
					biome = temperature < freezingThreshold ? BiomeType.Ice : BiomeType.Ocean;
				}
				else if (temperature < snowTempThreshold || altitude > snowLine)
				{
					biome = BiomeType.Snow;
				}
				else if (temperature < tundraTempThreshold)
				{
					biome = BiomeType.Tundra;
				}
				else
				{
					var moisture = moistureNoise.GetNormalized2D(worldX, worldY);
					biome = moisture < desertMoistureThreshold ? BiomeType.Desert : BiomeType.Forest;
				}

				tile.Biome = biome;
			}
		}
	}
}
