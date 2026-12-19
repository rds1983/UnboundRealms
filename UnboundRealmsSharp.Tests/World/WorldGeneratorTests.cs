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
			Assert.Equal(ta.LakeId, tb.LakeId);
			Assert.Equal(ta.LakeSurfaceLevel, tb.LakeSurfaceLevel);
			Assert.Equal(ta.IsWaterfall, tb.IsWaterfall);
			Assert.Equal(ta.WaterfallDropMeters, tb.WaterfallDropMeters);
			Assert.Equal(ta.IsIce, tb.IsIce);
			Assert.Equal(ta.MapTile, tb.MapTile);
			Assert.Equal(ta.Region?.Id, tb.Region?.Id);
			Assert.Equal(ta.Region?.Name, tb.Region?.Name);
			Assert.Equal(ta.Region?.Theme, tb.Region?.Theme);
		}

		for (var lakeId = 0; lakeId < a.LakeCount; lakeId++)
		{
			Assert.Equal(a.GetLakeSize(lakeId), b.GetLakeSize(lakeId));
			Assert.Equal(a.GetLakeSurface(lakeId), b.GetLakeSurface(lakeId));
			Assert.Equal(a.GetLakeName(lakeId), b.GetLakeName(lakeId));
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
	public void Generate_NullParameters_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WorldGenerator().Generate(null!));
	}
}
