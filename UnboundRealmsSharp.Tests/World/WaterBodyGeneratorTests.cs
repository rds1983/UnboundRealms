using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WaterBodyGeneratorTests
{
	private static WorldParameters Parameters => new() { Seed = 1, Size = 1, WaterLevel = 0.35f };

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WaterBodyGenerator().Generate(null!));
	}

	[Fact]
	public void AllLand_ProducesNoWaterBodies()
	{
		var map = WorldTestHelpers.CreateFlatMap(Parameters, 4, 4, 0.6f);

		new WaterBodyGenerator().Generate(map);

		Assert.Equal(0, map.WaterBodyCount);
		Assert.All(map.Tiles, tile => Assert.Null(tile.WaterBody));
	}

	[Fact]
	public void OceanCells_FormSingleOceanBody()
	{
		var map = WorldTestHelpers.CreateMap(Parameters, 4, 4,
			0.2f, 0.6f, 0.6f, 0.6f,
			0.3f, 0.6f, 0.2f, 0.34f,
			0.6f, 0.6f, 0.6f, 0.6f,
			0.35f, 0.6f, 0.6f, 0.6f);

		new WaterBodyGenerator().Generate(map);

		Assert.Equal(1, map.WaterBodyCount);
		Assert.Equal(0, map.LakeCount);
		var ocean = Assert.Single(map.WaterBodies);
		Assert.Equal(WaterBodyKind.Ocean, ocean.Kind);
		Assert.Equal(Parameters.WaterLevel, ocean.SurfaceLevel);
		Assert.Equal(5, ocean.SampleCount);
		Assert.Equal(0, ocean.MinX);
		Assert.Equal(3, ocean.MaxX);
		Assert.Equal(0, ocean.MinY);
		Assert.Equal(3, ocean.MaxY);

		Assert.Same(ocean, map[0, 0].WaterBody);
		Assert.Same(ocean, map[0, 1].WaterBody);
		Assert.Same(ocean, map[2, 1].WaterBody);
		Assert.Same(ocean, map[3, 1].WaterBody);
		Assert.Same(ocean, map[0, 3].WaterBody);
		Assert.Null(map[1, 0].WaterBody);
		Assert.False(map[0, 0].IsLake);
	}

	[Fact]
	public void LakeTiles_AreKeptSeparateFromOcean()
	{
		var map = WorldTestHelpers.CreateFlatMap(Parameters, 4, 4, 0.2f);
		var lake = WorldTestHelpers.CreateLake(map, 0.6f, (1, 1), (2, 1));

		new WaterBodyGenerator().Generate(map);

		Assert.Equal(2, map.WaterBodyCount);
		Assert.Same(lake, map[1, 1].WaterBody);
		Assert.Same(lake, map[2, 1].WaterBody);
		var ocean = map.WaterBodies[1];
		Assert.Equal(WaterBodyKind.Ocean, ocean.Kind);
		Assert.Equal(1, ocean.Id);
		Assert.Equal(14, ocean.SampleCount);
		Assert.Same(ocean, map[0, 0].WaterBody);
		Assert.Same(ocean, map[3, 3].WaterBody);
		Assert.True(map[1, 1].IsLake);
	}

	[Fact]
	public void Regenerate_ReplacesOceanWithoutDuplicates()
	{
		var map = WorldTestHelpers.CreateFlatMap(Parameters, 3, 3, 0.2f);
		new WaterBodyGenerator().Generate(map);
		var firstOcean = Assert.Single(map.WaterBodies);

		new WaterBodyGenerator().Generate(map);

		var secondOcean = Assert.Single(map.WaterBodies);
		Assert.NotSame(firstOcean, secondOcean);
		Assert.Equal(9, secondOcean.SampleCount);
		Assert.All(map.Tiles, tile => Assert.Same(secondOcean, tile.WaterBody));
	}

	[Fact]
	public void GeneratedWorld_WaterBodiesCoverAllWaterTiles()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 8 });

		Assert.True(map.WaterBodyCount > 0);
		foreach (var body in map.WaterBodies)
		{
			Assert.True(Enum.IsDefined(body.Kind));
			var count = map.Tiles.Count(t => ReferenceEquals(t.WaterBody, body));
			Assert.Equal(body.SampleCount, count);
			Assert.True(count > 0);
		}

		foreach (var tile in map.Tiles)
		{
			if (tile.IsInlandWater || tile.Height <= map.Parameters.WaterLevel)
				Assert.NotNull(tile.WaterBody);
			else
				Assert.Null(tile.WaterBody);
		}
	}

	[Fact]
	public void SameSeed_ProducesIdenticalBodies()
	{
		var a = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 8 });
		var b = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 8 });

		Assert.Equal(a.WaterBodyCount, b.WaterBodyCount);
		for (var i = 0; i < a.WaterBodyCount; i++)
		{
			var ba = a.WaterBodies[i];
			var bb = b.WaterBodies[i];
			Assert.Equal(ba.Kind, bb.Kind);
			Assert.Equal(ba.SurfaceLevel, bb.SurfaceLevel);
			Assert.Equal(ba.SampleCount, bb.SampleCount);
			Assert.Equal(ba.MinX, bb.MinX);
			Assert.Equal(ba.MinY, bb.MinY);
			Assert.Equal(ba.MaxX, bb.MaxX);
			Assert.Equal(ba.MaxY, bb.MaxY);
		}
	}
}
