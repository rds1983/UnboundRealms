namespace UnboundRealmsSharp.World;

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
	private readonly List<int> _lakeSizes = [];
	private readonly List<float> _lakeSurfaces = [];
	private readonly List<int> _regionSizes = [];
	private readonly Dictionary<int, string> _lakeNames = [];
	private readonly Dictionary<int, string> _riverNames = [];
	private readonly Dictionary<int, string> _regionNames = [];

	public WorldParameters Parameters { get; }
	public int Width { get; }
	public int Height { get; }
	public float SpacingMeters { get; }
	public float RiverThreshold { get; internal set; } = RiverNetworkGenerator.DefaultRiverThreshold;

	public IReadOnlyList<Tile> Tiles => _tiles;
	public IReadOnlyDictionary<int, string> LakeNames => _lakeNames;
	public IReadOnlyDictionary<int, string> RiverNames => _riverNames;
	public IReadOnlyDictionary<int, string> RegionNames => _regionNames;
	public int LakeCount => _lakeSizes.Count;
	public int RegionCount => _regionSizes.Count;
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
	}

	public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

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

	public int GetLakeSize(int lakeId)
	{
		if (lakeId < 0 || lakeId >= _lakeSizes.Count)
			throw new ArgumentOutOfRangeException(nameof(lakeId), lakeId, "Lake id is out of range.");

		return _lakeSizes[lakeId];
	}

	public float GetLakeSurface(int lakeId)
	{
		if (lakeId < 0 || lakeId >= _lakeSurfaces.Count)
			throw new ArgumentOutOfRangeException(nameof(lakeId), lakeId, "Lake id is out of range.");

		return _lakeSurfaces[lakeId];
	}

	public int GetRegionSize(int regionId)
	{
		if (regionId < 0 || regionId >= _regionSizes.Count)
			throw new ArgumentOutOfRangeException(nameof(regionId), regionId, "Region id is out of range.");

		return _regionSizes[regionId];
	}

	public bool HasLakeName(int lakeId) => _lakeNames.ContainsKey(lakeId);

	public string GetLakeName(int lakeId)
	{
		if (!_lakeNames.TryGetValue(lakeId, out var name))
			throw new ArgumentOutOfRangeException(nameof(lakeId), lakeId, "Lake id is not present.");

		return name;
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

	public bool HasRegionName(int regionId) => _regionNames.ContainsKey(regionId);

	public string GetRegionName(int regionId)
	{
		if (!_regionNames.TryGetValue(regionId, out var name))
			throw new ArgumentOutOfRangeException(nameof(regionId), regionId, "Region id is not present.");

		return name;
	}

	public string? GetRegionNameAt(int x, int y)
	{
		var regionId = this[x, y].RegionId;
		return regionId >= 0 ? GetRegionName(regionId) : null;
	}

	internal int AddLake(int size, float surface)
	{
		if (size < 1)
			throw new ArgumentOutOfRangeException(nameof(size), size, "Lake size must be at least 1.");
		if (!float.IsFinite(surface))
			throw new ArgumentOutOfRangeException(nameof(surface), surface, "Lake surface must be finite.");

		var lakeId = _lakeSizes.Count;
		_lakeSizes.Add(size);
		_lakeSurfaces.Add(surface);
		return lakeId;
	}

	internal void ResetLakes()
	{
		_lakeSizes.Clear();
		_lakeSurfaces.Clear();
	}

	internal int AddRegion(int size)
	{
		if (size < 1)
			throw new ArgumentOutOfRangeException(nameof(size), size, "Region size must be at least 1.");

		var regionId = _regionSizes.Count;
		_regionSizes.Add(size);
		return regionId;
	}

	internal void ResetRegions()
	{
		_regionSizes.Clear();
	}

	internal void ResetNames()
	{
		_lakeNames.Clear();
		_riverNames.Clear();
		_regionNames.Clear();
	}

	internal void SetRegionName(int regionId, string name)
	{
		if (regionId < 0 || regionId >= _regionSizes.Count)
			throw new ArgumentOutOfRangeException(nameof(regionId), regionId, "Region id is out of range.");
		if (string.IsNullOrWhiteSpace(name))
			throw new ArgumentException("Region name must be non-empty.", nameof(name));

		_regionNames[regionId] = name;
	}

	internal void SetLakeName(int lakeId, string name)
	{
		if (lakeId < 0)
			throw new ArgumentOutOfRangeException(nameof(lakeId), lakeId, "Lake id must be non-negative.");
		if (string.IsNullOrWhiteSpace(name))
			throw new ArgumentException("Lake name must be non-empty.", nameof(name));

		_lakeNames[lakeId] = name;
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
