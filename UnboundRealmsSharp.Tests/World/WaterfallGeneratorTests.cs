using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WaterfallGeneratorTests
{
	private static readonly WorldParameters Parameters = new() { Seed = 1234, Size = 16 };

	private static (Heightmap Heightmap, RiverMap Rivers, WorldParameters Parameters) MakeSteepWorld()
	{
		var heightmap = new Heightmap(2, 2, [0.9f, 0.4f, 0.6f, 0.1f]);
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f, Elevation = 120f };
		var rivers = new RiverNetworkGenerator(1f).Generate(parameters, heightmap);
		return (heightmap, rivers, parameters);
	}

	[Fact]
	public void SameSeed_ProducesIdenticalWaterfalls()
	{
		var heightmap = new HeightmapGenerator().Generate(Parameters);
		var rivers = new RiverNetworkGenerator().Generate(Parameters, heightmap);
		var lakes = new LakeGenerator().Generate(Parameters, heightmap);

		var a = new WaterfallGenerator().Generate(Parameters, lakes.Heightmap, rivers);
		var b = new WaterfallGenerator().Generate(new WorldParameters { Seed = 1234, Size = 16 }, lakes.Heightmap, rivers);

		Assert.Equal(a.Width, b.Width);
		Assert.Equal(a.Height, b.Height);
		Assert.Equal(a.CountWaterfalls(), b.CountWaterfalls());
		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
		{
			Assert.Equal(a.HasWaterfall(x, y), b.HasWaterfall(x, y));
			Assert.Equal(a.GetDropMeters(x, y), b.GetDropMeters(x, y));
		}
	}

	[Fact]
	public void GeneratedWorld_ContainsWaterfallsOnSteepRivers()
	{
		var heightmap = new HeightmapGenerator().Generate(Parameters);
		var rivers = new RiverNetworkGenerator().Generate(Parameters, heightmap);
		var lakes = new LakeGenerator().Generate(Parameters, heightmap);
		var waterfalls = new WaterfallGenerator().Generate(Parameters, lakes.Heightmap, rivers);

		Assert.True(waterfalls.CountWaterfalls() > 0);

		for (var y = 0; y < waterfalls.Height; y++)
		for (var x = 0; x < waterfalls.Width; x++)
		{
			if (!waterfalls.HasWaterfall(x, y))
				continue;

			Assert.True(rivers.HasRiver(x, y));
			Assert.True(rivers.TryGetDownhill(x, y, out var nx, out var ny));
			Assert.True(lakes.Heightmap[nx, ny] < lakes.Heightmap[x, y]);
			Assert.True(waterfalls.GetDropMeters(x, y) > 0f);
		}
	}

	[Fact]
	public void SyntheticSlope_FlagsOnlySteepEnoughDrops()
	{
		var (heightmap, rivers, parameters) = MakeSteepWorld();
		var waterfalls = new WaterfallGenerator(0.8f).Generate(parameters, heightmap, rivers);

		Assert.True(waterfalls.HasWaterfall(0, 0));
		Assert.False(waterfalls.HasWaterfall(1, 0));
		Assert.True(waterfalls.HasWaterfall(0, 1));
		Assert.False(waterfalls.HasWaterfall(1, 1));

		Assert.Equal(96f, waterfalls.GetDropMeters(0, 0), 3);
		Assert.Equal(60f, waterfalls.GetDropMeters(0, 1), 3);
	}

	[Fact]
	public void LowerSlopeThreshold_FlagsMoreWaterfalls()
	{
		var (heightmap, rivers, parameters) = MakeSteepWorld();

		var steep = new WaterfallGenerator(0.9f).Generate(parameters, heightmap, rivers);
		var gentle = new WaterfallGenerator(0.5f).Generate(parameters, heightmap, rivers);

		Assert.Equal(2, steep.CountWaterfalls());
		Assert.Equal(3, gentle.CountWaterfalls());
	}

	[Fact]
	public void OnlyRiverCells_CanBeWaterfalls()
	{
		var heightmap = new Heightmap(2, 2, [0.9f, 0.4f, 0.6f, 0.1f]);
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f, Elevation = 120f };
		var count = 4;
		var isRiver = new[] { true, false, false, false };
		var flow = Enumerable.Repeat(1f, count).ToArray();
		var downhill = new sbyte[count];
		Array.Fill(downhill, (sbyte)-1);
		downhill[0] = 7;
		var rivers = new RiverMap(2, 2, flow, downhill, isRiver, 1f);

		var waterfalls = new WaterfallGenerator(0.5f).Generate(parameters, heightmap, rivers);

		Assert.True(waterfalls.HasWaterfall(0, 0));
		Assert.Equal(1, waterfalls.CountWaterfalls());
	}

	[Fact]
	public void Threshold_ControlsCoverageOnGeneratedWorld()
	{
		var heightmap = new HeightmapGenerator().Generate(Parameters);
		var rivers = new RiverNetworkGenerator().Generate(Parameters, heightmap);
		var lakes = new LakeGenerator().Generate(Parameters, heightmap);

		var gentle = new WaterfallGenerator(0.4f).Generate(Parameters, lakes.Heightmap, rivers);
		var steep = new WaterfallGenerator(0.9f).Generate(Parameters, lakes.Heightmap, rivers);

		Assert.True(gentle.CountWaterfalls() > steep.CountWaterfalls());
	}

	[Fact]
	public void Generate_ValidatesInput()
	{
		var heightmap = new Heightmap(2, 2, [0.9f, 0.4f, 0.6f, 0.1f]);
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		var rivers = new RiverNetworkGenerator(1f).Generate(parameters, heightmap);
		var generator = new WaterfallGenerator();

		Assert.Throws<ArgumentNullException>(() => generator.Generate(null!, heightmap, rivers));
		Assert.Throws<ArgumentNullException>(() => generator.Generate(parameters, null!, rivers));
		Assert.Throws<ArgumentNullException>(() => generator.Generate(parameters, heightmap, null!));

		var wrongSize = new Heightmap(3, 3, Enumerable.Repeat(0.5f, 9).ToArray());
		Assert.Throws<ArgumentException>(() => generator.Generate(parameters, wrongSize, rivers));
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-0.5f)]
	[InlineData(float.NaN)]
	public void InvalidMinSlope_Throws(float minSlope)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new WaterfallGenerator(minSlope));
	}

	[Fact]
	public void WaterfallMap_ValidatesInput()
	{
		Assert.Throws<ArgumentException>(() => new WaterfallMap(2, 2, [true], [1f, 1f, 1f, 1f], 0.5f));
		Assert.Throws<ArgumentException>(() => new WaterfallMap(2, 2, [true, false, false, false], [1f], 0.5f));
		Assert.Throws<ArgumentOutOfRangeException>(() => new WaterfallMap(2, 2, [false, false, false, false], [0f, 0f, 0f, 0f], 0f));
	}
}
