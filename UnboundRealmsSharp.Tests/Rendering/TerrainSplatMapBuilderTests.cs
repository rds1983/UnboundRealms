using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering;
using UnboundRealmsSharp.Rendering.Landscape;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.Rendering;

public class TerrainSplatMapBuilderTests
{
	private static BiomeWeights TemperateWeights() => new()
	{
		Forest = 1f,
		Snow = 0f,
		Tundra = 0f,
		Desert = 0f,
		Ocean = 1f,
		Ice = 1f
	};

	private static WorldMap CreateFlatMap(BiomeWeights? weights = null, float height = 0.5f)
	{
		var parameters = new WorldParameters
		{
			Seed = 1,
			Size = 1,
			Elevation = 100f,
			WaterLevel = 0.35f,
			BiomeWeights = weights ?? new BiomeWeights()
		};
		var map = new WorldMap(parameters, 17, 17);
		foreach (var tile in map.Tiles)
			tile.Height = height;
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

	[Fact]
	public void BuildPatchColors_FlatLowlandIsMostlyGrass()
	{
		var map = CreateFlatMap(TemperateWeights());

		var weights = SampleAt(map, 8, 8);

		Assert.True(weights.X > 0.9f, $"Expected grass-dominant lowland, got {weights}.");
	}

	[Fact]
	public void BuildPatchColors_SteepSlopeIsMostlyRock()
	{
		var map = CreateFlatMap(TemperateWeights());
		for (var y = 0; y < map.Height; y++)
			for (var x = 0; x < map.Width; x++)
				map[x, y].Height = 0.3f + 0.05f * x;

		var weights = SampleAt(map, 8, 8);

		Assert.True(weights.Y > 0.7f, $"Expected rock-dominant steep slope, got {weights}.");
	}

	[Fact]
	public void BuildPatchColors_HighAltitudeIsMostlySnow()
	{
		var weightsConfig = new BiomeWeights
		{
			Forest = 1f,
			Snow = 1f,
			Tundra = 1f,
			Desert = 0f,
			Ocean = 1f,
			Ice = 1f
		};
		var map = CreateFlatMap(weightsConfig, height: 0.95f);

		var weights = SampleAt(map, 8, 8);

		Assert.True(weights.Z > weights.Y && weights.Z > weights.X, $"Expected snow-dominant peak, got {weights}.");
	}

	[Fact]
	public void BuildPatchColors_DesertClimateIsMostlySand()
	{
		var weightsConfig = new BiomeWeights
		{
			Forest = 0.0001f,
			Snow = 0f,
			Tundra = 0f,
			Desert = 1f,
			Ocean = 1f,
			Ice = 0f
		};
		var map = CreateFlatMap(weightsConfig);

		var weights = SampleAt(map, 8, 8);

		Assert.True(weights.W > 0.7f, $"Expected sand-dominant desert, got {weights}.");
	}

	[Fact]
	public void BuildPatchColors_ShorelineIsSandy()
	{
		var map = CreateFlatMap(TemperateWeights(), height: 0.351f);

		var weights = SampleAt(map, 8, 8);

		Assert.True(weights.W > 0.5f, $"Expected sandy shoreline, got {weights}.");
	}

	[Fact]
	public void BuildPatchColors_WaterBedsAreSandAndIceIsSnow()
	{
		var water = CreateFlatMap(TemperateWeights(), height: 0.2f);
		var lake = CreateFlatMap(TemperateWeights());
		lake[8, 8].LakeId = 0;
		var river = CreateFlatMap(TemperateWeights());
		river[8, 8].IsRiver = true;
		var ice = CreateFlatMap(TemperateWeights());
		ice[8, 8].LakeId = 0;
		ice[8, 8].IsIce = true;

		foreach (var map in new[] { water, lake, river })
		{
			var weights = SampleAt(map, 8, 8);
			Assert.Equal(1f, weights.W, 2);
		}

		var iceWeights = SampleAt(ice, 8, 8);
		Assert.Equal(1f, iceWeights.Z, 2);
	}

	[Fact]
	public void BuildPatchColors_IgnoresMapTilePainting()
	{
		var map = CreateFlatMap(TemperateWeights());
		foreach (var tile in map.Tiles)
			tile.MapTile = MapTileType.Mountain;

		var weights = SampleAt(map, 8, 8);

		Assert.True(weights.X > 0.9f, $"Map tile classification should not paint terrain, got {weights}.");
	}

	[Fact]
	public void BuildPatchColors_PacksWeightsIntoRgba()
	{
		var map = CreateFlatMap(TemperateWeights());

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
		var parameters = new WorldParameters { Seed = 1234, Size = 4 };
		var first = new WorldGenerator().Generate(parameters);
		var second = new WorldGenerator().Generate(parameters);

		var firstColors = TerrainSplatMapBuilder.BuildPatchColors(first, 0, 0, 32, 32, 17);
		var secondColors = TerrainSplatMapBuilder.BuildPatchColors(second, 0, 0, 32, 32, 17);

		Assert.Equal(firstColors, secondColors);
	}

	[Fact]
	public void BuildPatchColors_ReturnsRequestedResolutionWithNormalizedWeights()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 4 });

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
		var map = CreateFlatMap(new BiomeWeights());
		for (var y = 0; y < map.Height; y++)
			for (var x = 0; x < map.Width; x++)
				map[x, y].Height = 0.3f + 0.02f * x + 0.01f * y;

		const int resolution = 17;
		var left = TerrainSplatMapBuilder.BuildPatchColors(map, 0, 0, 8, 16, resolution);
		var right = TerrainSplatMapBuilder.BuildPatchColors(map, 8, 0, 16, 16, resolution);

		for (var row = 0; row < resolution; row++)
			Assert.Equal(left[row * resolution + resolution - 1], right[row * resolution]);
	}

	[Fact]
	public void BuildPatchColors_ProducesSmoothIntermediateTransitions()
	{
		var map = CreateFlatMap(TemperateWeights());
		for (var y = 0; y < map.Height; y++)
			for (var x = 0; x < map.Width; x++)
				map[x, y].Height = 0.33f + 0.0025f * x;

		var colors = TerrainSplatMapBuilder.BuildPatchColors(map, 0, 0, 16, 16, 65);

		var hasBlend = false;
		foreach (var color in colors)
		{
			var sand = color.A / 255f;
			if (sand > 0.05f && sand < 0.95f)
			{
				hasBlend = true;
				break;
			}
		}

		Assert.True(hasBlend, "Expected intermediate shoreline weights at sub-cell splat resolution.");
	}

	[Fact]
	public void BuildPatchColors_VariesWithinASingleHeightfieldTile()
	{
		var map = CreateFlatMap(TemperateWeights());
		for (var y = 0; y < map.Height; y++)
			for (var x = 0; x < map.Width; x++)
				map[x, y].Height = 0.3f + 0.02f * x;

		var colors = TerrainSplatMapBuilder.BuildPatchColors(map, 8, 8, 9, 9, 33);

		var minRock = 1f;
		var maxRock = 0f;
		foreach (var color in colors)
		{
			var rock = color.G / 255f;
			minRock = MathF.Min(minRock, rock);
			maxRock = MathF.Max(maxRock, rock);
		}

		Assert.True(maxRock - minRock > 0.05f, $"Expected sub-tile variation, got {minRock}..{maxRock}.");
	}

	[Fact]
	public void BuildPatchColors_ValidatesArguments()
	{
		var map = CreateFlatMap(TemperateWeights());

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
