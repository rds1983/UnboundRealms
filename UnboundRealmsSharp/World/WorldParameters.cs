namespace UnboundRealmsSharp.World;

public sealed class BiomeWeights
{
    public float Forest { get; set; } = 1f;
    public float Snow { get; set; } = 1f;
    public float Tundra { get; set; } = 1f;
    public float Desert { get; set; } = 1f;
    public float Ocean { get; set; } = 1f;
    public float Ice { get; set; } = 1f;

    public float Total => Forest + Snow + Tundra + Desert + Ocean + Ice;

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

public sealed class WorldParameters
{
    public const int MinSize = 1;
    public const int MaxSize = 256;
    public const float ChunkSizeMeters = 64f;

    public int Seed { get; set; } = 1;
    public int Size { get; set; } = 16;
    public float Elevation { get; set; } = 120f;
    public float WaterLevel { get; set; } = 0.35f;
    public BiomeWeights BiomeWeights { get; set; } = new();

    public float WorldSizeMeters => Size * ChunkSizeMeters;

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
