using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class MapTileClassifierTests
{
	private static WorldParameters Parameters => new() { Seed = 1, Size = 1, WaterLevel = 0.35f, Elevation = 120f };

	private static WorldMap CreateMap(int width, int height, params float[] heights) =>
		WorldTestHelpers.CreateMap(Parameters, width, height, heights);

	private static void SetBiomes(WorldMap map, params BiomeType[] biomes)
	{
		for (var i = 0; i < biomes.Length; i++)
			map.Tiles[i].Biome = biomes[i];
	}

	[Fact]
	public void WaterTiles_ClassifyDepthAndIce()
	{
		var map = CreateMap(2, 2, 0.1f, 0.3f, 0.34f, 0.36f);
		SetBiomes(map, BiomeType.Ocean, BiomeType.Ocean, BiomeType.Ocean, BiomeType.Forest);
		map[0, 1].IsIce = true;

		new MapTileClassifier().Classify(map);

		Assert.Equal(MapTileType.DeepWater, map[0, 0].MapTile);
		Assert.Equal(MapTileType.Water, map[1, 0].MapTile);
		Assert.Equal(MapTileType.Ice, map[0, 1].MapTile);
		Assert.Equal(MapTileType.Forest, map[1, 1].MapTile);
	}

	[Fact]
	public void LandTiles_ClassifyAltitudeAndBiome()
	{
		var map = CreateMap(2, 2, 0.4f, 0.6f, 0.8f, 0.9f);
		SetBiomes(map, BiomeType.Forest, BiomeType.Tundra, BiomeType.Desert, BiomeType.Snow);

		new MapTileClassifier().Classify(map);

		Assert.Equal(MapTileType.Forest, map[0, 0].MapTile);
		Assert.Equal(MapTileType.Hill, map[1, 0].MapTile);
		Assert.Equal(MapTileType.Mountain, map[0, 1].MapTile);
		Assert.Equal(MapTileType.Snow, map[1, 1].MapTile);
	}

	[Fact]
	public void LowlandBiomes_MapToTileTypes()
	{
		var map = CreateMap(4, 2, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f);
		SetBiomes(map,
			BiomeType.Desert, BiomeType.Tundra, BiomeType.Forest, BiomeType.Grassland,
			BiomeType.Ice, BiomeType.Ocean, BiomeType.Ocean, BiomeType.Ocean);

		new MapTileClassifier().Classify(map);

		Assert.Equal(MapTileType.Desert, map[0, 0].MapTile);
		Assert.Equal(MapTileType.Tundra, map[1, 0].MapTile);
		Assert.Equal(MapTileType.Forest, map[2, 0].MapTile);
		Assert.Equal(MapTileType.Grassland, map[3, 0].MapTile);
		Assert.Equal(MapTileType.Snow, map[0, 1].MapTile);
		Assert.Equal(MapTileType.Grassland, map[1, 1].MapTile);
		Assert.Equal(MapTileType.Grassland, map[2, 1].MapTile);
		Assert.Equal(MapTileType.Grassland, map[3, 1].MapTile);
	}

	[Fact]
	public void LakeRiverWaterfall_PrecedenceAndFrozenLake()
	{
		var map = CreateMap(2, 2, 0.5f, 0.5f, 0.5f, 0.5f);
		SetBiomes(map, BiomeType.Forest, BiomeType.Forest, BiomeType.Forest, BiomeType.Forest);

		var lake0 = WorldTestHelpers.CreateLake(map, 0.6f, (0, 0));
		Assert.NotNull(lake0);
		map[0, 0].IsRiver = true;
		map[0, 0].IsWaterfall = true;

		map[1, 0].IsRiver = true;
		map[1, 0].IsWaterfall = true;

		WorldTestHelpers.CreateLake(map, 0.6f, (0, 1));
		map[0, 1].IsIce = true;
		map[0, 1].IsRiver = true;

		new MapTileClassifier().Classify(map);

		Assert.Equal(MapTileType.Lake, map[0, 0].MapTile);
		Assert.Equal(MapTileType.Waterfall, map[1, 0].MapTile);
		Assert.Equal(MapTileType.Ice, map[0, 1].MapTile);
		Assert.Equal(MapTileType.Forest, map[1, 1].MapTile);
	}

	[Fact]
	public void RiverCell_MapsToRiver()
	{
		var map = CreateMap(2, 2, 0.5f, 0.5f, 0.5f, 0.5f);
		SetBiomes(map, BiomeType.Forest, BiomeType.Forest, BiomeType.Forest, BiomeType.Forest);
		map[0, 0].IsRiver = true;

		new MapTileClassifier().Classify(map);

		Assert.Equal(MapTileType.River, map[0, 0].MapTile);
	}

	[Fact]
	public void IceMask_OverridesWaterAndLakeFreezing()
	{
		var map = CreateMap(2, 2, 0.3f, 0.5f, 0.5f, 0.3f);
		SetBiomes(map, BiomeType.Ocean, BiomeType.Forest, BiomeType.Forest, BiomeType.Ocean);
		map[1, 0].IsIce = true;
		WorldTestHelpers.CreateLake(map, 0.6f, (0, 1));
		map[0, 1].IsIce = true;

		new MapTileClassifier().Classify(map);

		Assert.Equal(MapTileType.Water, map[0, 0].MapTile);
		Assert.Equal(MapTileType.Forest, map[1, 0].MapTile);
		Assert.Equal(MapTileType.Ice, map[0, 1].MapTile);
		Assert.Equal(MapTileType.Water, map[1, 1].MapTile);
	}

	[Fact]
	public void DeepWater_ThresholdIsHalfTheWaterLevel()
	{
		var map = CreateMap(3, 2, 0.1f, 0.2f, 0.3f, 0.5f, 0.1f, 0.2f);
		SetBiomes(map, BiomeType.Ocean, BiomeType.Ocean, BiomeType.Ocean, BiomeType.Forest, BiomeType.Ocean, BiomeType.Ocean);

		new MapTileClassifier().Classify(map);

		Assert.Equal(MapTileType.DeepWater, map[0, 0].MapTile);
		Assert.Equal(MapTileType.Water, map[1, 0].MapTile);
		Assert.Equal(MapTileType.Water, map[2, 0].MapTile);
		Assert.Equal(MapTileType.Forest, map[0, 1].MapTile);
	}

	[Fact]
	public void Classify_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new MapTileClassifier().Classify(null!));
	}

	[Fact]
	public void WorldGenerator_ProducesConsistentWorld()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 8 };

		var map = new WorldGenerator().Generate(parameters);

		var expected = parameters.Size * WorldMap.SamplesPerChunk + 1;
		Assert.Equal(expected, map.Width);
		Assert.Equal(expected, map.Height);
		Assert.Same(parameters, map.Parameters);
		Assert.All(map.Tiles, tile => Assert.True(Enum.IsDefined(tile.MapTile)));

		var waterTiles = map.Count(MapTileType.DeepWater)
			+ map.Count(MapTileType.Water)
			+ map.Count(MapTileType.Ice)
			+ map.Count(MapTileType.Lake)
			+ map.Count(MapTileType.River)
			+ map.Count(MapTileType.Waterfall);
		var landTiles = map.Tiles.Count - waterTiles;

		Assert.True(waterTiles > 0, "Expected water tiles.");
		Assert.True(landTiles > 0, "Expected land tiles.");
		Assert.True(map.Count(MapTileType.Mountain) + map.Count(MapTileType.Hill) > 0,
			"Expected hills or mountains.");
		Assert.True(map.RegionCount > 0);
	}

	[Fact]
	public void WorldGenerator_IsDeterministicAndSeedSensitive()
	{
		var generator = new WorldGenerator();
		var parameters = new WorldParameters { Seed = 77, Size = 4 };

		var a = generator.Generate(parameters);
		var b = generator.Generate(new WorldParameters { Seed = 77, Size = 4 });
		var c = generator.Generate(new WorldParameters { Seed = 78, Size = 4 });

		for (var i = 0; i < a.Tiles.Count; i++)
		{
			Assert.Equal(a.Tiles[i].MapTile, b.Tiles[i].MapTile);
			Assert.Equal(a.Tiles[i].Height, b.Tiles[i].Height);
		}

		var anyDifferent = false;
		for (var i = 0; i < a.Tiles.Count && !anyDifferent; i++)
			anyDifferent = a.Tiles[i].MapTile != c.Tiles[i].MapTile || a.Tiles[i].Height != c.Tiles[i].Height;

		Assert.True(anyDifferent);
	}
}
