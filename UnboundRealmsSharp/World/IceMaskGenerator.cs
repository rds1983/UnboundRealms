namespace UnboundRealmsSharp.World;

public sealed class IceMaskGenerator
{
	private const float TemperatureFrequency = 1f / 2000f;
	private const float FloeFrequency = 1f / 300f;
	private const float FreezingBase = 0.15f;

	public void Generate(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		foreach (var tile in map.Tiles)
			tile.IsIce = false;

		var parameters = map.Parameters;
		var weights = parameters.BiomeWeights;
		if (weights.Ice <= 0f)
			return;

		var width = map.Width;
		var height = map.Height;
		var spacing = map.SpacingMeters;
		var freezingThreshold = Math.Clamp(FreezingBase * weights.Ice, 0f, 1f);
		var waterLevel = parameters.WaterLevel;
		var landRange = MathF.Max(1f - waterLevel, 0.0001f);

		var temperatureNoise = new ProceduralNoise(unchecked(parameters.Seed + 701), NoiseAlgorithm.OpenSimplex2, TemperatureFrequency);
		temperatureNoise.EnableFbm(3);
		var floeNoise = new ProceduralNoise(unchecked(parameters.Seed + 809), NoiseAlgorithm.OpenSimplex2, FloeFrequency);
		floeNoise.EnableFbm(3);

		for (var y = 0; y < height; y++)
		{
			var latitude = y / (float)(height - 1);
			var latitudeTemp = 1f - MathF.Abs(latitude * 2f - 1f);
			var worldY = y * spacing;

			for (var x = 0; x < width; x++)
			{
				var tile = map[x, y];
				var isInlandWater = tile.IsInlandWater;
				if (!isInlandWater && tile.Height > waterLevel)
					continue;

				var worldX = x * spacing;
				var altitude = isInlandWater
					? Math.Clamp((tile.WaterBody!.SurfaceLevel - waterLevel) / landRange, 0f, 1f)
					: 0f;
				var temperatureNoiseValue = (temperatureNoise.GetNormalized2D(worldX, worldY) - 0.5f) * 0.35f;
				var floeNoiseValue = (floeNoise.GetNormalized2D(worldX, worldY) - 0.5f) * 0.15f;
				var temperature = latitudeTemp * 0.9f + temperatureNoiseValue + floeNoiseValue - altitude * 0.4f;

				if (temperature < freezingThreshold)
					tile.IsIce = true;
			}
		}
	}
}
