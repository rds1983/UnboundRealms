namespace UnboundRealmsSharp.World;

public sealed class WaterBody
{
	public int Id { get; }
	public WaterBodyKind Kind { get; }
	public float SurfaceLevel { get; }
	public int SampleCount { get; }
	public int MinX { get; }
	public int MinY { get; }
	public int MaxX { get; }
	public int MaxY { get; }

	internal string Name { get; set; } = string.Empty;

	public bool HasName => !string.IsNullOrWhiteSpace(Name);

	internal WaterBody(
		int id,
		WaterBodyKind kind,
		float surfaceLevel,
		int sampleCount,
		int minX,
		int minY,
		int maxX,
		int maxY)
	{
		if (id < 0)
			throw new ArgumentOutOfRangeException(nameof(id), id, "Water body id must be non-negative.");
		if (!Enum.IsDefined(kind))
			throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown water body kind.");
		if (!float.IsFinite(surfaceLevel) || surfaceLevel < 0f || surfaceLevel > 1f)
			throw new ArgumentOutOfRangeException(nameof(surfaceLevel), surfaceLevel, "Water surface level must be in the range 0..1.");
		if (sampleCount < 1)
			throw new ArgumentOutOfRangeException(nameof(sampleCount), sampleCount, "Water body sample count must be at least 1.");
		if (minX > maxX)
			throw new ArgumentOutOfRangeException(nameof(minX), minX, "Minimum X must not exceed maximum X.");
		if (minY > maxY)
			throw new ArgumentOutOfRangeException(nameof(minY), minY, "Minimum Y must not exceed maximum Y.");

		Id = id;
		Kind = kind;
		SurfaceLevel = surfaceLevel;
		SampleCount = sampleCount;
		MinX = minX;
		MinY = minY;
		MaxX = maxX;
		MaxY = maxY;
	}

	public bool Contains(Tile tile)
	{
		if (tile is null)
			throw new ArgumentNullException(nameof(tile));

		return ReferenceEquals(tile.WaterBody, this);
	}
}
