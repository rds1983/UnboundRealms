namespace UnboundRealmsSharp.World;

/// <summary>Per-biome weights scaling climate thresholds during classification.</summary>
public sealed class BiomeWeights
{
	public float Forest { get; set; } = 1f;
	public float Snow { get; set; } = 1f;
	public float Tundra { get; set; } = 1f;
	public float Desert { get; set; } = 1f;
	public float Ocean { get; set; } = 1f;
	public float Ice { get; set; } = 1f;

	public float Total => Forest + Snow + Tundra + Desert + Ocean + Ice;

	/// <summary>Validates that every biome weight is finite and non-negative and at least one is positive.</summary>
	public void Validate()
	{
		ValidateWeight(Forest, nameof(Forest));
		ValidateWeight(Snow, nameof(Snow));
		ValidateWeight(Tundra, nameof(Tundra));
		ValidateWeight(Desert, nameof(Desert));
		ValidateWeight(Ocean, nameof(Ocean));
		ValidateWeight(Ice, nameof(Ice));

		if (Total <= 0f)
			throw new ArgumentException("At least one biome weight must be greater than zero.");
	}

	private static void ValidateWeight(float value, string name)
	{
		if (!float.IsFinite(value) || value < 0f)
			throw new ArgumentOutOfRangeException(name, value, $"{name} weight must be a finite, non-negative number.");
	}
}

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

	public BiomeWeights BiomeWeights { get; set; } = new();

	/// <summary>Full world edge length in meters.</summary>
	public float WorldSizeMeters => Size * ChunkSizeMeters;

	/// <summary>Validates size, elevation, water level, and biome weight ranges.</summary>
	public void Validate()
	{
		if (Size < MinSize || Size > MaxSize)
			throw new ArgumentOutOfRangeException(nameof(Size), Size, $"Size must be in the range {MinSize}..{MaxSize}.");

		if (!float.IsFinite(Elevation) || Elevation <= 0f)
			throw new ArgumentOutOfRangeException(nameof(Elevation), Elevation, "Elevation must be a finite, positive number.");

		if (!float.IsFinite(WaterLevel) || WaterLevel < 0f || WaterLevel > 1f)
			throw new ArgumentOutOfRangeException(nameof(WaterLevel), WaterLevel, "Water level must be in the range 0..1.");

		if (BiomeWeights is null)
			throw new ArgumentException("Biome weights must be set.");

		BiomeWeights.Validate();
	}
}
