using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class IceMaskGeneratorTests
{
	private static Heightmap FlatHeightmap(int width, int height, float value) =>
		new(width, height, Enumerable.Repeat(value, width * height).ToArray());

	private static LakeMap NoLakes(int width, int height) =>
		new(width, height, Enumerable.Repeat(-1, width * height).ToArray(), new float[width * height], [], []);

	[Fact]
	public void IceFormsAtPolesAndNotAtEquator()
	{
		var heightmap = FlatHeightmap(9, 9, 0.2f);
		var lakes = NoLakes(9, 9);
		var parameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		parameters.BiomeWeights.Ice = 3f;

		var ice = new IceMaskGenerator().Generate(parameters, heightmap, lakes);

		Assert.True(ice.HasIce(4, 0));
		Assert.True(ice.HasIce(4, 8));
		Assert.False(ice.HasIce(4, 4));

		for (var x = 0; x < 9; x++)
		{
			Assert.True(ice.HasIce(x, 0));
			Assert.True(ice.HasIce(x, 8));
			Assert.False(ice.HasIce(x, 4));
		}
	}

	[Fact]
	public void ZeroIceWeight_ProducesNoIce()
	{
		var heightmap = FlatHeightmap(9, 9, 0.2f);
		var lakes = NoLakes(9, 9);
		var parameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		parameters.BiomeWeights.Ice = 0f;

		var ice = new IceMaskGenerator().Generate(parameters, heightmap, lakes);

		Assert.Equal(0, ice.CountIceCells());
	}

	[Fact]
	public void HigherIceWeight_IncreasesIceCoverage()
	{
		var heightmap = FlatHeightmap(9, 9, 0.2f);
		var lakes = NoLakes(9, 9);
		var low = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		low.BiomeWeights.Ice = 0.2f;
		var high = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		high.BiomeWeights.Ice = 5f;

		var lowIce = new IceMaskGenerator().Generate(low, heightmap, lakes);
		var highIce = new IceMaskGenerator().Generate(high, heightmap, lakes);

		Assert.True(highIce.CountIceCells() > lowIce.CountIceCells());
	}

	[Fact]
	public void OnlyWaterAndLakesFreeze()
	{
		var heightmap = new Heightmap(2, 2, [0.1f, 0.5f, 0.2f, 0.5f]);
		var lakeIds = new[] { -1, -1, -1, 0 };
		var surfaces = new[] { 0f, 0f, 0f, 0.6f };
		var lakes = new LakeMap(2, 2, lakeIds, surfaces, [1], [0.6f]);
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		parameters.BiomeWeights.Ice = 100f;

		var ice = new IceMaskGenerator().Generate(parameters, heightmap, lakes);

		Assert.True(ice.HasIce(0, 0));
		Assert.True(ice.HasIce(0, 1));
		Assert.True(ice.HasIce(1, 1));
		Assert.False(ice.HasIce(1, 0));
	}

	[Fact]
	public void SameSeed_IsDeterministic()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 8 };
		var heightmap = new HeightmapGenerator().Generate(parameters);
		var lakes = new LakeGenerator().Generate(parameters, heightmap).Lakes;

		var a = new IceMaskGenerator().Generate(parameters, heightmap, lakes);
		var b = new IceMaskGenerator().Generate(new WorldParameters { Seed = 1234, Size = 8 }, heightmap, lakes);

		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
			Assert.Equal(a.HasIce(x, y), b.HasIce(x, y));
	}

	[Fact]
	public void GeneratedWorld_ContainsIceNearPoles()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 16 };
		var world = new WorldGenerator().Generate(parameters);

		Assert.True(world.Ice.CountIceCells() > 0);
		Assert.Equal(world.Heightmap.Width, world.Ice.Width);
		Assert.Equal(world.Heightmap.Height, world.Ice.Height);
	}

	[Fact]
	public void Generate_ValidatesInput()
	{
		var heightmap = FlatHeightmap(2, 2, 0.2f);
		var lakes = NoLakes(2, 2);
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var generator = new IceMaskGenerator();

		Assert.Throws<ArgumentNullException>(() => generator.Generate(null!, heightmap, lakes));
		Assert.Throws<ArgumentNullException>(() => generator.Generate(parameters, null!, lakes));
		Assert.Throws<ArgumentNullException>(() => generator.Generate(parameters, heightmap, null!));

		var wrongLakes = NoLakes(3, 3);
		Assert.Throws<ArgumentException>(() => generator.Generate(parameters, heightmap, wrongLakes));
	}

	[Fact]
	public void IceMap_ValidatesInput()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new IceMap(0, 1, []));
		Assert.Throws<ArgumentNullException>(() => new IceMap(1, 1, null!));
		Assert.Throws<ArgumentException>(() => new IceMap(2, 2, [true]));
	}
}
