namespace UnboundRealmsSharp.World;

/// <summary>User-facing seed and shape settings used to generate a deterministic world.</summary>
public sealed class WorldParameters
{
	public const int MinSize = 1;
	public const int MaxSize = 256;
	public const float ChunkSizeMeters = 64f;

	public int Seed { get; set; } = 1;

	/// <summary>Chunks per side; <see cref="WorldSizeMeters"/> = Size * 64 m (default 64 → 4 km).</summary>
	public int Size { get; set; } = 64;

	/// <summary>Vertical relief in meters; normalized heights 0..1 are multiplied by this.</summary>
	public float Elevation { get; set; } = 120f;

	/// <summary>Normalized 0..1 threshold below which terrain becomes ocean water.</summary>
	public float WaterLevel { get; set; } = 0.35f;

	/// <summary>Full world edge length in meters.</summary>
	public float WorldSizeMeters => Size * ChunkSizeMeters;

	/// <summary>Validates size, elevation, and water level ranges.</summary>
	public void Validate()
	{
		if (Size < MinSize || Size > MaxSize)
			throw new ArgumentOutOfRangeException(nameof(Size), Size, $"Size must be in the range {MinSize}..{MaxSize}.");

		if (!float.IsFinite(Elevation) || Elevation <= 0f)
			throw new ArgumentOutOfRangeException(nameof(Elevation), Elevation, "Elevation must be a finite, positive number.");

		if (!float.IsFinite(WaterLevel) || WaterLevel < 0f || WaterLevel > 1f)
			throw new ArgumentOutOfRangeException(nameof(WaterLevel), WaterLevel, "Water level must be in the range 0..1.");
	}
}
