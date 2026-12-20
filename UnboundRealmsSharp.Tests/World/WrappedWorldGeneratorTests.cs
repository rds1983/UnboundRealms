using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WrappedWorldGeneratorTests
{
	private static WorldMap Generate(int seed = 1234, int size = 8, float waterLevel = 0.35f)
	{
		var parameters = new WorldParameters { Seed = seed, Size = size, WaterLevel = waterLevel };
		var map = new WorldMap(parameters);
		new WrappedWorldGenerator().Generate(map);
		return map;
	}

	[Fact]
	public void Generate_FillsHeightsClimateAndMapTiles()
	{
		var map = Generate();

		Assert.Contains(map.Tiles, tile => tile.Height < map.Parameters.WaterLevel);
		Assert.Contains(map.Tiles, tile => tile.Height > map.Parameters.WaterLevel);
		Assert.All(map.Tiles, tile =>
		{
			Assert.InRange(tile.Height, 0f, 1f);
			Assert.NotEqual(HeightType.Unknown, tile.HeightType);
			Assert.True(Enum.IsDefined(tile.Biome));
			Assert.True(Enum.IsDefined(tile.MapTile));
		});

		var ocean = Assert.Single(map.WaterBodies);
		Assert.Equal(WaterBodyKind.Ocean, ocean.Kind);
		Assert.Equal(map.Parameters.WaterLevel, ocean.SurfaceLevel);

		var waterTiles = 0;
		foreach (var tile in map.Tiles)
		{
			if (tile.HeightType is HeightType.DeepWater or HeightType.ShallowWater)
			{
				waterTiles++;
				Assert.Same(ocean, tile.WaterBody);
				Assert.Equal(BiomeType.Ocean, tile.Biome);
			}
			else
			{
				Assert.Null(tile.WaterBody);
			}
		}

		Assert.Equal(waterTiles, ocean.SampleCount);
		Assert.True(waterTiles > 0);
	}

	[Fact]
	public void Generate_GrowsAndDigsRivers()
	{
		var map = Generate(size: 16);

		Assert.Contains(map.Tiles, tile => tile.IsRiver);
		Assert.All(map.Tiles, tile =>
		{
			if (tile.IsRiver)
			{
				Assert.Equal(HeightType.River, tile.HeightType);
				Assert.True(tile.RiverFlow >= 1f);
			}
			else
			{
				Assert.Equal(0f, tile.RiverFlow);
			}
		});
	}

	[Fact]
	public void Generate_WrapsNoiseAtBothEdges()
	{
		var map = Generate();

		for (var y = 0; y < map.Height; y++)
		{
			Assert.Equal(map[0, y].Height, map[map.Width - 1, y].Height, 3);
			Assert.Equal(map[0, y].HeatType, map[map.Width - 1, y].HeatType);
			Assert.Equal(map[0, y].MoistureValue, map[map.Width - 1, y].MoistureValue, 3);
		}

		for (var x = 0; x < map.Width; x++)
		{
			Assert.Equal(map[x, 0].Height, map[x, map.Height - 1].Height, 3);
			Assert.Equal(map[x, 0].HeatType, map[x, map.Height - 1].HeatType);
			Assert.Equal(map[x, 0].MoistureValue, map[x, map.Height - 1].MoistureValue, 3);
		}
	}

	[Fact]
	public void Generate_IsDeterministicAndSeedSensitive()
	{
		var a = Generate(77);
		var b = Generate(77);
		var c = Generate(78);

		for (var i = 0; i < a.Tiles.Count; i++)
		{
			Assert.Equal(a.Tiles[i].Height, b.Tiles[i].Height);
			Assert.Equal(a.Tiles[i].HeatType, b.Tiles[i].HeatType);
			Assert.Equal(a.Tiles[i].MoistureType, b.Tiles[i].MoistureType);
			Assert.Equal(a.Tiles[i].Biome, b.Tiles[i].Biome);
			Assert.Equal(a.Tiles[i].HeightType, b.Tiles[i].HeightType);
			Assert.Equal(a.Tiles[i].IsRiver, b.Tiles[i].IsRiver);
			Assert.Equal(a.Tiles[i].RiverSize, b.Tiles[i].RiverSize);
			Assert.Equal(a.Tiles[i].MapTile, b.Tiles[i].MapTile);
		}

		var anyDifferent = false;
		for (var i = 0; i < a.Tiles.Count && !anyDifferent; i++)
			anyDifferent = a.Tiles[i].Height != c.Tiles[i].Height;
		Assert.True(anyDifferent);
	}

	[Fact]
	public void Generate_ReportsSixOrderedStages()
	{
		var stages = new List<string>();
		var map = new WorldMap(new WorldParameters { Seed = 5, Size = 4 });

		new WrappedWorldGenerator().Generate(map, stages.Add);

		Assert.Equal(WrappedWorldGenerator.StageCount, stages.Count);
		Assert.Equal(["Climate maps", "Tiles", "Rivers", "Biomes", "Water bodies", "Map tiles"], stages);
	}

	[Fact]
	public void WaterLevel_ControlsWaterCoverage()
	{
		var dry = Generate(waterLevel: 0.2f);
		var wet = Generate(waterLevel: 0.5f);

		var dryWater = dry.Tiles.Count(tile => tile.HeightType is HeightType.DeepWater or HeightType.ShallowWater);
		var wetWater = wet.Tiles.Count(tile => tile.HeightType is HeightType.DeepWater or HeightType.ShallowWater);

		Assert.True(wetWater > dryWater);
	}

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WrappedWorldGenerator().Generate(null!));
	}
}
