using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class MapTileClassifierTests
{
	private static Heightmap MakeHeightmap(int width, int height, params float[] heights) => new(width, height, heights);

	private static BiomeMap MakeBiomes(int width, int height, params BiomeType[] biomes) => new(width, height, biomes);

	private static RiverMap MakeRivers(int width, int height, params bool[] isRiver)
	{
		var count = width * height;
		return new RiverMap(
			width,
			height,
			Enumerable.Repeat(1f, count).ToArray(),
			Enumerable.Repeat((sbyte)-1, count).ToArray(),
			isRiver,
			1f);
	}

	private static LakeMap MakeLakes(int width, int height, params int[] lakeIds)
	{
		var count = width * height;
		var lakeCount = lakeIds.Length > 0 && lakeIds.Max() >= 0 ? lakeIds.Max() + 1 : 0;
		var surfaces = new float[count];
		for (var i = 0; i < count; i++)
			if (lakeIds[i] >= 0)
				surfaces[i] = 0.6f;

		var sizes = Enumerable.Repeat(1, lakeCount).ToArray();
		var lakeSurfaces = Enumerable.Repeat(0.6f, lakeCount).ToArray();
		return new LakeMap(width, height, lakeIds, surfaces, sizes, lakeSurfaces);
	}

	private static WaterfallMap MakeWaterfalls(int width, int height, params bool[] isWaterfall)
	{
		var count = width * height;
		return new WaterfallMap(
			width,
			height,
			isWaterfall,
			Enumerable.Repeat(1f, count).ToArray(),
			1f);
	}

	private static WorldParameters Parameters => new() { Seed = 1, Size = 1, WaterLevel = 0.35f, Elevation = 120f };

	[Fact]
	public void WaterTiles_ClassifyDepthAndIce()
	{
		var heightmap = MakeHeightmap(2, 2, 0.1f, 0.3f, 0.34f, 0.36f);
		var biomes = MakeBiomes(2, 2,
			BiomeType.Ocean, BiomeType.Ocean,
			BiomeType.Ice, BiomeType.Forest);
		var rivers = MakeRivers(2, 2, false, false, false, false);
		var lakes = MakeLakes(2, 2, -1, -1, -1, -1);

		var map = new MapTileClassifier().Classify(Parameters, heightmap, biomes, rivers, lakes);

		Assert.Equal(MapTileType.DeepWater, map[0, 0]);
		Assert.Equal(MapTileType.Water, map[1, 0]);
		Assert.Equal(MapTileType.Ice, map[0, 1]);
		Assert.Equal(MapTileType.Forest, map[1, 1]);
	}

	[Fact]
	public void LandTiles_ClassifyAltitudeAndBiome()
	{
		var heightmap = MakeHeightmap(2, 2, 0.4f, 0.6f, 0.8f, 0.9f);
		var biomes = MakeBiomes(2, 2,
			BiomeType.Forest, BiomeType.Tundra,
			BiomeType.Desert, BiomeType.Snow);
		var rivers = MakeRivers(2, 2, false, false, false, false);
		var lakes = MakeLakes(2, 2, -1, -1, -1, -1);

		var map = new MapTileClassifier().Classify(Parameters, heightmap, biomes, rivers, lakes);

		Assert.Equal(MapTileType.Forest, map[0, 0]);
		Assert.Equal(MapTileType.Hill, map[1, 0]);
		Assert.Equal(MapTileType.Mountain, map[0, 1]);
		Assert.Equal(MapTileType.Snow, map[1, 1]);
	}

	[Fact]
	public void LowlandBiomes_MapToTileTypes()
	{
		var heightmap = MakeHeightmap(3, 2, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f);
		var biomes = MakeBiomes(3, 2,
			BiomeType.Desert, BiomeType.Tundra, BiomeType.Forest,
			BiomeType.Ocean, BiomeType.Ocean, BiomeType.Ocean);
		var rivers = MakeRivers(3, 2, false, false, false, false, false, false);
		var lakes = MakeLakes(3, 2, -1, -1, -1, -1, -1, -1);

		var map = new MapTileClassifier().Classify(Parameters, heightmap, biomes, rivers, lakes);

		Assert.Equal(MapTileType.Desert, map[0, 0]);
		Assert.Equal(MapTileType.Tundra, map[1, 0]);
		Assert.Equal(MapTileType.Forest, map[2, 0]);
		Assert.Equal(MapTileType.Grassland, map[0, 1]);
	}

	[Fact]
	public void LakeRiverWaterfall_PrecedenceAndFrozenLake()
	{
		var heightmap = MakeHeightmap(2, 2, 0.5f, 0.5f, 0.5f, 0.5f);
		var biomes = MakeBiomes(2, 2,
			BiomeType.Forest, BiomeType.Forest,
			BiomeType.Snow, BiomeType.Forest);
		var rivers = MakeRivers(2, 2, true, true, true, false);
		var lakes = MakeLakes(2, 2, 0, -1, 1, -1);
		var waterfalls = MakeWaterfalls(2, 2, true, true, false, false);

		var map = new MapTileClassifier().Classify(Parameters, heightmap, biomes, rivers, lakes, waterfalls);

		Assert.Equal(MapTileType.Lake, map[0, 0]);
		Assert.Equal(MapTileType.Waterfall, map[1, 0]);
		Assert.Equal(MapTileType.Ice, map[0, 1]);
		Assert.Equal(MapTileType.Forest, map[1, 1]);
	}

	[Fact]
	public void RiverWithoutWaterfallMap_MapsToRiver()
	{
		var heightmap = MakeHeightmap(2, 2, 0.5f, 0.5f, 0.5f, 0.5f);
		var biomes = MakeBiomes(2, 2, BiomeType.Forest, BiomeType.Forest, BiomeType.Forest, BiomeType.Forest);
		var rivers = MakeRivers(2, 2, true, false, false, false);
		var lakes = MakeLakes(2, 2, -1, -1, -1, -1);

		var map = new MapTileClassifier().Classify(Parameters, heightmap, biomes, rivers, lakes);

		Assert.Equal(MapTileType.River, map[0, 0]);
	}

	[Fact]
	public void IceMask_OverridesWaterAndLakeFreezing()
	{
		var heightmap = MakeHeightmap(2, 2, 0.3f, 0.5f, 0.5f, 0.3f);
		var biomes = MakeBiomes(2, 2,
			BiomeType.Ocean, BiomeType.Forest,
			BiomeType.Forest, BiomeType.Ocean);
		var rivers = MakeRivers(2, 2, false, false, false, false);
		var lakes = MakeLakes(2, 2, -1, -1, 0, -1);
		var ice = new IceMap(2, 2, [false, true, true, false]);

		var map = new MapTileClassifier().Classify(Parameters, heightmap, biomes, rivers, lakes, null, ice);

		Assert.Equal(MapTileType.Water, map[0, 0]);
		Assert.Equal(MapTileType.Forest, map[1, 0]);
		Assert.Equal(MapTileType.Ice, map[0, 1]);
		Assert.Equal(MapTileType.Water, map[1, 1]);
	}

	[Fact]
	public void Classify_ValidatesInput()
	{
		var heightmap = MakeHeightmap(2, 2, 0.5f, 0.5f, 0.5f, 0.5f);
		var biomes = MakeBiomes(2, 2, BiomeType.Forest, BiomeType.Forest, BiomeType.Forest, BiomeType.Forest);
		var rivers = MakeRivers(2, 2, false, false, false, false);
		var lakes = MakeLakes(2, 2, -1, -1, -1, -1);
		var classifier = new MapTileClassifier();

		Assert.Throws<ArgumentNullException>(() => classifier.Classify(null!, heightmap, biomes, rivers, lakes));
		Assert.Throws<ArgumentNullException>(() => classifier.Classify(Parameters, null!, biomes, rivers, lakes));
		Assert.Throws<ArgumentNullException>(() => classifier.Classify(Parameters, heightmap, null!, rivers, lakes));
		Assert.Throws<ArgumentNullException>(() => classifier.Classify(Parameters, heightmap, biomes, null!, lakes));
		Assert.Throws<ArgumentNullException>(() => classifier.Classify(Parameters, heightmap, biomes, rivers, null!));

		var smallBiomes = MakeBiomes(1, 1, BiomeType.Forest);
		Assert.Throws<ArgumentException>(() => classifier.Classify(Parameters, heightmap, smallBiomes, rivers, lakes));
		Assert.Throws<ArgumentException>(() => classifier.Classify(Parameters, heightmap, biomes, rivers, lakes, null, new IceMap(1, 1, [false])));
	}

	[Fact]
	public void MapTileMap_ValidatesAndCounts()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new MapTileMap(0, 1, []));
		Assert.Throws<ArgumentException>(() => new MapTileMap(2, 2, [MapTileType.Water]));

		var map = new MapTileMap(2, 1, [MapTileType.Water, MapTileType.Water]);
		Assert.Equal(2, map.Count(MapTileType.Water));
		Assert.Equal(0, map.Count(MapTileType.Forest));
	}

	[Fact]
	public void WorldGenerator_ProducesConsistentWorld()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 8 };

		var world = new WorldGenerator().Generate(parameters);

		Assert.Equal(world.Heightmap.Width, world.MapTiles.Width);
		Assert.Equal(world.Heightmap.Height, world.MapTiles.Height);
		Assert.Equal(world.Heightmap.Width, world.Biomes.Width);
		Assert.Equal(world.Heightmap.Width, world.Rivers.Width);
		Assert.Equal(world.Heightmap.Width, world.Lakes.Width);
		Assert.Equal(world.Heightmap.Width, world.Waterfalls.Width);
		Assert.Equal(world.Heightmap.Width, world.Ice.Width);
		Assert.Equal(parameters, world.Parameters);

		var waterTiles = world.MapTiles.Count(MapTileType.DeepWater)
			+ world.MapTiles.Count(MapTileType.Water)
			+ world.MapTiles.Count(MapTileType.Ice)
			+ world.MapTiles.Count(MapTileType.Lake)
			+ world.MapTiles.Count(MapTileType.River)
			+ world.MapTiles.Count(MapTileType.Waterfall);
		var landTiles = world.MapTiles.Width * world.MapTiles.Height - waterTiles;

		Assert.True(waterTiles > 0, "Expected water tiles.");
		Assert.True(landTiles > 0, "Expected land tiles.");
		Assert.True(world.MapTiles.Count(MapTileType.Mountain) + world.MapTiles.Count(MapTileType.Hill) > 0,
			"Expected hills or mountains.");
	}

	[Fact]
	public void WorldGenerator_IsDeterministicAndSeedSensitive()
	{
		var generator = new WorldGenerator();
		var parameters = new WorldParameters { Seed = 77, Size = 4 };

		var a = generator.Generate(parameters);
		var b = generator.Generate(new WorldParameters { Seed = 77, Size = 4 });
		var c = generator.Generate(new WorldParameters { Seed = 78, Size = 4 });

		for (var y = 0; y < a.MapTiles.Height; y++)
		for (var x = 0; x < a.MapTiles.Width; x++)
			Assert.Equal(a.MapTiles[x, y], b.MapTiles[x, y]);

		var anyDifferent = false;
		for (var y = 0; y < a.MapTiles.Height && !anyDifferent; y++)
		for (var x = 0; x < a.MapTiles.Width && !anyDifferent; x++)
			anyDifferent = a.MapTiles[x, y] != c.MapTiles[x, y];

		Assert.True(anyDifferent);
	}
}
