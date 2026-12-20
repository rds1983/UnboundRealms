using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldGeneratorTests
{
	[Fact]
	public void SameSeed_ProducesIdenticalWorld()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 8 };
		var a = new WorldGenerator().Generate(parameters);
		var b = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 8 });

		Assert.Equal(a.Width, b.Width);
		Assert.Equal(a.Height, b.Height);
		Assert.Equal(a.Tiles.Count, b.Tiles.Count);
		Assert.Equal(a.LakeCount, b.LakeCount);
		Assert.Equal(a.WaterBodyCount, b.WaterBodyCount);
		Assert.Equal(a.RegionCount, b.RegionCount);
		Assert.Equal(a.RiverCount, b.RiverCount);
		Assert.Equal(a.ChunkCount, b.ChunkCount);

		for (var i = 0; i < a.Tiles.Count; i++)
		{
			var ta = a.Tiles[i];
			var tb = b.Tiles[i];
			Assert.Equal(ta.Height, tb.Height);
			Assert.Equal(ta.Slope, tb.Slope);
			Assert.Equal(ta.Biome, tb.Biome);
			Assert.Equal(ta.RiverFlow, tb.RiverFlow);
			Assert.Equal(ta.IsRiver, tb.IsRiver);
			Assert.Equal(ta.RiverDirection, tb.RiverDirection);
			Assert.Equal(ta.RiverId, tb.RiverId);
			Assert.Equal(ta.WaterBody?.Id, tb.WaterBody?.Id);
			Assert.Equal(ta.WaterBody?.Kind, tb.WaterBody?.Kind);
			Assert.Equal(ta.IsWaterfall, tb.IsWaterfall);
			Assert.Equal(ta.WaterfallDropMeters, tb.WaterfallDropMeters);
			Assert.Equal(ta.IsIce, tb.IsIce);
			Assert.Equal(ta.MapTile, tb.MapTile);
			Assert.Equal(ta.Region?.Id, tb.Region?.Id);
			Assert.Equal(ta.Region?.Name, tb.Region?.Name);
			Assert.Equal(ta.Region?.Theme, tb.Region?.Theme);
		}

		for (var bodyId = 0; bodyId < a.WaterBodyCount; bodyId++)
		{
			var ba = a.WaterBodies[bodyId];
			var bb = b.WaterBodies[bodyId];
			Assert.Equal(ba.Id, bb.Id);
			Assert.Equal(ba.Kind, bb.Kind);
			Assert.Equal(ba.SurfaceLevel, bb.SurfaceLevel);
			Assert.Equal(ba.SampleCount, bb.SampleCount);
			Assert.Equal(ba.MinX, bb.MinX);
			Assert.Equal(ba.MinY, bb.MinY);
			Assert.Equal(ba.MaxX, bb.MaxX);
			Assert.Equal(ba.MaxY, bb.MaxY);
			Assert.Equal(ba.Name, bb.Name);
		}

		for (var regionId = 0; regionId < a.RegionCount; regionId++)
		{
			Assert.Equal(a.GetRegion(regionId).Size, b.GetRegion(regionId).Size);
			Assert.Equal(a.GetRegion(regionId).Name, b.GetRegion(regionId).Name);
			Assert.Equal(a.GetRegion(regionId).Theme, b.GetRegion(regionId).Theme);
		}

		for (var riverId = 0; riverId < a.RiverCount; riverId++)
			Assert.Equal(a.GetRiverName(riverId), b.GetRiverName(riverId));
	}

	[Fact]
	public void DifferentSeed_ProducesDifferentWorld()
	{
		var a = new WorldGenerator().Generate(new WorldParameters { Seed = 1, Size = 8 });
		var b = new WorldGenerator().Generate(new WorldParameters { Seed = 2, Size = 8 });

		var anyDifferent = false;
		for (var i = 0; i < a.Tiles.Count && !anyDifferent; i++)
		{
			anyDifferent = a.Tiles[i].Height != b.Tiles[i].Height ||
				a.Tiles[i].Biome != b.Tiles[i].Biome ||
				a.Tiles[i].MapTile != b.Tiles[i].MapTile;
		}

		Assert.True(anyDifferent);
	}

	[Fact]
	public void Generate_ReportsIncreasingStageProgress()
	{
		var updates = new List<WorldGenerationProgress>();

		new WorldGenerator().Generate(
			new WorldParameters { Seed = 77, Size = 2 },
			updates.Add);

		Assert.NotEmpty(updates);
		Assert.Equal("Climate maps", updates[0].Stage);
		Assert.Equal("Naming", updates[^1].Stage);
		Assert.Equal(1, updates[0].Step);
		Assert.Equal(updates[0].TotalSteps, updates[^1].Step);
		for (var i = 0; i < updates.Count; i++)
		{
			Assert.Equal(i + 1, updates[i].Step);
			Assert.Equal(updates.Count, updates[i].TotalSteps);
			Assert.True(updates[i].Fraction > 0f && updates[i].Fraction <= 1f);
			if (i > 0)
			{
				Assert.True(updates[i].Fraction > updates[i - 1].Fraction);
				Assert.NotEqual(updates[i].Stage, updates[i - 1].Stage);
			}
		}
	}

	[Fact]
	public void Generate_NullParameters_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WorldGenerator().Generate(null!));
	}
}
