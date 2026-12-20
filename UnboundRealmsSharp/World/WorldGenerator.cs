namespace UnboundRealmsSharp.World;

public sealed class WorldGenerator
{
	private const int TotalSteps = WrappedWorldGenerator.StageCount + 2;

	/// <summary>
	/// Generates a complete deterministic world from <paramref name="parameters"/> using the
	/// wrapped world generator, then partitions land into regions and assigns names.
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
		var step = 0;
		new WrappedWorldGenerator().Generate(map, stage => Report(progress, stage, ++step));
		Report(progress, "Regions", ++step);
		new RegionPartitioner().Generate(map);
		Report(progress, "Naming", ++step);
		new WorldNaming().Assign(map);
		return map;
	}

	private static void Report(Action<WorldGenerationProgress>? progress, string stage, int step) =>
		progress?.Invoke(new WorldGenerationProgress(stage, step, TotalSteps));
}
