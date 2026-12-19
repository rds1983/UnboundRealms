using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering;
using UnboundRealmsSharp.Rendering.Landscape;
using UnboundRealmsSharp.Tests.World;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.Rendering;

public class TerrainSplatMapBuilderTests
{
	[Fact]
	public void MaterialWeights_MapTileTypesToExpectedChannels()
	{
		var expected = new Dictionary<MapTileType, Vector4>
		{
			[MapTileType.Forest] = new Vector4(1f, 0f, 0f, 0f),
			[MapTileType.Grassland] = new Vector4(1f, 0f, 0f, 0f),
			[MapTileType.Hill] = new Vector4(0.5f, 0.5f, 0f, 0f),
			[MapTileType.Mountain] = new Vector4(0f, 1f, 0f, 0f),
			[MapTileType.Snow] = new Vector4(0f, 0f, 1f, 0f),
			[MapTileType.Ice] = new Vector4(0f, 0f, 1f, 0f),
			[MapTileType.Desert] = new Vector4(0f, 0f, 0f, 1f),
			[MapTileType.Tundra] = new Vector4(0.6f, 0f, 0f, 0.4f),
			[MapTileType.DeepWater] = new Vector4(0f, 0f, 0f, 1f),
			[MapTileType.Water] = new Vector4(0f, 0f, 0f, 1f),
			[MapTileType.Lake] = new Vector4(0f, 0f, 0f, 1f),
			[MapTileType.River] = new Vector4(0f, 0f, 0f, 1f),
			[MapTileType.Waterfall] = new Vector4(0f, 0f, 0f, 1f)
		};

		foreach (var tile in Enum.GetValues<MapTileType>())
		{
			Assert.True(expected.ContainsKey(tile), $"Missing expectation for {tile}.");
			var expectedWeights = expected[tile];
			var actual = TerrainSplatMapBuilder.GetMaterialWeights(tile);

			Assert.Equal(expectedWeights.X, actual.X, 4);
			Assert.Equal(expectedWeights.Y, actual.Y, 4);
			Assert.Equal(expectedWeights.Z, actual.Z, 4);
			Assert.Equal(expectedWeights.W, actual.W, 4);
			Assert.Equal(1f, actual.X + actual.Y + actual.Z + actual.W, 4);
		}
	}

	[Fact]
	public void BuildColors_PacksWeightsIntoRgba()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = WorldTestHelpers.CreateMap(parameters, 2, 2, 0.5f, 0.5f, 0.5f, 0.5f);
		map[0, 0].MapTile = MapTileType.Forest;
		map[1, 0].MapTile = MapTileType.Hill;
		map[0, 1].MapTile = MapTileType.Mountain;
		map[1, 1].MapTile = MapTileType.Desert;

		var colors = TerrainSplatMapBuilder.BuildColors(map);

		Assert.Equal(4, colors.Length);
		Assert.Equal(new Color(255, 0, 0, 0), colors[0]);
		Assert.Equal(new Color(128, 128, 0, 0), colors[1]);
		Assert.Equal(new Color(0, 255, 0, 0), colors[2]);
		Assert.Equal(new Color(0, 0, 0, 255), colors[3]);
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
	public void BuildColors_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => TerrainSplatMapBuilder.BuildColors(null!));
	}
}
