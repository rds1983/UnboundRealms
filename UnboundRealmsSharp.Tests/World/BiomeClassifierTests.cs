using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class BiomeClassifierTests
{
    private static WorldParameters DefaultParameters => new() { Seed = 1234, Size = 16 };

    private static Heightmap FlatHeightmap(int side, float value) =>
        new(side, side, Enumerable.Repeat(value, side * side).ToArray());

    [Fact]
    public void Classify_SameSeed_IsDeterministic()
    {
        var parameters = DefaultParameters;
        var heightmap = new HeightmapGenerator().Generate(parameters);

        var a = new BiomeClassifier().Classify(parameters, heightmap);
        var b = new BiomeClassifier().Classify(new WorldParameters { Seed = 1234, Size = 16 }, heightmap);

        Assert.Equal(a.Width, b.Width);
        Assert.Equal(a.Height, b.Height);
        for (var y = 0; y < a.Height; y++)
        for (var x = 0; x < a.Width; x++)
            Assert.Equal(a[x, y], b[x, y]);
    }

    [Fact]
    public void Classify_DifferentSeed_ChangesBiomes()
    {
        var heightmap = new HeightmapGenerator().Generate(DefaultParameters);
        var a = new BiomeClassifier().Classify(DefaultParameters, heightmap);
        var b = new BiomeClassifier().Classify(new WorldParameters { Seed = 4321, Size = 16 }, heightmap);

        var anyDifferent = false;
        for (var y = 0; y < a.Height && !anyDifferent; y++)
        for (var x = 0; x < a.Width && !anyDifferent; x++)
            anyDifferent = a[x, y] != b[x, y];

        Assert.True(anyDifferent);
    }

    [Fact]
    public void OceanAndIce_OnlyBelowWaterLevel()
    {
        var parameters = DefaultParameters;
        var heightmap = new HeightmapGenerator().Generate(parameters);
        var map = new BiomeClassifier().Classify(parameters, heightmap);

        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var biome = map[x, y];
            if (heightmap[x, y] > parameters.WaterLevel)
                Assert.False(biome is BiomeType.Ocean or BiomeType.Ice,
                    $"Cell ({x},{y}) height {heightmap[x, y]} is above water but classified as {biome}.");
        }
    }

    [Fact]
    public void HighWaterLevel_ProducesMostlyOceanOrIce()
    {
        var parameters = new WorldParameters { Seed = 1234, Size = 8, WaterLevel = 0.9f };
        var heightmap = new HeightmapGenerator().Generate(parameters);
        var map = new BiomeClassifier().Classify(parameters, heightmap);

        var waterCells = map.Count(BiomeType.Ocean) + map.Count(BiomeType.Ice);
        var total = map.Width * map.Height;

        Assert.True(waterCells > total * 0.5, $"Expected mostly water, got {waterCells}/{total}.");
    }

    [Fact]
    public void HighSnowWeight_IncreasesSnowCoverage()
    {
        var heightmap = FlatHeightmap(65, 0.5f);
        var baseParams = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
        var snowyParams = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
        snowyParams.BiomeWeights.Snow = 5f;

        var baseMap = new BiomeClassifier().Classify(baseParams, heightmap);
        var snowyMap = new BiomeClassifier().Classify(snowyParams, heightmap);

        Assert.True(snowyMap.Count(BiomeType.Snow) > baseMap.Count(BiomeType.Snow));
    }

    [Fact]
    public void HighDesertLowForestWeight_IncreasesDesertCoverage()
    {
        var heightmap = FlatHeightmap(65, 0.5f);
        var baseParams = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
        var desertParams = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
        desertParams.BiomeWeights.Desert = 5f;
        desertParams.BiomeWeights.Forest = 0.2f;

        var baseMap = new BiomeClassifier().Classify(baseParams, heightmap);
        var desertMap = new BiomeClassifier().Classify(desertParams, heightmap);

        Assert.True(desertMap.Count(BiomeType.Desert) > baseMap.Count(BiomeType.Desert));
    }

    [Fact]
    public void HighIceWeight_ProducesIce()
    {
        var parameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.9f };
        parameters.BiomeWeights.Ice = 10f;
        var heightmap = new HeightmapGenerator().Generate(parameters);
        var map = new BiomeClassifier().Classify(parameters, heightmap);

        Assert.True(map.Count(BiomeType.Ice) > 0);
    }

    [Fact]
    public void Land_ContainsForestAndDesertUnderDefaultWeights()
    {
        var heightmap = FlatHeightmap(257, 0.5f);
        var map = new BiomeClassifier().Classify(DefaultParameters, heightmap);

        var counts = string.Join(", ", Enum.GetValues<BiomeType>().Select(b => $"{b}={map.Count(b)}"));
        Assert.True(map.Count(BiomeType.Forest) > 0, counts);
        Assert.True(map.Count(BiomeType.Desert) > 0, counts);
    }

    [Fact]
    public void Classify_ValidatesInput()
    {
        var heightmap = FlatHeightmap(5, 0.5f);

        Assert.Throws<ArgumentNullException>(() => new BiomeClassifier().Classify(null!, heightmap));
        Assert.Throws<ArgumentNullException>(() => new BiomeClassifier().Classify(DefaultParameters, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BiomeClassifier().Classify(new WorldParameters { Size = 0 }, heightmap));
    }

    [Fact]
    public void BiomeMap_ValidatesInput()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BiomeMap(0, 1, []));
        Assert.Throws<ArgumentException>(() => new BiomeMap(2, 2, [BiomeType.Ocean]));
    }
}
