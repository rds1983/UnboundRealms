namespace UnboundRealmsSharp.World;

/// <summary>
/// Complete mutable world state: row-major heightfield tiles, chunk views, water bodies (including
/// rivers), and regions. Generators populate it in-place and renderers query it.
/// </summary>
public sealed class WorldMap
{
	public const int SamplesPerChunk = 16;
	public const float DefaultRiverThreshold = 96f;

	internal static readonly (int Dx, int Dy)[] Directions =
	[
		(-1, -1), (0, -1), (1, -1),
		(-1, 0),           (1, 0),
		(-1, 1),  (0, 1),  (1, 1)
	];

	private readonly Tile[] _tiles;
	private readonly WorldChunk[] _chunks;
	private readonly List<WaterBody> _waterBodies = [];
	private readonly List<Region> _regions = [];

	public WorldParameters Parameters { get; }
	public int Width { get; }
	public int Height { get; }
	public int ChunksPerRow { get; }
	public int ChunksPerColumn { get; }
	public float SpacingMeters { get; }
	public float RiverThreshold { get; internal set; } = DefaultRiverThreshold;

	/// <summary>Row-major tile array (Width * Height).</summary>
	public IReadOnlyList<Tile> Tiles => _tiles;

	/// <summary>Chunk views partitioning the map into <see cref="SamplesPerChunk"/>-cell blocks.</summary>
	public IReadOnlyList<WorldChunk> Chunks => _chunks;

	/// <summary>All generated ocean, lake, pond, and river bodies in id order.</summary>
	public IReadOnlyList<WaterBody> WaterBodies => _waterBodies;

	/// <summary>Contiguous land regions in id order.</summary>
	public IReadOnlyList<Region> Regions => _regions;

	public int WaterBodyCount => _waterBodies.Count;
	public int ChunkCount => _chunks.Length;
	public int LakeCount
	{
		get
		{
			var count = 0;
			for (var i = 0; i < _waterBodies.Count; i++)
				if (_waterBodies[i].Kind == WaterBodyKind.Lake)
					count++;
			return count;
		}
	}
	public int PondCount
	{
		get
		{
			var count = 0;
			for (var i = 0; i < _waterBodies.Count; i++)
				if (_waterBodies[i].Kind == WaterBodyKind.Pond)
					count++;
			return count;
		}
	}
	public int RiverCount
	{
		get
		{
			var count = 0;
			for (var i = 0; i < _waterBodies.Count; i++)
				if (_waterBodies[i].Kind == WaterBodyKind.River)
					count++;
			return count;
		}
	}
	public int RegionCount => _regions.Count;

	public Tile this[int x, int y] => _tiles[y * Width + x];

	public WorldMap(WorldParameters parameters)
	{
		ValidateParameters(parameters);

		Parameters = parameters;
		var width = parameters.Size * SamplesPerChunk + 1;
		var height = width;
		Width = width;
		Height = height;
		SpacingMeters = parameters.WorldSizeMeters / (width - 1);

		_tiles = new Tile[width * height];
		for (var i = 0; i < _tiles.Length; i++)
		{
			_tiles[i] = new Tile
			{
				X = i % width,
				Y = i / width
			};
		}

		ChunksPerRow = ((width - 1) + SamplesPerChunk - 1) / SamplesPerChunk;
		ChunksPerColumn = ((height - 1) + SamplesPerChunk - 1) / SamplesPerChunk;
		_chunks = new WorldChunk[ChunksPerRow * ChunksPerColumn];

		for (var chunkY = 0; chunkY < ChunksPerColumn; chunkY++)
		{
			var originY = chunkY * SamplesPerChunk;
			var chunkHeight = Math.Min(SamplesPerChunk + 1, height - originY);

			for (var chunkX = 0; chunkX < ChunksPerRow; chunkX++)
			{
				var originX = chunkX * SamplesPerChunk;
				var chunkWidth = Math.Min(SamplesPerChunk + 1, width - originX);
				_chunks[chunkY * ChunksPerRow + chunkX] = new WorldChunk(
					this, chunkX, chunkY, originX, originY, chunkWidth, chunkHeight);
			}
		}
	}

	/// <summary>Returns true when the sample coordinate is inside the map bounds.</summary>
	public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

	public WorldChunk GetChunk(int chunkX, int chunkY)
	{
		if (chunkX < 0 || chunkX >= ChunksPerRow)
			throw new ArgumentOutOfRangeException(nameof(chunkX), chunkX, "Chunk X is out of range.");
		if (chunkY < 0 || chunkY >= ChunksPerColumn)
			throw new ArgumentOutOfRangeException(nameof(chunkY), chunkY, "Chunk Y is out of range.");

		return _chunks[chunkY * ChunksPerRow + chunkX];
	}

	public WorldChunk GetChunkAt(int x, int y)
	{
		if (!InBounds(x, y))
			throw new ArgumentOutOfRangeException(nameof(x), x, $"Sample ({x}, {y}) is out of bounds.");

		var chunkX = Math.Min(x / SamplesPerChunk, ChunksPerRow - 1);
		var chunkY = Math.Min(y / SamplesPerChunk, ChunksPerColumn - 1);
		return GetChunk(chunkX, chunkY);
	}

	public int Count(MapTileType type)
	{
		var count = 0;
		foreach (var tile in _tiles)
			if (tile.MapTile == type)
				count++;
		return count;
	}

	/// <summary>Returns the water body with the given id, or throws when the id is out of range.</summary>
	public WaterBody GetWaterBody(int id)
	{
		if (id < 0 || id >= _waterBodies.Count)
			throw new ArgumentOutOfRangeException(nameof(id), id, "Water body id is out of range.");

		return _waterBodies[id];
	}

	/// <summary>Returns the region with the given id, or throws when the id is out of range.</summary>
	public Region GetRegion(int regionId)
	{
		if (regionId < 0 || regionId >= _regions.Count)
			throw new ArgumentOutOfRangeException(nameof(regionId), regionId, "Region id is out of range.");

		return _regions[regionId];
	}

	public string? GetRiverNameAt(int x, int y)
	{
		var body = this[x, y].WaterBody;
		return body is { Kind: WaterBodyKind.River, HasName: true } ? body.Name : null;
	}

	internal WaterBody AddWaterBody(
		WaterBodyKind kind,
		float surfaceLevel,
		int sampleCount,
		int minX,
		int minY,
		int maxX,
		int maxY,
		float waterfallDropMeters = 0f)
	{
		var body = new WaterBody(
			_waterBodies.Count,
			kind,
			surfaceLevel,
			sampleCount,
			minX,
			minY,
			maxX,
			maxY,
			waterfallDropMeters);
		_waterBodies.Add(body);
		return body;
	}

	internal void RemoveWaterBodiesOfKind(WaterBodyKind kind)
	{
		for (var i = _waterBodies.Count - 1; i >= 0; i--)
			if (_waterBodies[i].Kind == kind)
				_waterBodies.RemoveAt(i);
	}

	internal void ResetWaterBodies()
	{
		_waterBodies.Clear();
	}

	internal Region AddRegion(int size)
	{
		if (size < 1)
			throw new ArgumentOutOfRangeException(nameof(size), size, "Region size must be at least 1.");

		var region = new Region(_regions.Count, size);
		_regions.Add(region);
		return region;
	}

	internal void ResetRegions()
	{
		_regions.Clear();
	}

	internal void ResetNames()
	{
		for (var i = 0; i < _waterBodies.Count; i++)
			_waterBodies[i].Name = string.Empty;
	}

	private static WorldParameters ValidateParameters(WorldParameters parameters)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));

		parameters.Validate();
		return parameters;
	}
}
