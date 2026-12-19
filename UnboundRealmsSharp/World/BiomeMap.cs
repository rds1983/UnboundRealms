namespace UnboundRealmsSharp.World;

public sealed class BiomeMap
{
    private readonly BiomeType[] _biomes;

    public int Width { get; }
    public int Height { get; }

    public BiomeMap(int width, int height, BiomeType[] biomes)
    {
        if (width < 1)
            throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be at least 1.");
        if (height < 1)
            throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be at least 1.");
        if (biomes is null)
            throw new ArgumentNullException(nameof(biomes));
        if (biomes.Length != width * height)
            throw new ArgumentException("Biome data length must equal width * height.", nameof(biomes));

        Width = width;
        Height = height;
        _biomes = biomes;
    }

    public BiomeType this[int x, int y] => _biomes[y * Width + x];

    public int Count(BiomeType type)
    {
        var count = 0;
        foreach (var biome in _biomes)
            if (biome == type)
                count++;
        return count;
    }
}
