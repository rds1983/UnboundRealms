namespace UnboundRealmsSharp.World;

/// <summary>
/// Complete mutable world state: row-major heightfield tiles, chunk views, water bodies, regions,
/// and river names. Generators populate it in-place and renderers query it.
/// </summary>
public sealed class WorldMap
{
	public const int SamplesPerChunk = 16;
	internal const float DiagonalDistance = 1.41421356f;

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
	private readonly Dictionary<int, string> _riverNames = [];

	public WorldParameters Parameters { get; }
	public int Width { get; }
	public int Height { get; }
	public int ChunksPerRow { get; }
	public int ChunksPerColumn { get; }
	public float SpacingMeters { get; }
	public float RiverThreshold { get; internal set; } = RiverNetworkGenerator.DefaultRiverThreshold;

	/// <summary>Row-major tile array (Width * Height).</summary>
	public IReadOnlyList<Tile> Tiles => _tiles;

	/// <summary>Chunk views partitioning the map into <see cref="SamplesPerChunk"/>-cell blocks.</summary>
	public IReadOnlyList<WorldChunk> Chunks => _chunks;

	/// <summary>All generated lake, pond, and ocean bodies in id order.</summary>
	public IReadOnlyList<WaterBody> WaterBodies => _waterBodies;

	/// <summary>Contiguous land regions in id order.</summary>
	public IReadOnlyList<Region> Regions => _regions;

	public int WaterBodyCount => _waterBodies.Count;
	public int ChunkCount => _chunks.Length;
	public IReadOnlyDictionary<int, string> RiverNames => _riverNames;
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
	public int RegionCount => _regions.Count;
	public int RiverCount => _riverNames.Count;

	public Tile this[int x, int y] => _tiles[y * Width + x];

	public WorldMap(WorldParameters parameters)
		: this(ValidateParameters(parameters), parameters.Size * SamplesPerChunk + 1, parameters.Size * SamplesPerChunk + 1)
	{
	}

	public WorldMap(WorldParameters parameters, int width, int height)
	{
		ValidateParameters(parameters);

		if (width < 2)
			throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be at least 2.");
		if (height < 2)
			throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be at least 2.");

		Parameters = parameters;
		Width = width;
		Height = height;
		SpacingMeters = parameters.WorldSizeMeters / (width - 1);

		_tiles = new Tile[width * height];
		for (var i = 0; i < _tiles.Length; i++)
			_tiles[i] = new Tile();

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

	/// <summary>Returns the downhill neighbor encoded by <see cref="Tile.RiverDirection"/>, if any.</summary>
	public bool TryGetDownhill(int x, int y, out int neighborX, out int neighborY)
	{
		var direction = this[x, y].RiverDirection;
		if (direction < 0 || direction >= Directions.Length)
		{
			neighborX = x;
			neighborY = y;
			return false;
		}

		var (dx, dy) = Directions[direction];
		neighborX = x + dx;
		neighborY = y + dy;
		return InBounds(neighborX, neighborY);
	}

	public float GetRiverStrength(int x, int y)
	{
		var tile = this[x, y];
		if (!tile.IsRiver)
			return 0f;

		return Math.Clamp(tile.RiverFlow / (RiverThreshold * 8f), 0f, 1f);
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

	public bool HasRiverName(int riverId) => _riverNames.ContainsKey(riverId);

	public string GetRiverName(int riverId)
	{
		if (!_riverNames.TryGetValue(riverId, out var name))
			throw new ArgumentOutOfRangeException(nameof(riverId), riverId, "River id is not present.");

		return name;
	}

	public string? GetRiverNameAt(int x, int y)
	{
		var riverId = this[x, y].RiverId;
		return riverId >= 0 ? GetRiverName(riverId) : null;
	}

	internal WaterBody AddWaterBody(
		WaterBodyKind kind,
		float surfaceLevel,
		int sampleCount,
		int minX,
		int minY,
		int maxX,
		int maxY)
	{
		var body = new WaterBody(
			_waterBodies.Count,
			kind,
			surfaceLevel,
			sampleCount,
			minX,
			minY,
			maxX,
			maxY);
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
		_riverNames.Clear();
	}

	internal void SetRiverName(int riverId, string name)
	{
		if (riverId < 0)
			throw new ArgumentOutOfRangeException(nameof(riverId), riverId, "River id must be non-negative.");
		if (string.IsNullOrWhiteSpace(name))
			throw new ArgumentException("River name must be non-empty.", nameof(name));

		_riverNames[riverId] = name;
	}

	private static WorldParameters ValidateParameters(WorldParameters parameters)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));

		parameters.Validate();
		return parameters;
	}
}
