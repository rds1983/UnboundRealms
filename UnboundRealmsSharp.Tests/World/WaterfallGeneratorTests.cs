using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WaterfallGeneratorTests
{
	private static readonly WorldParameters Parameters = new() { Seed = 1234, Size = 16 };

	private static WorldMap BuildMap(WorldParameters parameters)
	{
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		new RiverNetworkGenerator().Generate(map);
		new LakeGenerator().Generate(map);
		return map;
	}

	private static int CountWaterfalls(WorldMap map) => map.Tiles.Count(t => t.IsWaterfall);

	private static (WorldMap Map, WorldParameters Parameters) MakeSteepWorld()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f, Elevation = 120f };
		var map = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.9f, 0.4f, 0.6f, 0.1f);
		new RiverNetworkGenerator(1f).Generate(map);
		return (map, parameters);
	}

	[Fact]
	public void SameSeed_ProducesIdenticalWaterfalls()
	{
		var a = BuildMap(Parameters);
		var b = BuildMap(new WorldParameters { Seed = 1234, Size = 16 });
		new WaterfallGenerator().Generate(a);
		new WaterfallGenerator().Generate(b);

		Assert.Equal(CountWaterfalls(a), CountWaterfalls(b));
		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
		{
			Assert.Equal(a[x, y].IsWaterfall, b[x, y].IsWaterfall);
			Assert.Equal(a[x, y].WaterfallDropMeters, b[x, y].WaterfallDropMeters);
		}
	}

	[Fact]
	public void GeneratedWorld_ContainsWaterfallsOnSteepRivers()
	{
		var map = BuildMap(Parameters);
		new WaterfallGenerator().Generate(map);

		Assert.True(CountWaterfalls(map) > 0);

		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
		{
			var tile = map[x, y];
			if (!tile.IsWaterfall)
				continue;

			Assert.True(tile.IsRiver);
			Assert.True(tile.Slope >= WaterfallGenerator.DefaultMinSlope);
			Assert.True(map.TryGetDownhill(x, y, out var nx, out var ny));
			Assert.True(map[nx, ny].Height < tile.Height);
			Assert.True(tile.WaterfallDropMeters > 0f);
		}
	}

	[Fact]
	public void SyntheticSlope_FlagsOnlySteepEnoughDrops()
	{
		var (map, _) = MakeSteepWorld();
		new WaterfallGenerator(0.8f).Generate(map);

		Assert.True(map[0, 0].IsWaterfall);
		Assert.False(map[1, 0].IsWaterfall);
		Assert.True(map[0, 1].IsWaterfall);
		Assert.False(map[1, 1].IsWaterfall);

		Assert.Equal(96f, map[0, 0].WaterfallDropMeters, 3);
		Assert.Equal(60f, map[0, 1].WaterfallDropMeters, 3);
	}

	[Fact]
	public void LowerSlopeThreshold_FlagsMoreWaterfalls()
	{
		var (map, _) = MakeSteepWorld();

		new WaterfallGenerator(0.9f).Generate(map);
		var steep = CountWaterfalls(map);

		new WaterfallGenerator(0.5f).Generate(map);
		var gentle = CountWaterfalls(map);

		Assert.Equal(2, steep);
		Assert.Equal(3, gentle);
	}

	[Fact]
	public void OnlyRiverCells_CanBeWaterfalls()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f, Elevation = 120f };
		var map = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.9f, 0.4f, 0.6f, 0.1f);
		map[0, 0].IsRiver = true;
		map[0, 0].RiverDirection = 7;
		map[0, 0].Slope = 1f;

		new WaterfallGenerator(0.5f).Generate(map);

		Assert.True(map[0, 0].IsWaterfall);
		Assert.Equal(1, CountWaterfalls(map));
	}

	[Fact]
	public void Threshold_ControlsCoverageOnGeneratedWorld()
	{
		var map = BuildMap(Parameters);

		new WaterfallGenerator(0.4f).Generate(map);
		var gentle = CountWaterfalls(map);

		new WaterfallGenerator(0.9f).Generate(map);
		var steep = CountWaterfalls(map);

		Assert.True(gentle > steep);
	}

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WaterfallGenerator().Generate(null!));
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-0.5f)]
	[InlineData(float.NaN)]
	public void InvalidMinSlope_Throws(float minSlope)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new WaterfallGenerator(minSlope));
	}
}
