namespace UnboundRealmsSharp.World;

public sealed class WorldGenerator
{
	private const int TotalSteps = 11;

	/// <summary>
	/// Generates a complete deterministic world from <paramref name="parameters"/>.
	/// </summary>
	/// <param name="parameters">World shape, climate, and water settings.</param>
	/// <param name="progress">
	/// Optional callback invoked once before each generation pass. It runs on the caller's thread
	/// and is useful for reporting stage progress when generation is performed off the UI thread.
	/// </param>
	public WorldMap Generate(WorldParameters parameters, Action<WorldGenerationProgress>? progress = null)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));
		parameters.Validate();

		var map = new WorldMap(parameters);
		Report(progress, "Heightmap", 1);
		new HeightmapGenerator().Generate(map);
		Report(progress, "Lake basins", 2);
		new LakeBasinShaper().Generate(map);
		Report(progress, "Biomes", 3);
		new BiomeClassifier().Classify(map);
		Report(progress, "Lakes and ponds", 4);
		new LakeGenerator().Generate(map);
		Report(progress, "Rivers", 5);
		new RiverNetworkGenerator().Generate(map);
		Report(progress, "Ocean water", 6);
		new WaterBodyGenerator().Generate(map);
		Report(progress, "Waterfalls", 7);
		new WaterfallGenerator().Generate(map);
		Report(progress, "Ice mask", 8);
		new IceMaskGenerator().Generate(map);
		Report(progress, "Map tiles", 9);
		new MapTileClassifier().Classify(map);
		Report(progress, "Regions", 10);
		new RegionPartitioner().Generate(map);
		Report(progress, "Naming", 11);
		new WorldNaming().Assign(map);
		return map;
	}

	private static void Report(Action<WorldGenerationProgress>? progress, string stage, int step) =>
		progress?.Invoke(new WorldGenerationProgress(stage, step, TotalSteps));
}
