using Microsoft.Xna.Framework;
using UnboundRealms.Rendering;
using UnboundRealms.Rendering.Landscape;
using UnboundRealms.World;

namespace UnboundRealms.Tests.Rendering;

public class TerrainSplatMapBuilderTests
{
	private static WorldMap CreateMap(MapTileType tileType, float height = 0.5f)
	{
		var parameters = new WorldParameters { Seed = 1, Size = 17, Elevation = 100f, WaterLevel = 0.35f };
		var map = new WorldMap(parameters);
		var biome = tileType switch
		{
			MapTileType.Desert => BiomeType.Desert,
			MapTileType.Tundra => BiomeType.Tundra,
			MapTileType.Snow or MapTileType.Ice => BiomeType.Ice,
			MapTileType.Forest => BiomeType.Woodland,
			MapTileType.Grassland or MapTileType.Hill or MapTileType.Mountain => BiomeType.Grassland,
			_ => BiomeType.Ocean
		};
		foreach (var tile in map.Tiles)
		{
			tile.Height = height;
			tile.Temperature = 0.6f;
			tile.Biome = biome;
			tile.MapTile = tileType;
		}
		return map;
	}

	private static Vector4 Weights(Color color) => new(
		color.R / 255f,
		color.G / 255f,
		color.B / 255f,
		color.A / 255f);

	private static Vector4 SampleAt(WorldMap map, int x, int y)
	{
		var resolution = Math.Max(map.Width, map.Height);
		var colors = TerrainSplatMapBuilder.BuildPatchColors(
			map,
			0,
			0,
			map.Width - 1,
			map.Height - 1,
			resolution);
		return Weights(colors[y * resolution + x]);
	}

	[Theory]
	[InlineData(MapTileType.Forest)]
	[InlineData(MapTileType.Grassland)]
	public void TileType_GrassTilesAreMostlyGrass(MapTileType tileType)
	{
		var weights = SampleAt(CreateMap(tileType), 8, 8);

		Assert.True(weights.X > 0.6f, $"Expected grass-dominant {tileType}, got {weights}.");
	}

	[Fact]
	public void TileType_HillMixesGrassAndRock()
	{
		var weights = SampleAt(CreateMap(MapTileType.Hill), 8, 8);

		Assert.True(weights.X > 0.15f && weights.Y > 0.15f, $"Expected grass/rock mix, got {weights}.");
	}

	[Fact]
	public void TileType_MountainIsMostlyRock()
	{
		var weights = SampleAt(CreateMap(MapTileType.Mountain), 8, 8);

		Assert.True(weights.Y > 0.7f, $"Expected rock-dominant mountain, got {weights}.");
	}

	[Theory]
	[InlineData(MapTileType.Snow)]
	[InlineData(MapTileType.Ice)]
	public void TileType_SnowAndIceAreMostlySnow(MapTileType tileType)
	{
		var weights = SampleAt(CreateMap(tileType), 8, 8);

		Assert.True(weights.Z > 0.7f, $"Expected snow-dominant {tileType}, got {weights}.");
	}

	[Fact]
	public void TileType_DesertIsMostlySand()
	{
		var weights = SampleAt(CreateMap(MapTileType.Desert), 8, 8);

		Assert.True(weights.W > 0.6f, $"Expected sand-dominant desert, got {weights}.");
	}

	[Fact]
	public void TileType_TundraMixesGrassAndSand()
	{
		var weights = SampleAt(CreateMap(MapTileType.Tundra), 8, 8);

		Assert.True(weights.X > 0.4f && weights.W > 0.15f, $"Expected grass/sand tundra, got {weights}.");
	}

	[Theory]
	[InlineData(MapTileType.DeepWater)]
	[InlineData(MapTileType.Water)]
	[InlineData(MapTileType.Lake)]
	public void TileType_WaterBedsAreSand(MapTileType tileType)
	{
		var weights = SampleAt(CreateMap(tileType), 8, 8);

		Assert.Equal(1f, weights.W, 2);
	}

	[Fact]
	public void TileType_BlendsBetweenAdjacentTileTypes()
	{
		var map = CreateMap(MapTileType.Forest);
		for (var y = 0; y < map.Height; y++)
			for (var x = 8; x < map.Width; x++)
				map[x, y].MapTile = MapTileType.Mountain;

		var colors = TerrainSplatMapBuilder.BuildPatchColors(map, 7, 8, 8, 9, 5);

		var hasBlend = false;
		foreach (var color in colors)
		{
			var weights = Weights(color);
			if (weights.X > 0.1f && weights.Y > 0.1f)
			{
				hasBlend = true;
				break;
			}
		}

		Assert.True(hasBlend, "Expected blended grass/rock weights across the tile-type boundary.");
	}

	[Fact]
	public void Height_AddsShoreSandAndHighAltitudeSnow()
	{
		var low = SampleAt(CreateMap(MapTileType.Grassland, 0.36f), 8, 8);
		var high = SampleAt(CreateMap(MapTileType.Grassland, 0.95f), 8, 8);

		Assert.True(low.W > 0.15f, $"Expected shoreline sand on low terrain, got {low}.");
		Assert.True(high.Z > 0.15f, $"Expected snow on high altitude terrain, got {high}.");
		Assert.True(high.Z > low.Z);
	}

	[Fact]
	public void Slope_AddsRockToSteepTerrain()
	{
		var flat = CreateMap(MapTileType.Forest, 0.5f);
		var steep = CreateMap(MapTileType.Forest, 0.5f);
		for (var y = 0; y < steep.Height; y++)
			for (var x = 0; x < steep.Width; x++)
				steep[x, y].Height = 0.2f + 0.04f * x;

		var flatWeights = SampleAt(flat, 8, 8);
		var steepWeights = SampleAt(steep, 8, 8);

		Assert.True(steepWeights.Y > flatWeights.Y + 0.2f, $"Expected exposed rock on slope, got {steepWeights} vs {flatWeights}.");
		Assert.True(steepWeights.X < flatWeights.X);
	}

	[Fact]
	public void Biome_ChangesMaterialForSameMapTile()
	{
		var grassland = CreateMap(MapTileType.Grassland, 0.5f);
		var desert = CreateMap(MapTileType.Grassland, 0.5f);
		foreach (var tile in desert.Tiles)
			tile.Biome = BiomeType.Desert;

		var grassWeights = SampleAt(grassland, 8, 8);
		var desertWeights = SampleAt(desert, 8, 8);

		Assert.True(desertWeights.W > grassWeights.W, $"Expected more sand in desert biome, got {desertWeights} vs {grassWeights}.");
		Assert.True(grassWeights.X > desertWeights.X);
	}

	[Fact]
	public void PolarTemperature_PaintsSnowRegardlessOfHeightAndBiome()
	{
		var map = CreateMap(MapTileType.Grassland, 0.36f);
		foreach (var tile in map.Tiles)
			tile.Temperature = 0.03f;

		var weights = SampleAt(map, 8, 8);

		Assert.True(weights.Z > 0.7f, $"Expected polar temperature to paint snow, got {weights}.");
		Assert.True(weights.W < 0.15f, $"Expected polar surface to avoid sand, got {weights}.");
	}

	[Fact]
	public void FrozenWater_PaintsPureSnow()
	{
		var map = CreateMap(MapTileType.Water, 0.25f);
		foreach (var tile in map.Tiles)
			tile.Temperature = 0.1f;

		var iceWeights = SampleAt(map, 8, 8);

		Assert.True(iceWeights.Z > 0.99f, $"Expected frozen water terrain to be pure snow, got {iceWeights}.");
	}

	[Fact]
	public void BuildPatchColors_VariesWithinASingleTile()
	{
		var map = CreateMap(MapTileType.Forest);

		var colors = TerrainSplatMapBuilder.BuildPatchColors(map, 8, 8, 9, 9, 33);

		var minRock = 1f;
		var maxRock = 0f;
		foreach (var color in colors)
		{
			var rock = color.G / 255f;
			minRock = MathF.Min(minRock, rock);
			maxRock = MathF.Max(maxRock, rock);
		}

		Assert.True(maxRock - minRock > 0.03f, $"Expected sub-tile variation, got {minRock}..{maxRock}.");
	}

	[Fact]
	public void BuildPatchColors_PacksWeightsIntoRgba()
	{
		var map = CreateMap(MapTileType.Hill);

		var colors = TerrainSplatMapBuilder.BuildPatchColors(map, 0, 0, 16, 16, 5);

		Assert.Equal(25, colors.Length);
		foreach (var color in colors)
		{
			var weights = Weights(color);
			Assert.Equal(1f, weights.X + weights.Y + weights.Z + weights.W, 2);
			Assert.True(color.R + color.G + color.B + color.A > 0);
		}
	}

	[Fact]
	public void BuildPatchColors_IsDeterministic()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 65 };
		var first = new WorldGenerator().Generate(parameters);
		var second = new WorldGenerator().Generate(parameters);

		var firstColors = TerrainSplatMapBuilder.BuildPatchColors(first, 0, 0, 32, 32, 17);
		var secondColors = TerrainSplatMapBuilder.BuildPatchColors(second, 0, 0, 32, 32, 17);

		Assert.Equal(firstColors, secondColors);
	}

	[Fact]
	public void BuildPatchColors_ReturnsRequestedResolutionWithNormalizedWeights()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 65 });

		const int resolution = 33;
		var colors = TerrainSplatMapBuilder.BuildPatchColors(map, 0, 0, 32, 32, resolution);

		Assert.Equal(resolution * resolution, colors.Length);
		foreach (var color in colors)
		{
			var weights = Weights(color);
			Assert.Equal(1f, weights.X + weights.Y + weights.Z + weights.W, 2);
		}
	}

	[Fact]
	public void BuildPatchColors_AdjacentPatchesMatchAlongSharedEdge()
	{
		var map = CreateMap(MapTileType.Hill);
		for (var y = 0; y < map.Height; y++)
			for (var x = 0; x < map.Width; x++)
				map[x, y].MapTile = (x + y) % 3 == 0
					? MapTileType.Mountain
					: (x + y) % 3 == 1
						? MapTileType.Forest
						: MapTileType.Desert;

		const int resolution = 17;
		var left = TerrainSplatMapBuilder.BuildPatchColors(map, 0, 0, 8, 16, resolution);
		var right = TerrainSplatMapBuilder.BuildPatchColors(map, 8, 0, 16, 16, resolution);

		for (var row = 0; row < resolution; row++)
			Assert.Equal(left[row * resolution + resolution - 1], right[row * resolution]);
	}

	[Fact]
	public void BuildPatchColors_ValidatesArguments()
	{
		var map = CreateMap(MapTileType.Forest);

		Assert.Throws<ArgumentNullException>(() =>
			TerrainSplatMapBuilder.BuildPatchColors(null!, 0, 0, 1, 1, 8));
		Assert.Throws<ArgumentOutOfRangeException>(() =>
			TerrainSplatMapBuilder.BuildPatchColors(map, 0, 0, 1, 1, 1));
		Assert.Throws<ArgumentOutOfRangeException>(() =>
			TerrainSplatMapBuilder.BuildPatchColors(map, -1, 0, 1, 1, 8));
		Assert.Throws<ArgumentOutOfRangeException>(() =>
			TerrainSplatMapBuilder.BuildPatchColors(map, 0, 0, 0, 1, 8));
		Assert.Throws<ArgumentOutOfRangeException>(() =>
			TerrainSplatMapBuilder.BuildPatchColors(map, 0, 0, 17, 1, 8));
	}
}
