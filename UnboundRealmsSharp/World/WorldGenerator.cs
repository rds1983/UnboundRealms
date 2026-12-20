namespace UnboundRealmsSharp.World;

/// <summary>
/// Wrapped world generator ported from WorldGeneratorFinal
/// (https://github.com/jongallant/WorldGeneratorFinal, MIT; see Licenses/libraries.md).
/// It samples 4D toroidal noise to generate height, heat, and moisture maps, loads the terrain
/// tiles, grows and digs rivers, adjusts moisture around rivers, and assigns climate biomes.
/// The tile grid wraps on both axes for noise and neighbor traversal; regions and names are
/// generated afterwards by the retained <see cref="RegionPartitioner"/> and <see cref="WorldNaming"/>.
/// </summary>
public sealed partial class WorldGenerator
{
	/// <summary>Number of generation passes reported by the wrapped <see cref="Generate(WorldMap, Action{string})"/> pipeline.</summary>
	private const int StageCount = 6;

	private const int TotalSteps = StageCount + 2;

	private WorldMap _map = null!;
	private Tile[,] Tiles = null!;
	private WorldRandom _random = null!;

	private int Width => _map.Width;
	private int Height => _map.Height;
	private int Seed => _map.Parameters.Seed;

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
		Generate(map, stage => Report(progress, stage, ++step));
		Report(progress, "Regions", ++step);
		new RegionPartitioner().Generate(map);
		Report(progress, "Naming", ++step);
		new WorldNaming().Assign(map);
		foreach (var tile in map.Tiles)
			tile.Tag = null;
		return map;
	}

	private static void Report(Action<WorldGenerationProgress>? progress, string stage, int step) =>
		progress?.Invoke(new WorldGenerationProgress(stage, step, TotalSteps));

	/// <summary>
	/// Runs the wrapped world generation passes on <paramref name="map"/>: climate maps, tile
	/// loading, rivers and river moisture, biomes, ocean water body, and map-tile classification.
	/// Regions and names are not generated; use the <see cref="Generate(WorldParameters, Action{WorldGenerationProgress})"/>
	/// overload for the complete pipeline.
	/// </summary>
	/// <param name="map">World map to populate.</param>
	/// <param name="reportStage">
	/// Optional callback invoked with the name of each pass before it runs (exactly
	/// <see cref="StageCount"/> calls).
	/// </param>
	private void Generate(WorldMap map, Action<string>? reportStage = null)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		_map = map;
		_map.Parameters.Validate();
		_random = new WorldRandom(_map.Parameters.Seed);

		Tiles = new Tile[Width, Height];
		for (var x = 0; x < Width; x++)
			for (var y = 0; y < Height; y++)
			{
				var tile = _map[x, y];
				Tiles[x, y] = tile;
				tile.Tag = new TileInfo(tile);
			}

		reportStage?.Invoke("Climate maps");
		Initialize();
		GetData();

		reportStage?.Invoke("Tiles");
		LoadTiles();
		UpdateNeighbors();

		reportStage?.Invoke("Rivers");
		GenerateRivers();
		BuildRiverGroups();
		DigRiverGroups();
		AdjustMoistureMap();
		SyncWrappedMoistureEdges();
		UpdateRiverTiles();

		reportStage?.Invoke("Biomes");
		GenerateBiomeMap();

		reportStage?.Invoke("Water bodies");
		GenerateWaterBody();

		reportStage?.Invoke("Map tiles");
		new MapTileClassifier().Classify(_map);
	}

	private static TileInfo Info(Tile tile) => (TileInfo)tile.Tag!;

	private Tile GetTop(Tile t) => Tiles[t.X, Mod(t.Y - 1, Height)];

	private Tile GetBottom(Tile t) => Tiles[t.X, Mod(t.Y + 1, Height)];

	private Tile GetLeft(Tile t) => Tiles[Mod(t.X - 1, Width), t.Y];

	private Tile GetRight(Tile t) => Tiles[Mod(t.X + 1, Width), t.Y];

	private static int Mod(int value, int modulus)
	{
		var result = value % modulus;
		return result < 0 ? result + modulus : result;
	}
}
