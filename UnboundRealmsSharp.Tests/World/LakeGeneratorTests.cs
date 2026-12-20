using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class LakeGeneratorTests
{
	private static readonly WorldParameters Parameters = new() { Seed = 1234, Size = 8 };

	private static LakeGenerator AllWaterGenerator(float minLakeDepth = LakeGenerator.DefaultMinLakeDepth) =>
		new(minPondArea: 1f, minLakeArea: 1f, minLakeDepth: minLakeDepth);

	private static WorldMap CreateLakedMap(WorldParameters parameters, LakeGenerator? generator = null)
	{
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		(generator ?? new LakeGenerator()).Generate(map);
		return map;
	}

	private static WorldMap CreateMap(WorldParameters parameters, int width, int height, Func<int, int, float> heightAt)
	{
		var map = new WorldMap(parameters, width, height);
		for (var y = 0; y < height; y++)
		for (var x = 0; x < width; x++)
			map[x, y].Height = heightAt(x, y);
		return map;
	}

	private static int CountInlandWaterCells(WorldMap map) => map.Tiles.Count(t => t.IsInlandWater);

	[Fact]
	public void SameSeed_ProducesIdenticalLakesAndPonds()
	{
		var a = CreateLakedMap(Parameters, AllWaterGenerator());
		var b = CreateLakedMap(new WorldParameters { Seed = 1234, Size = 8 }, AllWaterGenerator());

		Assert.Equal(a.WaterBodyCount, b.WaterBodyCount);
		Assert.Equal(a.LakeCount, b.LakeCount);
		for (var i = 0; i < a.WaterBodyCount; i++)
		{
			var ba = a.WaterBodies[i];
			var bb = b.WaterBodies[i];
			Assert.Equal(ba.Id, bb.Id);
			Assert.Equal(ba.Kind, bb.Kind);
			Assert.Equal(ba.SurfaceLevel, bb.SurfaceLevel);
			Assert.Equal(ba.SampleCount, bb.SampleCount);
			Assert.Equal(ba.MinX, bb.MinX);
			Assert.Equal(ba.MinY, bb.MinY);
			Assert.Equal(ba.MaxX, bb.MaxX);
			Assert.Equal(ba.MaxY, bb.MaxY);
		}

		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
		{
			Assert.Equal(a[x, y].WaterBody?.Id, b[x, y].WaterBody?.Id);
			Assert.Equal(a[x, y].Height, b[x, y].Height);
		}
	}

	[Fact]
	public void GeneratedWorld_ContainsLakesAboveWaterLevel()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 32 };
		var map = CreateLakedMap(parameters);
		var cellArea = map.SpacingMeters * map.SpacingMeters;

		Assert.True(map.LakeCount > 0);
		Assert.True(CountInlandWaterCells(map) > 0);

		foreach (var body in map.WaterBodies)
		{
			Assert.True(body.SurfaceLevel > parameters.WaterLevel);
			var area = body.SampleCount * cellArea;
			if (body.Kind == WaterBodyKind.Lake)
				Assert.True(area >= LakeGenerator.DefaultMinLakeArea);
			else
				Assert.True(area >= LakeGenerator.DefaultMinPondArea);
		}

		foreach (var tile in map.Tiles)
		{
			if (tile.IsInlandWater)
			{
				Assert.NotNull(tile.WaterBody);
				Assert.True(tile.WaterBody!.SurfaceLevel > parameters.WaterLevel);
			}
		}
	}

	[Fact]
	public void Carving_LowersLakeBedsAndPreservesEverythingElse()
	{
		var map = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(map);
		var original = WorldTestHelpers.GetHeights(map);
		AllWaterGenerator().Generate(map);

		var carved = 0;
		for (var i = 0; i < map.Tiles.Count; i++)
		{
			var tile = map.Tiles[i];
			if (tile.IsInlandWater)
			{
				carved++;
				Assert.True(tile.Height <= original[i]);
				Assert.True(tile.Height <= tile.WaterBody!.SurfaceLevel - LakeGenerator.DefaultMinLakeDepth + 1e-5f);
			}
			else
			{
				Assert.Equal(original[i], tile.Height);
			}
		}

		Assert.True(carved > 0);
	}

	[Fact]
	public void SingleCellDepression_BecomesLakeWithSurfaceAndCarvedBed()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		var map = CreateMap(parameters, 3, 3, (x, y) => x == 1 && y == 1 ? 0.795f : 0.8f);
		AllWaterGenerator(minLakeDepth: 0.01f).Generate(map);

		Assert.Equal(1, map.WaterBodyCount);
		Assert.Equal(1, map.LakeCount);
		Assert.True(map[1, 1].IsLake);
		var body = map[1, 1].WaterBody;
		Assert.NotNull(body);
		Assert.Same(body, map.WaterBodies[0]);
		Assert.Equal(WaterBodyKind.Lake, body!.Kind);
		Assert.Equal(1, body.SampleCount);
		Assert.Equal(0.8f, body.SurfaceLevel, 4);
		Assert.Equal(1, body.MinX);
		Assert.Equal(1, body.MaxX);
		Assert.Equal(1, body.MinY);
		Assert.Equal(1, body.MaxY);
		Assert.Equal(0.79f, map[1, 1].Height, 4);
		Assert.Equal(0.8f, map[0, 0].Height);
		Assert.Null(map[0, 0].WaterBody);
		Assert.False(map[0, 0].IsLake);
	}

	[Fact]
	public void BasinWithMultipleCells_FormsSingleLake()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		var map = CreateMap(parameters, 5, 5, (x, y) =>
			x >= 1 && x <= 3 && y >= 1 && y <= 3
				? (x == 2 && y == 2 ? 0.45f : 0.5f)
				: 0.8f);
		AllWaterGenerator(minLakeDepth: 0.01f).Generate(map);

		Assert.Equal(1, map.WaterBodyCount);
		Assert.Equal(1, map.LakeCount);
		Assert.Equal(9, map.WaterBodies[0].SampleCount);
		Assert.Equal(9, CountInlandWaterCells(map));
		Assert.Equal(0.8f, map.WaterBodies[0].SurfaceLevel, 4);
		Assert.Equal(1, map.WaterBodies[0].MinX);
		Assert.Equal(3, map.WaterBodies[0].MaxX);
		Assert.Equal(1, map.WaterBodies[0].MinY);
		Assert.Equal(3, map.WaterBodies[0].MaxY);

		for (var y = 1; y <= 3; y++)
		for (var x = 1; x <= 3; x++)
		{
			Assert.True(map[x, y].IsLake);
			Assert.Same(map.WaterBodies[0], map[x, y].WaterBody);
		}
	}

	[Fact]
	public void MidSizedBasin_BecomesPond()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		var map = CreateMap(parameters, 5, 5, (x, y) =>
			x >= 1 && x <= 3 && y >= 1 && y <= 3
				? 0.5f
				: 0.8f);
		// 5x5 map with a 3x3 basin: cell area = (64/4)^2 = 256 m2, basin area = 2304 m2.
		new LakeGenerator(minPondArea: 1000f, minLakeArea: 10000f).Generate(map);

		Assert.Equal(1, map.WaterBodyCount);
		Assert.Equal(0, map.LakeCount);
		Assert.Equal(1, map.PondCount);
		var body = Assert.Single(map.WaterBodies);
		Assert.Equal(WaterBodyKind.Pond, body.Kind);
		Assert.True(map[2, 2].IsPond);
		Assert.False(map[2, 2].IsLake);
		Assert.True(map[2, 2].IsInlandWater);
	}

	[Fact]
	public void BasinBelowMinPondArea_IsIgnored()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		var map = CreateMap(parameters, 3, 3, (x, y) => x == 1 && y == 1 ? 0.795f : 0.8f);
		// Cell area = (64/2)^2 = 1024 m2; one-cell basin is below 2000 m2.
		new LakeGenerator(minPondArea: 2000f, minLakeArea: 4000f).Generate(map);

		Assert.Equal(0, map.WaterBodyCount);
		Assert.Equal(0, map.LakeCount);
		Assert.Equal(0, map.PondCount);
		Assert.False(map[1, 1].IsLake);
		Assert.Null(map[1, 1].WaterBody);
		Assert.Equal(0.795f, map[1, 1].Height);
	}

	[Fact]
	public void FlatTerrain_HasNoInlandWater()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 5, 5, 0.5f);
		new LakeGenerator().Generate(map);

		Assert.Equal(0, map.WaterBodyCount);
		Assert.Equal(0, map.LakeCount);
		Assert.Equal(0, CountInlandWaterCells(map));
		foreach (var tile in map.Tiles)
		{
			Assert.Equal(0.5f, tile.Height);
			Assert.Null(tile.WaterBody);
		}
	}

	[Fact]
	public void WaterCells_AreNotInlandWater()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = CreateMap(parameters, 5, 5, (x, _) => x == 0 ? 0.2f : 0.8f);
		AllWaterGenerator().Generate(map);

		Assert.Equal(0, map.WaterBodyCount);
		Assert.Equal(0, map.LakeCount);
		for (var y = 0; y < 5; y++)
		{
			Assert.False(map[0, y].IsLake);
			Assert.Null(map[0, y].WaterBody);
		}
	}

	[Fact]
	public void DifferentSeed_ChangesInlandWater()
	{
		var a = CreateLakedMap(Parameters, AllWaterGenerator());
		var b = CreateLakedMap(new WorldParameters { Seed = 4321, Size = 8 }, AllWaterGenerator());

		var anyDifferent = a.WaterBodyCount != b.WaterBodyCount ||
			CountInlandWaterCells(a) != CountInlandWaterCells(b);
		Assert.True(anyDifferent);
	}

	[Fact]
	public void MinLakeDepthZero_PreservesBasinHeights()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		var map = CreateMap(parameters, 3, 3, (x, y) => x == 1 && y == 1 ? 0.795f : 0.8f);
		AllWaterGenerator(minLakeDepth: 0f).Generate(map);

		Assert.Equal(1, map.LakeCount);
		Assert.True(map[1, 1].IsLake);
		Assert.Equal(0.795f, map[1, 1].Height);
	}

	[Fact]
	public void MinAreaBounds_ClassifyExactSize()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.1f };
		// 5x5 map: cell area = (64/4)^2 = 256 m2, 3x3 basin = 2304 m2.
		var exactLake = CreateMap(parameters, 5, 5, (x, y) => x >= 1 && x <= 3 && y >= 1 && y <= 3 ? 0.5f : 0.8f);
		new LakeGenerator(minPondArea: 1000f, minLakeArea: 2304f).Generate(exactLake);
		Assert.Equal(1, exactLake.LakeCount);
		Assert.Equal(0, exactLake.PondCount);
		Assert.Equal(9, exactLake.WaterBodies[0].SampleCount);

		var pond = CreateMap(parameters, 5, 5, (x, y) => x >= 1 && x <= 3 && y >= 1 && y <= 3 ? 0.5f : 0.8f);
		new LakeGenerator(minPondArea: 1000f, minLakeArea: 2305f).Generate(pond);
		Assert.Equal(0, pond.LakeCount);
		Assert.Equal(1, pond.PondCount);

		var ignored = CreateMap(parameters, 5, 5, (x, y) => x >= 1 && x <= 3 && y >= 1 && y <= 3 ? 0.5f : 0.8f);
		new LakeGenerator(minPondArea: 2305f, minLakeArea: 10000f).Generate(ignored);
		Assert.Equal(0, ignored.WaterBodyCount);
	}

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new LakeGenerator().Generate(null!));
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-1f)]
	[InlineData(float.NaN)]
	[InlineData(float.PositiveInfinity)]
	public void InvalidMinPondArea_Throws(float area)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new LakeGenerator(minPondArea: area));
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-1f)]
	[InlineData(float.NaN)]
	public void InvalidMinLakeArea_Throws(float area)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new LakeGenerator(minLakeArea: area));
		Assert.Throws<ArgumentOutOfRangeException>(() => new LakeGenerator(minPondArea: 100f, minLakeArea: 50f));
	}

	[Theory]
	[InlineData(-0.01f)]
	[InlineData(float.NaN)]
	public void InvalidMinLakeDepth_Throws(float depth)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new LakeGenerator(minLakeDepth: depth));
	}
}
