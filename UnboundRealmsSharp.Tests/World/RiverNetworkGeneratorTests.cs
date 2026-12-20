using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class RiverNetworkGeneratorTests
{
	private static readonly WorldParameters Parameters = new() { Seed = 1234, Size = 16 };

	private static WorldMap CreateRiverMap(WorldParameters parameters, RiverNetworkGenerator? generator = null)
	{
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		(generator ?? new RiverNetworkGenerator()).Generate(map);
		return map;
	}

	private static int CountRiverCells(WorldMap map) => map.Tiles.Count(t => t.IsRiver);

	[Fact]
	public void SameSeed_ProducesIdenticalRiverNetwork()
	{
		var a = CreateRiverMap(Parameters);
		var b = CreateRiverMap(new WorldParameters { Seed = 1234, Size = 16 });

		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
		{
			var ta = a[x, y];
			var tb = b[x, y];
			Assert.Equal(ta.RiverFlow, tb.RiverFlow);
			Assert.Equal(ta.IsRiver, tb.IsRiver);
			Assert.Equal(ta.RiverDirection, tb.RiverDirection);
			Assert.Equal(ta.Slope, tb.Slope);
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
		var a = CreateRiverMap(Parameters);
		var b = CreateRiverMap(new WorldParameters { Seed = 4321, Size = 16 });

		var anyDifferent = false;
		for (var y = 0; y < a.Height && !anyDifferent; y++)
		for (var x = 0; x < a.Width && !anyDifferent; x++)
			anyDifferent = a[x, y].IsRiver != b[x, y].IsRiver || a[x, y].RiverFlow != b[x, y].RiverFlow;

		Assert.True(anyDifferent);
	}

	[Fact]
	public void Rivers_ExistOnLandIncludingHighlands()
	{
		var map = CreateRiverMap(Parameters);

		var riverCells = 0;
		var highlandRiverCells = 0;

		foreach (var tile in map.Tiles)
		{
			if (!tile.IsRiver)
				continue;

			riverCells++;
			Assert.True(tile.Height > Parameters.WaterLevel, "River cell is not above water level.");
			if (tile.Height > Parameters.WaterLevel + 0.15f)
				highlandRiverCells++;
		}

		Assert.True(riverCells > 0);
		Assert.True(highlandRiverCells > 0, $"Expected rivers in highlands, got {highlandRiverCells}.");
	}

	[Fact]
	public void SimpleSlope_FlowsDownhillAndIncreasesAccumulation()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		var map = new WorldMap(parameters, 5, 5);
		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
			map[x, y].Height = 0.9f - 0.03f * x - 0.02f * y;
		new RiverNetworkGenerator(2f).Generate(map);

		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
		{
			if (!map.TryGetDownhill(x, y, out var nx, out var ny))
				continue;

			var tile = map[x, y];
			var neighbor = map[nx, ny];
			Assert.True(neighbor.Height < tile.Height, $"Flow from ({x},{y}) does not go downhill.");
			Assert.True(neighbor.RiverFlow > tile.RiverFlow, $"Flow does not accumulate into ({nx},{ny}).");
			Assert.True(tile.Slope > 0f);
		}
	}

	[Fact]
	public void GeneratedFlow_AccumulatesIntoEveryDownstreamCell()
	{
		var map = CreateRiverMap(Parameters);

		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
		{
			if (!map.TryGetDownhill(x, y, out var nx, out var ny))
				continue;

			Assert.True(
				map[nx, ny].RiverFlow > map[x, y].RiverFlow,
				$"Flow from ({x},{y}) does not accumulate into ({nx},{ny}).");
		}
	}

	[Fact]
	public void RiverFlow_TerminatesAtWaterOrSink()
	{
		var map = CreateRiverMap(Parameters);

		var checkedPaths = 0;
		for (var y = 0; y < map.Height && checkedPaths < 200; y += 13)
		for (var x = 0; x < map.Width && checkedPaths < 200; x += 13)
		{
			if (!map[x, y].IsRiver)
				continue;

			checkedPaths++;
			var cx = x;
			var cy = y;
			var steps = 0;
			while (map.TryGetDownhill(cx, cy, out var nx, out var ny))
			{
				cx = nx;
				cy = ny;
				steps++;
				Assert.True(steps <= map.Width * map.Height, "Detected a cycle in the river network.");
			}

			var endedInWater = map[cx, cy].Height <= Parameters.WaterLevel;
			var endedInSink = !map.TryGetDownhill(cx, cy, out _, out _);
			Assert.True(endedInWater || endedInSink, $"River path from ({x},{y}) did not terminate properly.");
		}

		Assert.True(checkedPaths > 0, "No river cells were sampled.");
	}

	[Fact]
	public void Accumulation_FlowsToLowestNeighbor()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		var map = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.8f, 0.4f, 0.6f, 0.2f);
		new RiverNetworkGenerator(2f).Generate(map);

		Assert.True(map.TryGetDownhill(0, 0, out var x, out var y));
		Assert.Equal((1, 1), (x, y));
		Assert.True(map.TryGetDownhill(1, 0, out x, out y));
		Assert.Equal((1, 1), (x, y));
		Assert.True(map.TryGetDownhill(0, 1, out x, out y));
		Assert.Equal((1, 1), (x, y));
		Assert.False(map.TryGetDownhill(1, 1, out _, out _));

		Assert.Equal(1f, map[0, 0].RiverFlow);
		Assert.Equal(1f, map[1, 0].RiverFlow);
		Assert.Equal(1f, map[0, 1].RiverFlow);
		Assert.Equal(4f, map[1, 1].RiverFlow);

		Assert.False(map[0, 0].IsRiver);
		Assert.True(map[1, 1].IsRiver);
		Assert.Equal(0.25f, map.GetRiverStrength(1, 1), 4);

		Assert.InRange(map[0, 0].Slope, 0.794f, 0.797f);
		Assert.InRange(map[1, 0].Slope, 0.374f, 0.376f);
		Assert.InRange(map[0, 1].Slope, 0.749f, 0.751f);
		Assert.Equal(0f, map[1, 1].Slope);
	}

	[Fact]
	public void Threshold_ControlsRiverCoverage()
	{
		var mapA = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(mapA);
		var mapB = new WorldMap(new WorldParameters { Seed = 1234, Size = 16 });
		WorldTestHelpers.SetHeights(mapB, WorldTestHelpers.GetHeights(mapA));

		new RiverNetworkGenerator(32f).Generate(mapA);
		new RiverNetworkGenerator(256f).Generate(mapB);

		Assert.True(CountRiverCells(mapA) > CountRiverCells(mapB));
	}

	[Fact]
	public void WaterCells_DoNotFlowDownhill()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.2f };
		var map = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.5f, 0.4f, 0.3f, 0.05f);
		new RiverNetworkGenerator(1f).Generate(map);

		Assert.False(map.TryGetDownhill(1, 1, out _, out _));
		Assert.False(map[1, 1].IsRiver);
		Assert.Equal(-1, map[1, 1].RiverDirection);
	}

	[Fact]
	public void ThresholdBoundary_IncludesExactFlowAndExcludesAbove()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };

		var exact = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.8f, 0.4f, 0.6f, 0.2f);
		new RiverNetworkGenerator(4f).Generate(exact);
		Assert.True(exact[1, 1].IsRiver);
		Assert.Equal(1, CountRiverCells(exact));

		var above = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.8f, 0.4f, 0.6f, 0.2f);
		new RiverNetworkGenerator(4.0001f).Generate(above);
		Assert.False(above[1, 1].IsRiver);
		Assert.Equal(0, CountRiverCells(above));
	}

	[Fact]
	public void MinRiverLength_FiltersShortSystems()
	{
		var unfiltered = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(unfiltered);
		new RiverNetworkGenerator(96f, 0f).Generate(unfiltered);

		var filtered = new WorldMap(new WorldParameters { Seed = 1234, Size = 16 });
		WorldTestHelpers.SetHeights(filtered, WorldTestHelpers.GetHeights(unfiltered));
		new RiverNetworkGenerator().Generate(filtered);

		Assert.True(CountRiverCells(filtered) < CountRiverCells(unfiltered));
		var minimumSystemCells = Math.Max(1, (int)MathF.Round(filtered.Width * RiverNetworkGenerator.DefaultMinRiverLengthFraction));
		foreach (var size in CountRiverSystemSizes(filtered))
			Assert.True(size >= minimumSystemCells, $"Found a river system shorter than the minimum: {size} < {minimumSystemCells}.");
	}

	[Fact]
	public void ZeroMinRiverLength_DisablesFiltering()
	{
		var unfiltered = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(unfiltered);
		new RiverNetworkGenerator(96f, 0f).Generate(unfiltered);

		Assert.Contains(CountRiverSystemSizes(unfiltered), size => size < MathF.Round(unfiltered.Width * RiverNetworkGenerator.DefaultMinRiverLengthFraction));
	}

	private static List<int> CountRiverSystemSizes(WorldMap map)
	{
		var sizes = new List<int>();
		var visited = new bool[map.Tiles.Count];
		var work = new Stack<int>();

		for (var start = 0; start < map.Tiles.Count; start++)
		{
			if (!map.Tiles[start].IsRiver || visited[start])
				continue;

			var count = 0;
			work.Push(start);
			visited[start] = true;
			while (work.Count > 0)
			{
				var index = work.Pop();
				count++;
				var x = index % map.Width;
				var y = index / map.Width;
				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (!map.InBounds(nx, ny))
						continue;

					var neighborIndex = ny * map.Width + nx;
					if (visited[neighborIndex] || !map.Tiles[neighborIndex].IsRiver)
						continue;

					visited[neighborIndex] = true;
					work.Push(neighborIndex);
				}
			}

			sizes.Add(count);
		}

		return sizes;
	}

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new RiverNetworkGenerator().Generate(null!));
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
	public void DefaultThreshold_ScalesWithLandArea()
	{
		var small = new WorldMap(new WorldParameters { Seed = 1, Size = 8 });
		new HeightmapGenerator().Generate(small);
		new RiverNetworkGenerator().Generate(small);

		var large = new WorldMap(new WorldParameters { Seed = 1, Size = 16 });
		new HeightmapGenerator().Generate(large);
		new RiverNetworkGenerator().Generate(large);

		Assert.True(small.RiverThreshold > 0f);
		Assert.True(large.RiverThreshold > small.RiverThreshold);
	}

	[Theory]
	[InlineData(-0.1f)]
	[InlineData(1f)]
	[InlineData(float.NaN)]
	[InlineData(float.PositiveInfinity)]
	public void InvalidMinRiverLengthFraction_Throws(float fraction)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new RiverNetworkGenerator(minRiverLengthFraction: fraction));
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-0.1f)]
	[InlineData(1f)]
	[InlineData(float.NaN)]
	public void InvalidRiverThresholdFraction_Throws(float fraction)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new RiverNetworkGenerator(riverThresholdFraction: fraction));
	}
}
