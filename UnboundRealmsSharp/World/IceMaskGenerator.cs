namespace UnboundRealmsSharp.World;

public sealed class IceMaskGenerator
{
	private const float TemperatureFrequency = 1f / 2000f;
	private const float FloeFrequency = 1f / 300f;
	private const float FreezingBase = 0.15f;

	public IceMap Generate(WorldParameters parameters, Heightmap heightmap, LakeMap lakes)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));
		if (heightmap is null)
			throw new ArgumentNullException(nameof(heightmap));
		if (lakes is null)
			throw new ArgumentNullException(nameof(lakes));
		if (lakes.Width != heightmap.Width || lakes.Height != heightmap.Height)
			throw new ArgumentException("Lake map dimensions must match the heightmap.", nameof(lakes));
		parameters.Validate();

		var width = heightmap.Width;
		var height = heightmap.Height;
		var count = width * height;
		var isIce = new bool[count];
		var weights = parameters.BiomeWeights;

		if (weights.Ice <= 0f)
			return new IceMap(width, height, isIce);

		var spacing = parameters.WorldSizeMeters / (width - 1);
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
				var surfaceHeight = heightmap[x, y];
				var isLake = lakes.HasLake(x, y);
				if (!isLake && surfaceHeight > waterLevel)
					continue;

				var worldX = x * spacing;
				var altitude = isLake
					? Math.Clamp((lakes.GetSurfaceLevel(x, y) - waterLevel) / landRange, 0f, 1f)
					: 0f;
				var temperatureNoiseValue = (temperatureNoise.GetNormalized2D(worldX, worldY) - 0.5f) * 0.35f;
				var floeNoiseValue = (floeNoise.GetNormalized2D(worldX, worldY) - 0.5f) * 0.15f;
				var temperature = latitudeTemp * 0.9f + temperatureNoiseValue + floeNoiseValue - altitude * 0.4f;

				if (temperature < freezingThreshold)
					isIce[y * width + x] = true;
			}
		}

		return new IceMap(width, height, isIce);
	}
}
