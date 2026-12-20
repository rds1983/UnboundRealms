using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UnboundRealmsSharp.World;

/// <summary>
/// Persists complete <see cref="WorldMap"/> snapshots as JSON files under
/// <c>{ApplicationFolder}/Worlds/{WorldName}.json</c>. Tile rows are packed into a compact
/// gzip-compressed binary blob (base64-encoded by JSON) so large 4 km+ worlds save and load
/// without huge per-tile JSON object overhead.
/// </summary>
public sealed class WorldStorage
{
	public const string WorldsFolderName = "Worlds";
	public const string FileExtension = ".json";
	public const int MaxNameLength = 100;

	private const int CurrentVersion = 1;
	private const byte FlagIsRiver = 1;
	private const byte FlagIsWaterfall = 2;
	private const byte FlagIsIce = 4;

	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		ReadCommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true,
		Converters = { new JsonStringEnumConverter() }
	};

	/// <summary>Full path to the folder containing saved world JSON files.</summary>
	public string WorldsDirectory { get; }

	/// <summary>
	/// Creates a storage rooted at <c>{applicationFolder}/Worlds</c>.
	/// </summary>
	/// <param name="applicationFolder">Application base folder; defaults to <see cref="AppContext.BaseDirectory"/>.</param>
	public WorldStorage(string? applicationFolder = null)
	{
		var root = applicationFolder ?? AppContext.BaseDirectory;
		WorldsDirectory = Path.Combine(root, WorldsFolderName);
	}

	/// <summary>
	/// Validates and trims a user-entered world name for use as a file name.
	/// </summary>
	/// <exception cref="ArgumentException">The name is empty, too long, or not a safe file name.</exception>
	public string ValidateWorldName(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
			throw new ArgumentException("World name cannot be empty.");

		var trimmed = name.Trim();
		if (trimmed.Length > MaxNameLength)
			throw new ArgumentException($"World name cannot be longer than {MaxNameLength} characters.");
		if (trimmed is "." or ".." || trimmed.EndsWith('.'))
			throw new ArgumentException("World name is not a valid file name.");
		if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
			trimmed.IndexOf(Path.DirectorySeparatorChar) >= 0 ||
			trimmed.IndexOf(Path.AltDirectorySeparatorChar) >= 0 ||
			trimmed != Path.GetFileName(trimmed))
		{
			throw new ArgumentException("World name contains invalid file name characters.");
		}

		return trimmed;
	}

	/// <summary>
	/// Validates a name for a new world and rejects duplicates using a case-insensitive comparison.
	/// </summary>
	/// <exception cref="ArgumentException">The name is invalid or already exists.</exception>
	public string ValidateNewWorldName(string? name)
	{
		var trimmed = ValidateWorldName(name);
		if (Exists(trimmed))
			throw new ArgumentException($"A world named \"{trimmed}\" already exists.");

		return trimmed;
	}

	/// <summary>Returns true when a saved world with the given name exists (case-insensitive).</summary>
	public bool Exists(string name)
	{
		var trimmed = ValidateWorldName(name);
		var worlds = ListWorlds();
		for (var i = 0; i < worlds.Count; i++)
			if (string.Equals(worlds[i], trimmed, StringComparison.OrdinalIgnoreCase))
				return true;

		return false;
	}

	/// <summary>Lists saved world names (file names without extension), sorted alphabetically.</summary>
	public IReadOnlyList<string> ListWorlds()
	{
		if (!Directory.Exists(WorldsDirectory))
			return Array.Empty<string>();

		var names = new List<string>();
		foreach (var path in Directory.EnumerateFiles(WorldsDirectory, "*" + FileExtension))
		{
			var name = Path.GetFileNameWithoutExtension(path);
			if (!string.IsNullOrWhiteSpace(name))
				names.Add(name);
		}

		names.Sort(StringComparer.OrdinalIgnoreCase);
		return names;
	}

	/// <summary>Returns the full JSON path for a validated world name.</summary>
	public string GetWorldPath(string name)
	{
		var trimmed = ValidateWorldName(name);
		return Path.Combine(WorldsDirectory, trimmed + FileExtension);
	}

	/// <summary>
	/// Saves the complete world snapshot as <c>{WorldName}.json</c>. Existing worlds are never overwritten.
	/// </summary>
	/// <exception cref="IOException">A world with the same name already exists or the file cannot be written.</exception>
	public void Save(string name, WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		map.Parameters.Validate();
		var trimmed = ValidateWorldName(name);
		if (Exists(trimmed))
			throw new IOException($"A world named \"{trimmed}\" already exists.");

		var definition = ToFile(trimmed, map);
		Directory.CreateDirectory(WorldsDirectory);
		var path = Path.Combine(WorldsDirectory, trimmed + FileExtension);
		var tempPath = path + ".tmp-" + Guid.NewGuid().ToString("N");

		try
		{
			using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				JsonSerializer.Serialize(stream, definition, JsonOptions);
			File.Move(tempPath, path, overwrite: false);
		}
		finally
		{
			if (File.Exists(tempPath))
				File.Delete(tempPath);
		}
	}

	/// <summary>
	/// Loads a saved world snapshot without regenerating it.
	/// </summary>
	/// <param name="name">Saved world name (file name without extension).</param>
	/// <param name="progress">Optional status callback invoked with human-readable load stages.</param>
	/// <exception cref="FileNotFoundException">The world does not exist.</exception>
	/// <exception cref="InvalidDataException">The file is corrupt, truncated, or uses an unsupported version.</exception>
	public WorldMap Load(string name, Action<string>? progress = null)
	{
		var trimmed = ValidateWorldName(name);
		var path = Path.Combine(WorldsDirectory, trimmed + FileExtension);
		if (!File.Exists(path))
			throw new FileNotFoundException($"World \"{trimmed}\" was not found.", path);

		progress?.Invoke("Reading world file...");
		WorldFile? definition;
		try
		{
			using var stream = File.OpenRead(path);
			definition = JsonSerializer.Deserialize<WorldFile>(stream, JsonOptions);
		}
		catch (JsonException ex)
		{
			throw new InvalidDataException($"World \"{trimmed}\" contains invalid JSON: {ex.Message}", ex);
		}

		if (definition is null)
			throw new InvalidDataException($"World \"{trimmed}\" is empty or invalid.");
		if (definition.Version != CurrentVersion)
			throw new InvalidDataException($"World \"{trimmed}\" uses unsupported format version {definition.Version}.");
		if (definition.Parameters is null)
			throw new InvalidDataException($"World \"{trimmed}\" is missing parameters.");

		WorldMap map;
		try
		{
			map = new WorldMap(definition.Parameters.ToParameters(), definition.Width, definition.Height);
		}
		catch (ArgumentException ex)
		{
			throw new InvalidDataException($"World \"{trimmed}\" has invalid dimensions or parameters: {ex.Message}", ex);
		}

		if (!float.IsFinite(definition.RiverThreshold) || definition.RiverThreshold <= 0f)
			throw new InvalidDataException($"World \"{trimmed}\" has an invalid river threshold.");
		map.RiverThreshold = definition.RiverThreshold;

		try
		{
			progress?.Invoke("Restoring water bodies...");
			RestoreWaterBodies(map, definition.WaterBodies, trimmed);

			progress?.Invoke("Restoring regions...");
			RestoreRegions(map, definition.Regions, trimmed);

			progress?.Invoke("Restoring names...");
			RestoreRiverNames(map, definition.RiverNames, trimmed);

			progress?.Invoke("Restoring terrain...");
			RestoreTiles(map, definition.TileData, trimmed);
		}
		catch (InvalidDataException)
		{
			throw;
		}
		catch (Exception ex) when (ex is ArgumentException or IOException or OverflowException or InvalidOperationException)
		{
			throw new InvalidDataException($"World \"{trimmed}\" is corrupt: {ex.Message}", ex);
		}

		return map;
	}

	/// <summary>Deletes a saved world JSON file.</summary>
	/// <exception cref="FileNotFoundException">The world does not exist.</exception>
	public void Delete(string name)
	{
		var trimmed = ValidateWorldName(name);
		var path = Path.Combine(WorldsDirectory, trimmed + FileExtension);
		if (!File.Exists(path))
			throw new FileNotFoundException($"World \"{trimmed}\" was not found.", path);

		File.Delete(path);
	}

	private static WorldFile ToFile(string name, WorldMap map)
	{
		var definition = new WorldFile
		{
			Version = CurrentVersion,
			Name = name,
			Parameters = SavedParameters.From(map.Parameters),
			Width = map.Width,
			Height = map.Height,
			RiverThreshold = map.RiverThreshold,
			TileData = CompressTiles(map)
		};

		for (var i = 0; i < map.WaterBodyCount; i++)
		{
			var body = map.WaterBodies[i];
			definition.WaterBodies.Add(new SavedWaterBody
			{
				Id = body.Id,
				Kind = body.Kind,
				SurfaceLevel = body.SurfaceLevel,
				SampleCount = body.SampleCount,
				MinX = body.MinX,
				MinY = body.MinY,
				MaxX = body.MaxX,
				MaxY = body.MaxY,
				Name = body.Name
			});
		}

		for (var i = 0; i < map.RegionCount; i++)
		{
			var region = map.Regions[i];
			definition.Regions.Add(new SavedRegion
			{
				Id = region.Id,
				Size = region.Size,
				Name = region.Name,
				Theme = region.Theme
			});
		}

		var riverIds = new List<int>(map.RiverNames.Keys);
		riverIds.Sort();
		for (var i = 0; i < riverIds.Count; i++)
		{
			var riverId = riverIds[i];
			definition.RiverNames.Add(new SavedRiverName { Id = riverId, Name = map.RiverNames[riverId] });
		}

		return definition;
	}

	/// <summary>Packs every tile into a gzip-compressed binary record stream.</summary>
	private static byte[] CompressTiles(WorldMap map)
	{
		using var compressed = new MemoryStream();
		using (var gzip = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
		using (var writer = new BinaryWriter(gzip, Encoding.UTF8, leaveOpen: true))
		{
			for (var i = 0; i < map.Tiles.Count; i++)
			{
				var tile = map.Tiles[i];
				writer.Write(tile.Height);
				writer.Write(tile.Slope);
				writer.Write(tile.RiverFlow);
				writer.Write(tile.WaterfallDropMeters);
				writer.Write(tile.RiverId);
				writer.Write(tile.WaterBody?.Id ?? -1);
				writer.Write(tile.Region?.Id ?? -1);
				writer.Write((byte)tile.Biome);
				writer.Write((byte)tile.MapTile);
				writer.Write(tile.RiverDirection);
				var flags = (byte)(
					(tile.IsRiver ? FlagIsRiver : 0) |
					(tile.IsWaterfall ? FlagIsWaterfall : 0) |
					(tile.IsIce ? FlagIsIce : 0));
				writer.Write(flags);
			}
		}

		return compressed.ToArray();
	}

	private static void RestoreWaterBodies(WorldMap map, List<SavedWaterBody>? savedBodies, string worldName)
	{
		if (savedBodies is null)
			throw new InvalidDataException($"World \"{worldName}\" is missing water body data.");

		for (var i = 0; i < savedBodies.Count; i++)
		{
			var saved = savedBodies[i] ?? throw new InvalidDataException($"World \"{worldName}\" contains a null water body.");
			if (saved.Id != i)
				throw new InvalidDataException($"World \"{worldName}\" has non-sequential water body id {saved.Id} at index {i}.");

			var body = map.AddWaterBody(
				saved.Kind,
				saved.SurfaceLevel,
				saved.SampleCount,
				saved.MinX,
				saved.MinY,
				saved.MaxX,
				saved.MaxY);
			body.Name = saved.Name ?? string.Empty;
		}
	}

	private static void RestoreRegions(WorldMap map, List<SavedRegion>? savedRegions, string worldName)
	{
		if (savedRegions is null)
			throw new InvalidDataException($"World \"{worldName}\" is missing region data.");

		for (var i = 0; i < savedRegions.Count; i++)
		{
			var saved = savedRegions[i] ?? throw new InvalidDataException($"World \"{worldName}\" contains a null region.");
			if (saved.Id != i)
				throw new InvalidDataException($"World \"{worldName}\" has non-sequential region id {saved.Id} at index {i}.");

			var region = map.AddRegion(saved.Size);
			region.Name = saved.Name ?? string.Empty;
			region.Theme = saved.Theme;
		}
	}

	private static void RestoreRiverNames(WorldMap map, List<SavedRiverName>? savedNames, string worldName)
	{
		if (savedNames is null)
			throw new InvalidDataException($"World \"{worldName}\" is missing river name data.");

		for (var i = 0; i < savedNames.Count; i++)
		{
			var saved = savedNames[i] ?? throw new InvalidDataException($"World \"{worldName}\" contains a null river name.");
			map.SetRiverName(saved.Id, saved.Name ?? string.Empty);
		}
	}

	/// <summary>Unpacks tile records and reconnects tile references to water bodies and regions.</summary>
	private static void RestoreTiles(WorldMap map, byte[]? tileData, string worldName)
	{
		if (tileData is null || tileData.Length == 0)
			throw new InvalidDataException($"World \"{worldName}\" is missing tile data.");

		var expectedTiles = map.Width * map.Height;
		using var compressed = new MemoryStream(tileData);
		using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
		using var reader = new BinaryReader(gzip, Encoding.UTF8);

		for (var i = 0; i < expectedTiles; i++)
		{
			var tile = map.Tiles[i];
			tile.Height = reader.ReadSingle();
			tile.Slope = reader.ReadSingle();
			tile.RiverFlow = reader.ReadSingle();
			tile.WaterfallDropMeters = reader.ReadSingle();
			tile.RiverId = reader.ReadInt32();
			var waterBodyId = reader.ReadInt32();
			var regionId = reader.ReadInt32();
			var biomeValue = reader.ReadByte();
			var mapTileValue = reader.ReadByte();
			var riverDirection = reader.ReadSByte();
			var flags = reader.ReadByte();

			var biome = (BiomeType)biomeValue;
			if (!Enum.IsDefined(biome))
				throw new InvalidDataException($"World \"{worldName}\" has an invalid biome value {biomeValue} at tile {i}.");
			var mapTile = (MapTileType)mapTileValue;
			if (!Enum.IsDefined(mapTile))
				throw new InvalidDataException($"World \"{worldName}\" has an invalid map tile value {mapTileValue} at tile {i}.");
			if (riverDirection < -1 || riverDirection >= WorldMap.Directions.Length)
				throw new InvalidDataException($"World \"{worldName}\" has an invalid river direction {riverDirection} at tile {i}.");
			if ((flags & ~(FlagIsRiver | FlagIsWaterfall | FlagIsIce)) != 0)
				throw new InvalidDataException($"World \"{worldName}\" has invalid tile flags at tile {i}.");

			tile.Biome = biome;
			tile.MapTile = mapTile;
			tile.RiverDirection = riverDirection;
			tile.IsRiver = (flags & FlagIsRiver) != 0;
			tile.IsWaterfall = (flags & FlagIsWaterfall) != 0;
			tile.IsIce = (flags & FlagIsIce) != 0;
			tile.WaterBody = waterBodyId >= 0 ? map.GetWaterBody(waterBodyId) : null;
			tile.Region = regionId >= 0 ? map.GetRegion(regionId) : null;
		}
	}

	private sealed class WorldFile
	{
		public int Version { get; set; }
		public string Name { get; set; } = string.Empty;
		public SavedParameters? Parameters { get; set; }
		public int Width { get; set; }
		public int Height { get; set; }
		public float RiverThreshold { get; set; }
		public List<SavedWaterBody> WaterBodies { get; set; } = [];
		public List<SavedRegion> Regions { get; set; } = [];
		public List<SavedRiverName> RiverNames { get; set; } = [];
		public byte[]? TileData { get; set; }
	}

	private sealed class SavedParameters
	{
		public int Seed { get; set; }
		public int Size { get; set; }
		public float Elevation { get; set; }
		public float WaterLevel { get; set; }
		public SavedBiomeWeights BiomeWeights { get; set; } = new();

		public static SavedParameters From(WorldParameters parameters)
		{
			var weights = parameters.BiomeWeights;
			return new SavedParameters
			{
				Seed = parameters.Seed,
				Size = parameters.Size,
				Elevation = parameters.Elevation,
				WaterLevel = parameters.WaterLevel,
				BiomeWeights = new SavedBiomeWeights
				{
					Forest = weights.Forest,
					Snow = weights.Snow,
					Tundra = weights.Tundra,
					Desert = weights.Desert,
					Ocean = weights.Ocean,
					Ice = weights.Ice
				}
			};
		}

		public WorldParameters ToParameters()
		{
			if (BiomeWeights is null)
				throw new ArgumentException("Biome weights are missing.");

			return new WorldParameters
			{
				Seed = Seed,
				Size = Size,
				Elevation = Elevation,
				WaterLevel = WaterLevel,
				BiomeWeights = new BiomeWeights
				{
					Forest = BiomeWeights.Forest,
					Snow = BiomeWeights.Snow,
					Tundra = BiomeWeights.Tundra,
					Desert = BiomeWeights.Desert,
					Ocean = BiomeWeights.Ocean,
					Ice = BiomeWeights.Ice
				}
			};
		}
	}

	private sealed class SavedBiomeWeights
	{
		public float Forest { get; set; }
		public float Snow { get; set; }
		public float Tundra { get; set; }
		public float Desert { get; set; }
		public float Ocean { get; set; }
		public float Ice { get; set; }
	}

	private sealed class SavedWaterBody
	{
		public int Id { get; set; }
		public WaterBodyKind Kind { get; set; }
		public float SurfaceLevel { get; set; }
		public int SampleCount { get; set; }
		public int MinX { get; set; }
		public int MinY { get; set; }
		public int MaxX { get; set; }
		public int MaxY { get; set; }
		public string Name { get; set; } = string.Empty;
	}

	private sealed class SavedRegion
	{
		public int Id { get; set; }
		public int Size { get; set; }
		public string Name { get; set; } = string.Empty;
		public RegionTheme Theme { get; set; }
	}

	private sealed class SavedRiverName
	{
		public int Id { get; set; }
		public string Name { get; set; } = string.Empty;
	}
}
