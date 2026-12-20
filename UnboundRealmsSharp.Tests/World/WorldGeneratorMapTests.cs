using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldGeneratorMapTests
{
	private static WorldMap Generate(int seed = 1234, int size = 8, float waterLevel = 0.35f)
	{
		var parameters = new WorldParameters { Seed = seed, Size = size, WaterLevel = waterLevel };
		return new WorldGenerator().Generate(parameters);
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
			Assert.True(Enum.IsDefined(tile.Biome));
			Assert.True(Enum.IsDefined(tile.MapTile));
		});

		var ocean = Assert.Single(map.WaterBodies, body => body.Kind == WaterBodyKind.Ocean);
		Assert.Equal(map.Parameters.WaterLevel, ocean.SurfaceLevel);

		var waterTiles = 0;
		foreach (var tile in map.Tiles)
		{
			if (ReferenceEquals(tile.WaterBody, ocean))
			{
				waterTiles++;
				Assert.Equal(BiomeType.Ocean, tile.Biome);
			}
			else if (tile.WaterBodyKind == WaterBodyKind.River)
			{
				Assert.Equal(WaterBodyKind.River, tile.WaterBody!.Kind);
			}
			else if (tile.WaterBodyKind == WaterBodyKind.Ice)
			{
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

		Assert.Contains(map.Tiles, tile => tile.WaterBodyKind == WaterBodyKind.River);
		Assert.All(map.Tiles, tile =>
		{
			if (tile.WaterBodyKind == WaterBodyKind.River)
			{
				Assert.NotNull(tile.WaterBody);
				Assert.Equal(WaterBodyKind.River, tile.WaterBody!.Kind);
				Assert.True(tile.RiverFlow >= 1f);
			}
			else
			{
				Assert.Equal(0f, tile.RiverFlow);
			}
		});

		var riverBodies = map.WaterBodies.Where(body => body.Kind == WaterBodyKind.River).ToList();
		Assert.Equal(map.RiverCount, riverBodies.Count);
		Assert.NotEmpty(riverBodies);
		foreach (var river in riverBodies)
		{
			var count = map.Tiles.Count(tile => ReferenceEquals(tile.WaterBody, river));
			Assert.Equal(river.SampleCount, count);
			Assert.True(river.HasName);
		}

		Assert.True(
			map.Tiles.Where(tile => tile.WaterBodyKind == WaterBodyKind.River).Select(tile => tile.RiverFlow).Distinct().Count() > 1,
			"River flow should vary from tile to tile.");
	}

	[Fact]
	public void Generate_WrapsNoiseAtBothEdges()
	{
		var map = Generate();

		for (var y = 0; y < map.Height; y++)
			Assert.Equal(map[0, y].Height, map[map.Width - 1, y].Height, 3);

		for (var x = 0; x < map.Width; x++)
			Assert.Equal(map[x, 0].Height, map[x, map.Height - 1].Height, 3);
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
			Assert.Equal(a.Tiles[i].Biome, b.Tiles[i].Biome);
			Assert.Equal(a.Tiles[i].MapTile, b.Tiles[i].MapTile);
			Assert.Equal(a.Tiles[i].WaterBodyKind, b.Tiles[i].WaterBodyKind);
			Assert.Equal(a.Tiles[i].RiverFlow, b.Tiles[i].RiverFlow);
			Assert.Equal(a.Tiles[i].WaterBody?.Id, b.Tiles[i].WaterBody?.Id);
			Assert.Equal(a.Tiles[i].WaterBody?.Kind, b.Tiles[i].WaterBody?.Kind);
		}

		var anyDifferent = false;
		for (var i = 0; i < a.Tiles.Count && !anyDifferent; i++)
			anyDifferent = a.Tiles[i].Height != c.Tiles[i].Height;
		Assert.True(anyDifferent);
	}

	[Fact]
	public void Generate_ReportsOrderedStages()
	{
		var stages = new List<WorldGenerationProgress>();

		new WorldGenerator().Generate(new WorldParameters { Seed = 5, Size = 4 }, stages.Add);

		Assert.Equal(8, stages.Count);
		Assert.Equal(
			["Climate maps", "Tiles", "Rivers", "Biomes", "Water bodies", "Map tiles", "Regions", "Naming"],
			stages.Select(update => update.Stage));
		for (var i = 0; i < stages.Count; i++)
		{
			Assert.Equal(i + 1, stages[i].Step);
			Assert.Equal(stages.Count, stages[i].TotalSteps);
		}
	}

	[Fact]
	public void WaterLevel_ControlsWaterCoverage()
	{
		var dry = Generate(waterLevel: 0.2f);
		var wet = Generate(waterLevel: 0.5f);

		var dryWater = dry.WaterBodies
			.Where(body => body.Kind is WaterBodyKind.Ocean or WaterBodyKind.Ice)
			.Sum(body => body.SampleCount);
		var wetWater = wet.WaterBodies
			.Where(body => body.Kind is WaterBodyKind.Ocean or WaterBodyKind.Ice)
			.Sum(body => body.SampleCount);

		Assert.True(wetWater > dryWater);
	}

	[Fact]
	public void Generate_NullParameters_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WorldGenerator().Generate((WorldParameters)null!));
	}
}
