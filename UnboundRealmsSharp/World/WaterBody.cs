namespace UnboundRealmsSharp.World;

/// <summary>
/// One water body (ocean, lake, pond, river, waterfall, or ice): its surface height, sample
/// footprint bounds, optional name, and waterfall drop height. Tiles point back to the body
/// through <see cref="Tile.WaterBody"/>.
/// </summary>
public sealed class WaterBody
{
	/// <summary>Stable zero-based id/index within <see cref="WorldMap.WaterBodies"/>.</summary>
	public int Id { get; }

	public WaterBodyKind Kind { get; }

	/// <summary>Normalized water surface height in 0..1.</summary>
	public float SurfaceLevel { get; }

	/// <summary>Number of world tiles assigned to this body.</summary>
	public int SampleCount { get; }

	/// <summary>Inclusive minimum/maximum sample coordinates covered by the body.</summary>
	public int MinX { get; }
	public int MinY { get; }
	public int MaxX { get; }
	public int MaxY { get; }

	/// <summary>Height drop in meters for a waterfall body.</summary>
	public float WaterfallDropMeters { get; }

	/// <summary>Generated name for lakes and rivers; other kinds stay unnamed.</summary>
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
		int maxY,
		float waterfallDropMeters = 0f)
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
		if (!float.IsFinite(waterfallDropMeters) || waterfallDropMeters < 0f)
			throw new ArgumentOutOfRangeException(nameof(waterfallDropMeters), waterfallDropMeters, "Waterfall drop must be a non-negative finite value.");

		Id = id;
		Kind = kind;
		SurfaceLevel = surfaceLevel;
		SampleCount = sampleCount;
		MinX = minX;
		MinY = minY;
		MaxX = maxX;
		MaxY = maxY;
		WaterfallDropMeters = waterfallDropMeters;
	}

	/// <summary>Returns true when the tile belongs to this body (reference equality).</summary>
	public bool Contains(Tile tile)
	{
		if (tile is null)
			throw new ArgumentNullException(nameof(tile));

		return ReferenceEquals(tile.WaterBody, this);
	}
}
