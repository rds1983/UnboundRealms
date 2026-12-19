using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class BiomeClassifierTests
{
	private static WorldParameters DefaultParameters => new() { Seed = 1234, Size = 16 };

	private static WorldMap CreateClassifiedMap(WorldParameters parameters)
	{
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		new BiomeClassifier().Classify(map);
		return map;
	}

	private static int CountBiome(WorldMap map, BiomeType biome) =>
		map.Tiles.Count(t => t.Biome == biome);

	[Fact]
	public void SameSeed_IsDeterministic()
	{
		var a = CreateClassifiedMap(DefaultParameters);
		var b = CreateClassifiedMap(new WorldParameters { Seed = 1234, Size = 16 });

		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
			Assert.Equal(a[x, y].Biome, b[x, y].Biome);
	}

	[Fact]
	public void DifferentSeed_ChangesBiomes()
	{
		var a = CreateClassifiedMap(DefaultParameters);
		var b = new WorldMap(new WorldParameters { Seed = 4321, Size = 16 });
		WorldTestHelpers.SetHeights(b, WorldTestHelpers.GetHeights(a));
		new BiomeClassifier().Classify(b);

		var anyDifferent = false;
		for (var y = 0; y < a.Height && !anyDifferent; y++)
		for (var x = 0; x < a.Width && !anyDifferent; x++)
			anyDifferent = a[x, y].Biome != b[x, y].Biome;

		Assert.True(anyDifferent);
	}

	[Fact]
	public void OceanAndIce_OnlyBelowWaterLevel()
	{
		var parameters = DefaultParameters;
		var map = CreateClassifiedMap(parameters);

		foreach (var tile in map.Tiles)
		{
			if (tile.Height > parameters.WaterLevel)
				Assert.False(tile.Biome is BiomeType.Ocean or BiomeType.Ice,
					$"Height {tile.Height} is above water but classified as {tile.Biome}.");
		}
	}

	[Fact]
	public void HighWaterLevel_ProducesMostlyOceanOrIce()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 8, WaterLevel = 0.9f };
		var map = CreateClassifiedMap(parameters);

		var waterCells = CountBiome(map, BiomeType.Ocean) + CountBiome(map, BiomeType.Ice);

		Assert.True(waterCells > map.Tiles.Count * 0.5, $"Expected mostly water, got {waterCells}/{map.Tiles.Count}.");
	}

	[Fact]
	public void HighSnowWeight_IncreasesSnowCoverage()
	{
		var baseParameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		var snowyParameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		snowyParameters.BiomeWeights.Snow = 5f;

		var baseMap = WorldTestHelpers.CreateFlatMap(baseParameters, 65, 65, 0.5f);
		var snowyMap = WorldTestHelpers.CreateFlatMap(snowyParameters, 65, 65, 0.5f);
		new BiomeClassifier().Classify(baseMap);
		new BiomeClassifier().Classify(snowyMap);

		Assert.True(CountBiome(snowyMap, BiomeType.Snow) > CountBiome(baseMap, BiomeType.Snow));
	}

	[Fact]
	public void HighDesertLowForestWeight_IncreasesDesertCoverage()
	{
		var baseParameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		var desertParameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		desertParameters.BiomeWeights.Desert = 5f;
		desertParameters.BiomeWeights.Forest = 0.2f;

		var baseMap = WorldTestHelpers.CreateFlatMap(baseParameters, 65, 65, 0.5f);
		var desertMap = WorldTestHelpers.CreateFlatMap(desertParameters, 65, 65, 0.5f);
		new BiomeClassifier().Classify(baseMap);
		new BiomeClassifier().Classify(desertMap);

		Assert.True(CountBiome(desertMap, BiomeType.Desert) > CountBiome(baseMap, BiomeType.Desert));
	}

	[Fact]
	public void HighIceWeight_ProducesIce()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.9f };
		parameters.BiomeWeights.Ice = 10f;
		var map = CreateClassifiedMap(parameters);

		Assert.True(CountBiome(map, BiomeType.Ice) > 0);
	}

	[Fact]
	public void Land_ContainsForestAndDesertUnderDefaultWeights()
	{
		var map = WorldTestHelpers.CreateFlatMap(DefaultParameters, 257, 257, 0.5f);
		new BiomeClassifier().Classify(map);

		var counts = string.Join(", ", Enum.GetValues<BiomeType>().Select(b => $"{b}={CountBiome(map, b)}"));
		Assert.True(CountBiome(map, BiomeType.Forest) > 0, counts);
		Assert.True(CountBiome(map, BiomeType.Desert) > 0, counts);
	}

	[Fact]
	public void OceanWeight_ControlsEffectiveWaterLevel()
	{
		var baseParameters = new WorldParameters { Seed = 1234, Size = 1, WaterLevel = 0.35f };
		var noOceanParameters = new WorldParameters { Seed = 1234, Size = 1, WaterLevel = 0.35f };
		noOceanParameters.BiomeWeights.Ocean = 0f;

		var wetMap = WorldTestHelpers.CreateFlatMap(baseParameters, 9, 9, 0.3f);
		var dryMap = WorldTestHelpers.CreateFlatMap(noOceanParameters, 9, 9, 0.3f);
		new BiomeClassifier().Classify(wetMap);
		new BiomeClassifier().Classify(dryMap);

		Assert.All(wetMap.Tiles, tile => Assert.True(tile.Biome is BiomeType.Ocean or BiomeType.Ice));
		Assert.All(dryMap.Tiles, tile => Assert.True(tile.Biome is not (BiomeType.Ocean or BiomeType.Ice)));
	}

	[Fact]
	public void HigherTundraWeight_IncreasesTundraCoverage()
	{
		var baseParameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		var tundraParameters = new WorldParameters { Seed = 1234, Size = 4, WaterLevel = 0.35f };
		tundraParameters.BiomeWeights.Tundra = 5f;

		var baseMap = WorldTestHelpers.CreateFlatMap(baseParameters, 65, 65, 0.5f);
		var tundraMap = WorldTestHelpers.CreateFlatMap(tundraParameters, 65, 65, 0.5f);
		new BiomeClassifier().Classify(baseMap);
		new BiomeClassifier().Classify(tundraMap);

		Assert.True(CountBiome(tundraMap, BiomeType.Tundra) > CountBiome(baseMap, BiomeType.Tundra));
	}

	[Fact]
	public void HigherForestWeight_ReducesDesertCoverage()
	{
		var baseParameters = new WorldParameters { Seed = 1234, Size = 16, WaterLevel = 0.35f };
		var forestParameters = new WorldParameters { Seed = 1234, Size = 16, WaterLevel = 0.35f };
		forestParameters.BiomeWeights.Forest = 5f;

		var baseMap = WorldTestHelpers.CreateFlatMap(baseParameters, 257, 257, 0.5f);
		var forestMap = WorldTestHelpers.CreateFlatMap(forestParameters, 257, 257, 0.5f);
		new BiomeClassifier().Classify(baseMap);
		new BiomeClassifier().Classify(forestMap);

		Assert.True(CountBiome(forestMap, BiomeType.Desert) < CountBiome(baseMap, BiomeType.Desert));
	}

	[Fact]
	public void Classify_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new BiomeClassifier().Classify(null!));
	}
}
