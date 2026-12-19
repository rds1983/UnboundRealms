using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class RiverNetworkGeneratorTests
{
    private static readonly WorldParameters Parameters = new() { Seed = 1234, Size = 16 };

    [Fact]
    public void SameSeed_ProducesIdenticalRiverNetwork()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var a = new RiverNetworkGenerator().Generate(Parameters, heightmap);
        var b = new RiverNetworkGenerator().Generate(new WorldParameters { Seed = 1234, Size = 16 }, heightmap);

        for (var y = 0; y < a.Height; y++)
        for (var x = 0; x < a.Width; x++)
        {
            Assert.Equal(a.GetFlow(x, y), b.GetFlow(x, y));
            Assert.Equal(a.HasRiver(x, y), b.HasRiver(x, y));
            Assert.Equal(a.TryGetDownhill(x, y, out var ax, out var ay), b.TryGetDownhill(x, y, out var bx, out var by));
            if (a.TryGetDownhill(x, y, out ax, out ay))
            {
                Assert.True(b.TryGetDownhill(x, y, out bx, out by));
                Assert.Equal(ax, bx);
                Assert.Equal(ay, by);
            }
        }
    }

    [Fact]
    public void DifferentSeed_ProducesDifferentRiverNetwork()
    {
        var a = new RiverNetworkGenerator().Generate(Parameters, new HeightmapGenerator().Generate(Parameters));
        var bParams = new WorldParameters { Seed = 4321, Size = 16 };
        var b = new RiverNetworkGenerator().Generate(bParams, new HeightmapGenerator().Generate(bParams));

        var anyDifferent = false;
        for (var y = 0; y < a.Height && !anyDifferent; y++)
        for (var x = 0; x < a.Width && !anyDifferent; x++)
            anyDifferent = a.HasRiver(x, y) != b.HasRiver(x, y) || a.GetFlow(x, y) != b.GetFlow(x, y);

        Assert.True(anyDifferent);
    }

    [Fact]
    public void Rivers_ExistOnLandIncludingHighlands()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var rivers = new RiverNetworkGenerator().Generate(Parameters, heightmap);

        var riverCells = 0;
        var highlandRiverCells = 0;

        for (var y = 0; y < rivers.Height; y++)
        for (var x = 0; x < rivers.Width; x++)
        {
            if (!rivers.HasRiver(x, y))
                continue;

            riverCells++;
            Assert.True(heightmap[x, y] > Parameters.WaterLevel, $"River cell ({x},{y}) is not above water level.");
            if (heightmap[x, y] > Parameters.WaterLevel + 0.15f)
                highlandRiverCells++;
        }

        Assert.True(riverCells > 0);
        Assert.True(highlandRiverCells > 0, $"Expected rivers in highlands, got {highlandRiverCells}.");
    }

    [Fact]
    public void DownhillFlow_AlwaysGoesLowerAndIncreasesAccumulation()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var rivers = new RiverNetworkGenerator().Generate(Parameters, heightmap);

        for (var y = 0; y < rivers.Height; y++)
        for (var x = 0; x < rivers.Width; x++)
        {
            if (!rivers.TryGetDownhill(x, y, out var nx, out var ny))
                continue;

            Assert.InRange(nx, 0, rivers.Width - 1);
            Assert.InRange(ny, 0, rivers.Height - 1);
            Assert.True(heightmap[nx, ny] < heightmap[x, y], $"Flow from ({x},{y}) does not go downhill.");
            Assert.True(rivers.GetFlow(nx, ny) > rivers.GetFlow(x, y), $"Flow does not accumulate into ({nx},{ny}).");
        }
    }

    [Fact]
    public void RiverFlow_TerminatesAtWaterOrSink()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var rivers = new RiverNetworkGenerator().Generate(Parameters, heightmap);

        var checkedPaths = 0;
        for (var y = 0; y < rivers.Height && checkedPaths < 200; y += 13)
        for (var x = 0; x < rivers.Width && checkedPaths < 200; x += 13)
        {
            if (!rivers.HasRiver(x, y))
                continue;

            checkedPaths++;
            var cx = x;
            var cy = y;
            var steps = 0;
            while (rivers.TryGetDownhill(cx, cy, out var nx, out var ny))
            {
                cx = nx;
                cy = ny;
                steps++;
                Assert.True(steps <= rivers.Width * rivers.Height, "Detected a cycle in the river network.");
            }

            var endedInWater = heightmap[cx, cy] <= Parameters.WaterLevel;
            var endedInSink = !rivers.TryGetDownhill(cx, cy, out _, out _);
            Assert.True(endedInWater || endedInSink, $"River path from ({x},{y}) did not terminate properly.");
        }

        Assert.True(checkedPaths > 0, "No river cells were sampled.");
    }

    [Fact]
    public void Accumulation_FlowsToLowestNeighbor()
    {
        // 2x2 where every cell drains diagonally to bottom-right.
        var heightmap = new Heightmap(2, 2, [0.8f, 0.4f, 0.6f, 0.2f]);
        var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
        var rivers = new RiverNetworkGenerator(2f).Generate(parameters, heightmap);

        Assert.True(rivers.TryGetDownhill(0, 0, out var x, out var y));
        Assert.Equal((1, 1), (x, y));
        Assert.True(rivers.TryGetDownhill(1, 0, out x, out y));
        Assert.Equal((1, 1), (x, y));
        Assert.True(rivers.TryGetDownhill(0, 1, out x, out y));
        Assert.Equal((1, 1), (x, y));
        Assert.False(rivers.TryGetDownhill(1, 1, out _, out _));

        Assert.Equal(1f, rivers.GetFlow(0, 0));
        Assert.Equal(1f, rivers.GetFlow(1, 0));
        Assert.Equal(1f, rivers.GetFlow(0, 1));
        Assert.Equal(4f, rivers.GetFlow(1, 1));

        Assert.False(rivers.HasRiver(0, 0));
        Assert.True(rivers.HasRiver(1, 1));
    }

    [Fact]
    public void Threshold_ControlsRiverCoverage()
    {
        var heightmap = new HeightmapGenerator().Generate(Parameters);
        var lowThreshold = new RiverNetworkGenerator(32f).Generate(Parameters, heightmap);
        var highThreshold = new RiverNetworkGenerator(256f).Generate(Parameters, heightmap);

        Assert.True(lowThreshold.CountRiverCells() > highThreshold.CountRiverCells());
    }

    [Fact]
    public void WaterCells_DoNotFlowDownhill()
    {
        var heightmap = new Heightmap(2, 2, [0.5f, 0.4f, 0.3f, 0.05f]);
        var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.2f };
        var rivers = new RiverNetworkGenerator(1f).Generate(parameters, heightmap);

        Assert.False(rivers.TryGetDownhill(1, 1, out _, out _));
        Assert.False(rivers.HasRiver(1, 1));
    }

    [Fact]
    public void Generate_ValidatesInput()
    {
        var heightmap = new Heightmap(2, 2, [0.5f, 0.4f, 0.3f, 0.2f]);
        var generator = new RiverNetworkGenerator();

        Assert.Throws<ArgumentNullException>(() => generator.Generate(null!, heightmap));
        Assert.Throws<ArgumentNullException>(() => generator.Generate(Parameters, null!));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void InvalidThreshold_Throws(float threshold)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiverNetworkGenerator(threshold));
    }

    [Fact]
    public void RiverMap_ValidatesInput()
    {
        Assert.Throws<ArgumentException>(() => new RiverMap(2, 2, [1f], [0], [true, false, false, false], 1f));
        Assert.Throws<ArgumentException>(() => new RiverMap(2, 2, [1f, 1f, 1f, 1f], [0], [true, false, false, false], 1f));
        Assert.Throws<ArgumentException>(() => new RiverMap(2, 2, [1f, 1f, 1f, 1f], [0, 0, 0, 0], [true, false], 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiverMap(2, 2, [1f, 1f, 1f, 1f], [0, 0, 0, 0], [false, false, false, false], 0f));
    }
}
