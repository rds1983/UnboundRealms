using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldMapTests
{
	[Fact]
	public void DefaultConstructor_CreatesExpectedDimensions()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 4 };

		var map = new WorldMap(parameters);

		var expected = parameters.Size * WorldMap.SamplesPerChunk + 1;
		Assert.Equal(expected, map.Width);
		Assert.Equal(expected, map.Height);
		Assert.Same(parameters, map.Parameters);
		Assert.Equal(expected * expected, map.Tiles.Count);
		Assert.Equal(parameters.WorldSizeMeters / (expected - 1), map.SpacingMeters);
		Assert.All(map.Tiles, tile => Assert.NotNull(tile));
	}

	[Fact]
	public void Indexer_MatchesRowMajorTiles()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 1 });

		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
			Assert.Same(map.Tiles[y * map.Width + x], map[x, y]);

		map[1, 1].Height = 0.75f;
		Assert.Equal(0.75f, map.Tiles[map.Width + 1].Height);
	}

	[Fact]
	public void TileDefaults_AreEmptyAndNonWater()
	{
		var tile = new Tile();

		Assert.Equal(0f, tile.Height);
		Assert.Null(tile.WaterBody);
		Assert.Null(tile.WaterBodyKind);
		Assert.Null(tile.Region);
	}

	[Fact]
	public void InvalidConstruction_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WorldMap(null!));
		Assert.Throws<ArgumentOutOfRangeException>(() => new WorldMap(new WorldParameters { Size = 0 }));
	}

	[Fact]
	public void InBounds_ChecksMapExtent()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 });
		var last = map.Width - 1;

		Assert.True(map.InBounds(0, 0));
		Assert.True(map.InBounds(last, last));
		Assert.False(map.InBounds(-1, 0));
		Assert.False(map.InBounds(map.Width, 1));
	}

	[Fact]
	public void WaterBodyMetadata_IsTracked()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 });

		Assert.Equal(0, map.WaterBodyCount);
		Assert.Equal(0, map.LakeCount);
		Assert.Equal(0, map.RiverCount);

		var lake = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 5, 1, 1, 2, 2);
		var ocean = map.AddWaterBody(WaterBodyKind.Ocean, 0.35f, 2, 0, 0, 1, 0);
		var river = map.AddWaterBody(WaterBodyKind.River, 0.5f, 3, 2, 2, 3, 3);
		var waterfall = map.AddWaterBody(WaterBodyKind.Waterfall, 0.5f, 1, 0, 0, 0, 0, 12.5f);
		var ice = map.AddWaterBody(WaterBodyKind.Ice, 0.35f, 4, 1, 0, 2, 1);

		Assert.Equal(0, lake.Id);
		Assert.Equal(1, ocean.Id);
		Assert.Equal(2, river.Id);
		Assert.Equal(3, waterfall.Id);
		Assert.Equal(4, ice.Id);
		Assert.Equal(5, map.WaterBodyCount);
		Assert.Equal(1, map.LakeCount);
		Assert.Equal(1, map.RiverCount);
		Assert.Same(lake, map.GetWaterBody(0));
		Assert.Same(ocean, map.GetWaterBody(1));
		Assert.Same(river, map.GetWaterBody(2));
		Assert.Same(waterfall, map.GetWaterBody(3));
		Assert.Same(ice, map.GetWaterBody(4));
		Assert.Same(lake, map.WaterBodies[0]);
		Assert.Equal(WaterBodyKind.Lake, lake.Kind);
		Assert.Equal(WaterBodyKind.Ocean, ocean.Kind);
		Assert.Equal(WaterBodyKind.River, river.Kind);
		Assert.Equal(WaterBodyKind.Waterfall, waterfall.Kind);
		Assert.Equal(WaterBodyKind.Ice, ice.Kind);
		Assert.Equal(12.5f, waterfall.WaterfallDropMeters);
		Assert.Equal(0f, lake.WaterfallDropMeters);
		Assert.Equal(0f, ice.WaterfallDropMeters);
		Assert.Equal(5, lake.SampleCount);
		Assert.Equal(0.6f, lake.SurfaceLevel);
		Assert.Equal(0.35f, ocean.SurfaceLevel);
		Assert.Equal(1, lake.MinX);
		Assert.Equal(2, lake.MaxX);
		Assert.Equal(1, lake.MinY);
		Assert.Equal(2, lake.MaxY);
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetWaterBody(5));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.AddWaterBody(WaterBodyKind.Lake, 0.5f, 0, 0, 0, 0, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.AddWaterBody(WaterBodyKind.Lake, float.NaN, 1, 0, 0, 0, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.AddWaterBody(WaterBodyKind.Waterfall, 0.5f, 1, 0, 0, 0, 0, -1f));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.AddWaterBody(WaterBodyKind.Waterfall, 0.5f, 1, 0, 0, 0, 0, float.NaN));

		map.ResetWaterBodies();
		Assert.Equal(0, map.WaterBodyCount);
		Assert.Equal(0, map.LakeCount);
		Assert.Equal(0, map.RiverCount);
	}

	[Fact]
	public void RegionMetadata_IsTracked()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 });

		Assert.Equal(0, map.RegionCount);
		Assert.Empty(map.Regions);

		var first = map.AddRegion(3);
		var second = map.AddRegion(1);

		Assert.Equal(2, map.RegionCount);
		Assert.Equal(0, first.Id);
		Assert.Equal(3, first.Size);
		Assert.Equal(1, second.Id);
		Assert.Equal(1, second.Size);
		Assert.Same(first, map.GetRegion(0));
		Assert.Same(second, map.GetRegion(1));
		Assert.Same(first, map.Regions[0]);
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetRegion(2));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.AddRegion(0));

		map.ResetRegions();
		Assert.Equal(0, map.RegionCount);
	}

	[Fact]
	public void RegionName_IsSetOnRegionAndAccessibleFromTile()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 });
		var region = map.AddRegion(1);

		Assert.False(region.HasName);
		Assert.Equal(string.Empty, region.Name);

		region.Name = "Falmarch";

		Assert.True(region.HasName);
		Assert.Equal("Falmarch", region.Name);

		map[1, 1].Region = region;
		Assert.Same(region, map[1, 1].Region);
		Assert.Equal("Falmarch", map[1, 1].Region!.Name);
		Assert.Null(map[0, 0].Region);
	}

	[Fact]
	public void NamesAndWaterBodyState_AreTracked()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 });
		var lake = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 1, 1, 1, 1);
		map[1, 1].WaterBody = lake;

		Assert.False(lake.HasName);
		Assert.Equal(string.Empty, lake.Name);
		lake.Name = "Lake Test";
		Assert.True(lake.HasName);
		Assert.Equal("Lake Test", lake.Name);

		var river = map.AddWaterBody(WaterBodyKind.River, 0.5f, 1, 0, 0, 0, 0);
		map[0, 0].WaterBody = river;
		river.Name = "Test River";

		Assert.True(river.HasName);
		Assert.Equal("Test River", river.Name);
		Assert.Equal("Test River", map.GetRiverNameAt(0, 0));
		Assert.Null(map.GetRiverNameAt(1, 0));
		Assert.Equal(WaterBodyKind.River, map[0, 0].WaterBodyKind);
		Assert.Null(map[1, 0].WaterBodyKind);
		Assert.Equal(1, map.RiverCount);

		Assert.Equal(WaterBodyKind.Lake, map[1, 1].WaterBodyKind);
		Assert.NotEqual(WaterBodyKind.Lake, map[0, 0].WaterBodyKind);

		map.ResetNames();
		Assert.False(lake.HasName);
		Assert.False(river.HasName);
		Assert.Null(map.GetRiverNameAt(0, 0));
		Assert.Equal(1, map.RiverCount);
	}

	[Fact]
	public void MapTileCount_Work()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 });

		map[0, 0].MapTile = MapTileType.River;
		map[1, 0].MapTile = MapTileType.River;
		map[0, 1].MapTile = MapTileType.Forest;

		Assert.Equal(2, map.Count(MapTileType.River));
		Assert.Equal(1, map.Count(MapTileType.Forest));
		Assert.Equal(0, map.Count(MapTileType.Water));
	}
}
