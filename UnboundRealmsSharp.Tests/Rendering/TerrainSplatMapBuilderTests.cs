using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering;
using UnboundRealmsSharp.Rendering.Landscape;
using UnboundRealmsSharp.Tests.World;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.Rendering;

public class TerrainSplatMapBuilderTests
{
	private static WorldMap CreateFlatMap(BiomeType biome, float height = 0.5f)
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, Elevation = 100f, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateMap(parameters, 2, 2, height, height, height, height);
		foreach (var tile in map.Tiles)
			tile.Biome = biome;
		return map;
	}

	private static Vector4 Weights(Color color) => new(
		color.R / 255f,
		color.G / 255f,
		color.B / 255f,
		color.A / 255f);

	[Fact]
	public void BuildColors_FlatLowlandIsMostlyGrass()
	{
		var map = CreateFlatMap(BiomeType.Forest);

		var weights = Weights(TerrainSplatMapBuilder.BuildColors(map)[0]);

		Assert.True(weights.X > 0.9f, $"Expected grass-dominant lowland, got {weights}.");
	}

	[Fact]
	public void BuildColors_SteepSlopeIsMostlyRock()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, Elevation = 100f, WaterLevel = 0.35f };
		var map = new WorldMap(parameters, 17, 17);
		for (var y = 0; y < map.Height; y++)
			for (var x = 0; x < map.Width; x++)
			{
				map[x, y].Height = 0.3f + 0.05f * x;
				map[x, y].Biome = BiomeType.Forest;
			}

		var weights = Weights(TerrainSplatMapBuilder.BuildColors(map)[8 * map.Width + 8]);

		Assert.True(weights.Y > 0.8f, $"Expected rock-dominant steep slope, got {weights}.");
	}

	[Fact]
	public void BuildColors_HighAltitudeIsMostlySnow()
	{
		var map = CreateFlatMap(BiomeType.Forest, height: 0.95f);

		var weights = Weights(TerrainSplatMapBuilder.BuildColors(map)[0]);

		Assert.True(weights.Z > weights.Y && weights.Z > weights.X, $"Expected snow-dominant peak, got {weights}.");
	}

	[Fact]
	public void BuildColors_DesertBiomeIsMostlySand()
	{
		var map = CreateFlatMap(BiomeType.Desert);

		var weights = Weights(TerrainSplatMapBuilder.BuildColors(map)[0]);

		Assert.True(weights.W > 0.7f, $"Expected sand-dominant desert, got {weights}.");
	}

	[Fact]
	public void BuildColors_ShorelineIsSandy()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, Elevation = 100f, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.36f, 0.36f, 0.36f, 0.36f);
		foreach (var tile in map.Tiles)
			tile.Biome = BiomeType.Forest;

		var weights = Weights(TerrainSplatMapBuilder.BuildColors(map)[0]);

		Assert.True(weights.W > 0.5f, $"Expected sandy shoreline, got {weights}.");
	}

	[Fact]
	public void BuildColors_WaterBedsAreSandAndIceIsSnow()
	{
		var water = CreateFlatMap(BiomeType.Forest);
		water[0, 0].Height = 0.2f;
		var lake = CreateFlatMap(BiomeType.Forest);
		lake[0, 0].LakeId = 0;
		lake[0, 0].Height = 0.5f;
		var river = CreateFlatMap(BiomeType.Forest);
		river[0, 0].IsRiver = true;
		river[0, 0].Height = 0.5f;
		var ice = CreateFlatMap(BiomeType.Forest);
		ice[0, 0].LakeId = 0;
		ice[0, 0].IsIce = true;

		foreach (var map in new[] { water, lake, river })
		{
			var weights = Weights(TerrainSplatMapBuilder.BuildColors(map)[0]);
			Assert.Equal(1f, weights.W, 3);
		}

		var iceWeights = Weights(TerrainSplatMapBuilder.BuildColors(ice)[0]);
		Assert.Equal(1f, iceWeights.Z, 3);
	}

	[Fact]
	public void BuildColors_IgnoresMapTilePainting()
	{
		var map = CreateFlatMap(BiomeType.Forest);
		foreach (var tile in map.Tiles)
			tile.MapTile = MapTileType.Mountain;

		var weights = Weights(TerrainSplatMapBuilder.BuildColors(map)[0]);

		Assert.True(weights.X > 0.9f, $"Map tile classification should not paint terrain, got {weights}.");
	}

	[Fact]
	public void BuildColors_PacksWeightsIntoRgba()
	{
		var map = CreateFlatMap(BiomeType.Forest);

		var colors = TerrainSplatMapBuilder.BuildColors(map);

		Assert.Equal(4, colors.Length);
		foreach (var color in colors)
		{
			var weights = Weights(color);
			Assert.Equal(1f, weights.X + weights.Y + weights.Z + weights.W, 2);
			Assert.True(color.R + color.G + color.B + color.A > 0);
		}
	}

	[Fact]
	public void BuildColors_UsesMapDimensions()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 4 });

		var colors = TerrainSplatMapBuilder.BuildColors(map);

		Assert.Equal(map.Width * map.Height, colors.Length);
		foreach (var color in colors)
			Assert.True(color.R + color.G + color.B + color.A > 0);
	}

	[Fact]
	public void BuildColors_IsDeterministic()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 4 };
		var first = new WorldGenerator().Generate(parameters);
		var second = new WorldGenerator().Generate(parameters);

		var firstColors = TerrainSplatMapBuilder.BuildColors(first);
		var secondColors = TerrainSplatMapBuilder.BuildColors(second);

		Assert.Equal(firstColors, secondColors);
	}

	[Fact]
	public void BuildColors_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => TerrainSplatMapBuilder.BuildColors(null!));
	}
}
