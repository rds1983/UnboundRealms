using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class LakeGeneratorTests
{
    private static readonly WorldParameters Parameters = new() { Seed = 1234, Size = 16 };

    private static Heightmap MakeHeightmap(int side, Func<int, int, float> height)
    {
        var heights = new float[side * side];
        for (var y = 0; y < side; y++)
        for (var x = 0; x < side; x++)
            heights[y * side + x] = height(x, y);
        return new Heightmap(side, side, heights);
    }

    [Fact]
    public void SameSeed_ProducesIdenticalLakes()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var a = new LakeGenerator().Generate(Parameters, heightmap);
        var b = new LakeGenerator().Generate(new WorldParameters { Seed = 1234, Size = 16 }, heightmap);

        Assert.Equal(a.Lakes.LakeCount, b.Lakes.LakeCount);
        Assert.Equal(a.Lakes.Width, b.Lakes.Width);
        Assert.Equal(a.Lakes.Height, b.Lakes.Height);

        for (var y = 0; y < a.Lakes.Height; y++)
        for (var x = 0; x < a.Lakes.Width; x++)
        {
            Assert.Equal(a.Lakes.GetLakeId(x, y), b.Lakes.GetLakeId(x, y));
            Assert.Equal(a.Lakes.GetSurfaceLevel(x, y), b.Lakes.GetSurfaceLevel(x, y));
            Assert.Equal(a.Heightmap[x, y], b.Heightmap[x, y]);
        }
    }

    [Fact]
    public void GeneratedWorld_ContainsLakesAboveWaterLevel()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var result = new LakeGenerator().Generate(Parameters, heightmap);

        Assert.True(result.Lakes.LakeCount > 0);
        Assert.True(result.Lakes.CountLakeCells() > 0);

        for (var lakeId = 0; lakeId < result.Lakes.LakeCount; lakeId++)
        {
            Assert.True(result.Lakes.GetLakeSurface(lakeId) > Parameters.WaterLevel);
            Assert.True(result.Lakes.GetLakeSize(lakeId) >= LakeGenerator.DefaultMinLakeCells);
        }
    }

    [Fact]
    public void Carving_LowersLakeBedsAndPreservesEverythingElse()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var result = new LakeGenerator().Generate(Parameters, heightmap);

        for (var y = 0; y < heightmap.Height; y++)
        for (var x = 0; x < heightmap.Width; x++)
        {
            if (result.Lakes.HasLake(x, y))
            {
                Assert.True(result.Heightmap[x, y] < heightmap[x, y] || heightmap[x, y] <= result.Lakes.GetSurfaceLevel(x, y) - LakeGenerator.DefaultMinLakeDepth);
                Assert.True(result.Heightmap[x, y] <= result.Lakes.GetSurfaceLevel(x, y) - LakeGenerator.DefaultMinLakeDepth + 1e-5f);
                Assert.True(result.Heightmap[x, y] <= heightmap[x, y]);
            }
            else
            {
                Assert.Equal(heightmap[x, y], result.Heightmap[x, y]);
            }
        }
    }

    [Fact]
    public void SingleCellDepression_BecomesLakeWithSurfaceAndCarvedBed()
    {
        var heightmap = MakeHeightmap(3, (x, y) => x == 1 && y == 1 ? 0.795f : 0.8f);
        var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
        var result = new LakeGenerator(minLakeCells: 1, minLakeDepth: 0.01f).Generate(parameters, heightmap);

        Assert.Equal(1, result.Lakes.LakeCount);
        Assert.True(result.Lakes.HasLake(1, 1));
        Assert.Equal(0, result.Lakes.GetLakeId(1, 1));
        Assert.Equal(1, result.Lakes.GetLakeSize(0));
        Assert.Equal(0.8f, result.Lakes.GetLakeSurface(0), 4);
        Assert.Equal(0.8f, result.Lakes.GetSurfaceLevel(1, 1), 4);
        Assert.Equal(0.79f, result.Heightmap[1, 1], 4);
        Assert.Equal(0.8f, result.Heightmap[0, 0]);
        Assert.False(result.Lakes.HasLake(0, 0));
    }

    [Fact]
    public void BasinWithMultipleCells_FormsSingleLake()
    {
        var heightmap = MakeHeightmap(5, (x, y) =>
            x >= 1 && x <= 3 && y >= 1 && y <= 3
                ? (x == 2 && y == 2 ? 0.45f : 0.5f)
                : 0.8f);
        var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
        var result = new LakeGenerator(minLakeCells: 4, minLakeDepth: 0.01f).Generate(parameters, heightmap);

        Assert.Equal(1, result.Lakes.LakeCount);
        Assert.Equal(9, result.Lakes.GetLakeSize(0));
        Assert.Equal(9, result.Lakes.CountLakeCells());
        Assert.Equal(0.8f, result.Lakes.GetLakeSurface(0), 4);

        for (var y = 1; y <= 3; y++)
        for (var x = 1; x <= 3; x++)
            Assert.True(result.Lakes.HasLake(x, y));
    }

    [Fact]
    public void BasinBelowMinLakeCells_IsIgnored()
    {
        var heightmap = MakeHeightmap(3, (x, y) => x == 1 && y == 1 ? 0.795f : 0.8f);
        var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
        var result = new LakeGenerator(minLakeCells: 2).Generate(parameters, heightmap);

        Assert.Equal(0, result.Lakes.LakeCount);
        Assert.False(result.Lakes.HasLake(1, 1));
        Assert.Equal(heightmap[1, 1], result.Heightmap[1, 1]);
    }

    [Fact]
    public void FlatTerrain_HasNoLakes()
    {
        var heightmap = new Heightmap(5, 5, Enumerable.Repeat(0.5f, 25).ToArray());
        var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
        var result = new LakeGenerator().Generate(parameters, heightmap);

        Assert.Equal(0, result.Lakes.LakeCount);
        Assert.Equal(0, result.Lakes.CountLakeCells());
        for (var y = 0; y < 5; y++)
        for (var x = 0; x < 5; x++)
            Assert.Equal(0.5f, result.Heightmap[x, y]);
    }

    [Fact]
    public void WaterCells_AreNotLakes()
    {
        var heightmap = MakeHeightmap(5, (x, y) => x == 0 ? 0.2f : 0.8f);
        var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
        var result = new LakeGenerator(minLakeCells: 1).Generate(parameters, heightmap);

        Assert.Equal(0, result.Lakes.LakeCount);
        for (var y = 0; y < 5; y++)
            Assert.False(result.Lakes.HasLake(0, y));
    }

    [Fact]
    public void DifferentSeed_ChangesLakes()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var otherParams = new WorldParameters { Seed = 4321, Size = 16 };
        var a = new LakeGenerator().Generate(Parameters, heightmap);
        var b = new LakeGenerator().Generate(otherParams, new HeightmapGenerator().Generate(otherParams));

        var anyDifferent = a.Lakes.LakeCount != b.Lakes.LakeCount || a.Lakes.CountLakeCells() != b.Lakes.CountLakeCells();

        Assert.True(anyDifferent);
    }

    [Fact]
    public void Generate_ValidatesInput()
    {
        var heightmap = new Heightmap(3, 3, Enumerable.Repeat(0.5f, 9).ToArray());
        var generator = new LakeGenerator();

        Assert.Throws<ArgumentNullException>(() => generator.Generate(null!, heightmap));
        Assert.Throws<ArgumentNullException>(() => generator.Generate(Parameters, null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidMinLakeCells_Throws(int minCells)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LakeGenerator(minCells));
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(float.NaN)]
    public void InvalidMinLakeDepth_Throws(float depth)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LakeGenerator(minLakeDepth: depth));
    }

    [Fact]
    public void LakeMap_ValidatesInput()
    {
        Assert.Throws<ArgumentException>(() => new LakeMap(2, 2, [-1], [-1f, 0f, 0f, 0f], [], []));
        Assert.Throws<ArgumentException>(() => new LakeMap(2, 2, [-1, -1, -1, -1], [0f], [], []));
        Assert.Throws<ArgumentException>(() => new LakeMap(2, 2, [-1, -1, -1, -1], [0f, 0f, 0f, 0f], [1], []));
    }
}
