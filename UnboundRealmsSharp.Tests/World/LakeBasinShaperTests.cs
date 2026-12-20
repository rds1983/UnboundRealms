using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class LakeBasinShaperTests
{
	private static WorldMap CreateFlatMap(int seed, int width = 65, int height = 65, float heightValue = 0.6f)
	{
		var parameters = new WorldParameters { Seed = seed, Size = 64, WaterLevel = 0.35f };
		return WorldTestHelpers.CreateFlatMap(parameters, width, height, heightValue);
	}

	[Fact]
	public void Shaper_CarvesDeterministicBasins()
	{
		var a = CreateFlatMap(1234);
		var b = CreateFlatMap(1234);
		new LakeBasinShaper().Generate(a);
		new LakeBasinShaper().Generate(b);

		var lowered = 0;
		for (var i = 0; i < a.Tiles.Count; i++)
		{
			Assert.Equal(a.Tiles[i].Height, b.Tiles[i].Height);
			if (a.Tiles[i].Height < 0.6f)
				lowered++;
		}

		Assert.True(lowered > 0, "Expected the shaper to carve at least one basin.");
	}

	[Fact]
	public void Shaper_CreatesEnclosedBasinsAboveWaterLevel()
	{
		var map = CreateFlatMap(1234);
		new LakeBasinShaper().Generate(map);
		var waterLevel = map.Parameters.WaterLevel;

		var lowered = false;
		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
		{
			var height = map[x, y].Height;
			if (height < 0.6f)
			{
				lowered = true;
				Assert.True(height > waterLevel + 0.02f, $"Basin floor at ({x}, {y}) is too close to water level: {height}.");
			}
		}

		Assert.True(lowered);
	}

	[Fact]
	public void ShapedBasin_FormsLakeAfterLakeGenerator()
	{
		var map = CreateFlatMap(1234);
		new LakeBasinShaper().Generate(map);
		new LakeGenerator().Generate(map);

		Assert.True(map.LakeCount > 0, "Expected shaped basins to classify as lakes.");
		Assert.Contains(map.WaterBodies, body => body.Kind == WaterBodyKind.Lake && body.SampleCount * map.SpacingMeters * map.SpacingMeters >= LakeGenerator.DefaultMinLakeArea);
	}

	[Fact]
	public void DifferentSeeds_PlaceBasinsDifferently()
	{
		var a = CreateFlatMap(1);
		var b = CreateFlatMap(2);
		new LakeBasinShaper().Generate(a);
		new LakeBasinShaper().Generate(b);

		var anyDifferent = false;
		for (var i = 0; i < a.Tiles.Count && !anyDifferent; i++)
			anyDifferent = a.Tiles[i].Height != b.Tiles[i].Height;
		Assert.True(anyDifferent);
	}

	[Fact]
	public void Shaper_AvoidsOceanLevelTerrain()
	{
		var map = CreateFlatMap(1234, heightValue: 0.3f);
		new LakeBasinShaper().Generate(map);

		foreach (var tile in map.Tiles)
			Assert.Equal(0.3f, tile.Height);
	}

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new LakeBasinShaper().Generate(null!));
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-0.1f)]
	[InlineData(float.NaN)]
	public void InvalidMinRadiusFraction_Throws(float value)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new LakeBasinShaper(minRadiusFraction: value));
	}

	[Theory]
	[InlineData(0.9f)]
	[InlineData(0.03f)]
	[InlineData(float.NaN)]
	public void InvalidMaxRadiusFraction_Throws(float value)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new LakeBasinShaper(maxRadiusFraction: value));
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-0.01f)]
	[InlineData(0.6f)]
	[InlineData(float.NaN)]
	public void InvalidDepth_Throws(float value)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new LakeBasinShaper(minDepth: value));
		Assert.Throws<ArgumentOutOfRangeException>(() => new LakeBasinShaper(maxDepth: value));
	}
}
