using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class IceMaskGeneratorTests
{
	[Fact]
	public void IceFormsAtPolesAndNotAtEquator()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		parameters.BiomeWeights.Ice = 3f;
		var map = WorldTestHelpers.CreateFlatMap(parameters, 9, 9, 0.2f);

		new IceMaskGenerator().Generate(map);

		Assert.True(map[4, 0].IsIce);
		Assert.True(map[4, 8].IsIce);
		Assert.False(map[4, 4].IsIce);

		for (var x = 0; x < 9; x++)
		{
			Assert.True(map[x, 0].IsIce);
			Assert.True(map[x, 8].IsIce);
			Assert.False(map[x, 4].IsIce);
		}
	}

	[Fact]
	public void ZeroIceWeight_ProducesNoIce()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		parameters.BiomeWeights.Ice = 0f;
		var map = WorldTestHelpers.CreateFlatMap(parameters, 9, 9, 0.2f);

		new IceMaskGenerator().Generate(map);

		Assert.Equal(0, map.Tiles.Count(t => t.IsIce));
	}

	[Fact]
	public void HigherIceWeight_IncreasesIceCoverage()
	{
		var low = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		low.BiomeWeights.Ice = 0.2f;
		var high = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		high.BiomeWeights.Ice = 5f;

		var lowMap = WorldTestHelpers.CreateFlatMap(low, 9, 9, 0.2f);
		var highMap = WorldTestHelpers.CreateFlatMap(high, 9, 9, 0.2f);
		new IceMaskGenerator().Generate(lowMap);
		new IceMaskGenerator().Generate(highMap);

		var lowIce = lowMap.Tiles.Count(t => t.IsIce);
		var highIce = highMap.Tiles.Count(t => t.IsIce);

		Assert.True(highIce > lowIce);
	}

	[Fact]
	public void OnlyWaterAndLakesFreeze()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		parameters.BiomeWeights.Ice = 100f;
		var map = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.1f, 0.5f, 0.2f, 0.5f);
		var lakeId = map.AddLake(1, 0.6f);
		map[1, 1].LakeId = lakeId;
		map[1, 1].LakeSurfaceLevel = 0.6f;

		new IceMaskGenerator().Generate(map);

		Assert.True(map[0, 0].IsIce);
		Assert.True(map[0, 1].IsIce);
		Assert.True(map[1, 1].IsIce);
		Assert.False(map[1, 0].IsIce);
	}

	[Fact]
	public void SameSeed_IsDeterministic()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 8 };

		var a = new WorldMap(parameters);
		new HeightmapGenerator().Generate(a);
		new LakeGenerator().Generate(a);
		new IceMaskGenerator().Generate(a);

		var b = new WorldMap(new WorldParameters { Seed = 1234, Size = 8 });
		new HeightmapGenerator().Generate(b);
		new LakeGenerator().Generate(b);
		new IceMaskGenerator().Generate(b);

		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
			Assert.Equal(a[x, y].IsIce, b[x, y].IsIce);
	}

	[Fact]
	public void GeneratedWorld_ContainsIceNearPoles()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 16 });

		Assert.True(map.Tiles.Count(t => t.IsIce) > 0);
	}

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new IceMaskGenerator().Generate(null!));
	}
}
