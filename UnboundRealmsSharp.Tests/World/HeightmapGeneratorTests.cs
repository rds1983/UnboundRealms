using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class HeightmapGeneratorTests
{
    private static readonly WorldParameters Parameters = new() { Seed = 1234, Size = 8 };

    [Fact]
    public void Generate_ProducesExpectedResolution()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);

        var expected = Parameters.Size * Heightmap.SamplesPerChunk + 1;
        Assert.Equal(expected, heightmap.Width);
        Assert.Equal(expected, heightmap.Height);
    }

    [Fact]
    public void SameSeed_ProducesIdenticalHeightmap()
    {
        var a = new HeightmapGenerator().Generate(Parameters);
        var b = new HeightmapGenerator().Generate(new WorldParameters { Seed = 1234, Size = 8 });

        for (var y = 0; y < a.Height; y++)
        for (var x = 0; x < a.Width; x++)
            Assert.Equal(a[x, y], b[x, y]);
    }

    [Fact]
    public void DifferentSeed_ProducesDifferentHeightmap()
    {
        var a = new HeightmapGenerator().Generate(new WorldParameters { Seed = 1, Size = 4 });
        var b = new HeightmapGenerator().Generate(new WorldParameters { Seed = 2, Size = 4 });

        var anyDifferent = false;
        for (var y = 0; y < a.Height && !anyDifferent; y++)
        for (var x = 0; x < a.Width && !anyDifferent; x++)
            anyDifferent = a[x, y] != b[x, y];

        Assert.True(anyDifferent);
    }

    [Fact]
    public void Heights_AreNormalizedToUnitRange()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);

        Assert.Equal(0f, heightmap.MinHeight, 4);
        Assert.Equal(1f, heightmap.MaxHeight, 4);

        for (var y = 0; y < heightmap.Height; y++)
        for (var x = 0; x < heightmap.Width; x++)
            Assert.InRange(heightmap[x, y], 0f, 1f);
    }

    [Fact]
    public void Heights_HaveMeaningfulRelief()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);

        var sum = 0.0;
        var sumSq = 0.0;
        var count = heightmap.Width * heightmap.Height;
        for (var y = 0; y < heightmap.Height; y++)
        for (var x = 0; x < heightmap.Width; x++)
        {
            var h = heightmap[x, y];
            sum += h;
            sumSq += h * h;
        }

        var mean = sum / count;
        var variance = sumSq / count - mean * mean;

        Assert.True(variance > 0.01, $"Variance too low: {variance}");
    }

    [Fact]
    public void Heights_AreLocallyContinuous()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var maxDelta = 0f;

        for (var y = 0; y < heightmap.Height; y++)
        for (var x = 1; x < heightmap.Width; x++)
            maxDelta = MathF.Max(maxDelta, MathF.Abs(heightmap[x, y] - heightmap[x - 1, y]));

        Assert.True(maxDelta < 0.25f, $"Discontinuity detected: max adjacent delta {maxDelta}");
    }

    [Fact]
    public void Generate_InvalidParameters_Throws()
    {
        var generator = new HeightmapGenerator();

        Assert.Throws<ArgumentOutOfRangeException>(() => generator.Generate(new WorldParameters { Size = 0 }));
        Assert.Throws<ArgumentNullException>(() => generator.Generate(null!));
    }

    [Fact]
    public void Heightmap_ValidatesInput()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Heightmap(1, 2, [0f, 0f]));
        Assert.Throws<ArgumentException>(() => new Heightmap(2, 2, [0f, 0f, 0f]));
        Assert.Throws<ArgumentException>(() => new Heightmap(2, 2, [0f, 0f, 0f, float.NaN]));
    }
}
