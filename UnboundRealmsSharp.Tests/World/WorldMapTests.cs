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
	public void CustomSize_IndexerMatchesRowMajorTiles()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = new WorldMap(parameters, 3, 2);

		Assert.Equal(3, map.Width);
		Assert.Equal(2, map.Height);
		Assert.Equal(6, map.Tiles.Count);

		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
			Assert.Same(map.Tiles[y * map.Width + x], map[x, y]);

		map[1, 1].Height = 0.75f;
		Assert.Equal(0.75f, map.Tiles[4].Height);
	}

	[Fact]
	public void TileDefaults_AreEmptyAndNonWater()
	{
		var tile = new Tile();

		Assert.Equal(0f, tile.Height);
		Assert.Equal(0f, tile.Slope);
		Assert.Equal(-1, tile.RiverDirection);
		Assert.Equal(-1, tile.RiverId);
		Assert.Equal(-1, tile.LakeId);
		Assert.Null(tile.Region);
		Assert.False(tile.IsLake);
		Assert.False(tile.IsRiver);
		Assert.False(tile.IsWaterfall);
		Assert.False(tile.IsIce);
	}

	[Fact]
	public void InvalidConstruction_Throws()
	{
		var parameters = new WorldParameters();

		Assert.Throws<ArgumentNullException>(() => new WorldMap(null!));
		Assert.Throws<ArgumentOutOfRangeException>(() => new WorldMap(new WorldParameters { Size = 0 }));
		Assert.Throws<ArgumentOutOfRangeException>(() => new WorldMap(parameters, 1, 2));
		Assert.Throws<ArgumentOutOfRangeException>(() => new WorldMap(parameters, 2, 1));
	}

	[Fact]
	public void InBounds_And_TryGetDownhill()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 }, 2, 2);

		Assert.True(map.InBounds(0, 0));
		Assert.True(map.InBounds(1, 1));
		Assert.False(map.InBounds(-1, 0));
		Assert.False(map.InBounds(2, 1));

		Assert.False(map.TryGetDownhill(0, 0, out var nx, out var ny));
		Assert.Equal(0, nx);
		Assert.Equal(0, ny);

		map[0, 0].RiverDirection = 7;
		Assert.True(map.TryGetDownhill(0, 0, out nx, out ny));
		Assert.Equal(1, nx);
		Assert.Equal(1, ny);

		map[1, 0].RiverDirection = 1;
		Assert.False(map.TryGetDownhill(1, 0, out _, out _));
	}

	[Fact]
	public void LakeMetadata_IsTracked()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 }, 4, 4);

		Assert.Equal(0, map.LakeCount);

		var first = map.AddLake(5, 0.6f);
		var second = map.AddLake(2, 0.7f);

		Assert.Equal(0, first);
		Assert.Equal(1, second);
		Assert.Equal(2, map.LakeCount);
		Assert.Equal(5, map.GetLakeSize(0));
		Assert.Equal(2, map.GetLakeSize(1));
		Assert.Equal(0.6f, map.GetLakeSurface(0));
		Assert.Equal(0.7f, map.GetLakeSurface(1));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetLakeSize(2));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetLakeSurface(2));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.AddLake(0, 0.5f));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.AddLake(1, float.NaN));

		map.ResetLakes();
		Assert.Equal(0, map.LakeCount);
	}

	[Fact]
	public void RegionMetadata_IsTracked()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 }, 2, 2);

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
	public void RegionNameAndTheme_AreSetOnRegionAndAccessibleFromTile()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 }, 2, 2);
		var region = map.AddRegion(1);

		Assert.False(region.HasName);
		Assert.Equal(string.Empty, region.Name);
		Assert.Equal(RegionTheme.Mixed, region.Theme);

		region.Name = "Falmarch";
		region.Theme = RegionTheme.Frozen;

		Assert.True(region.HasName);
		Assert.Equal("Falmarch", region.Name);
		Assert.Equal(RegionTheme.Frozen, region.Theme);

		map[1, 1].Region = region;
		Assert.Same(region, map[1, 1].Region);
		Assert.Equal("Falmarch", map[1, 1].Region!.Name);
		Assert.Equal(RegionTheme.Frozen, map[1, 1].Region!.Theme);
		Assert.Null(map[0, 0].Region);
	}

	[Fact]
	public void NamesAndLakeState_AreTracked()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 }, 2, 2);

		Assert.False(map.HasLakeName(0));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetLakeName(0));

		map.SetLakeName(0, "Lake Test");
		Assert.True(map.HasLakeName(0));
		Assert.Equal("Lake Test", map.GetLakeName(0));
		Assert.Equal("Lake Test", map.LakeNames[0]);
		Assert.Throws<ArgumentOutOfRangeException>(() => map.SetLakeName(-1, "Lake Bad"));
		Assert.Throws<ArgumentException>(() => map.SetLakeName(0, " "));

		map.SetRiverName(0, "Test River");
		Assert.True(map.HasRiverName(0));
		Assert.Equal("Test River", map.GetRiverName(0));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetRiverName(1));

		map[0, 0].RiverId = 0;
		map[1, 0].RiverId = -1;
		Assert.Equal("Test River", map.GetRiverNameAt(0, 0));
		Assert.Null(map.GetRiverNameAt(1, 0));

		map[1, 1].LakeId = 0;
		Assert.True(map[1, 1].IsLake);
		Assert.False(map[0, 0].IsLake);

		map.ResetNames();
		Assert.Equal(0, map.RiverCount);
		Assert.Empty(map.LakeNames);
		Assert.Empty(map.RiverNames);
	}

	[Fact]
	public void RiverStrength_And_MapTileCount_Work()
	{
		var map = new WorldMap(new WorldParameters { Size = 1 }, 2, 2);
		map.RiverThreshold = 10f;
		map[0, 0].IsRiver = true;
		map[0, 0].RiverFlow = 20f;
		map[0, 1].IsRiver = false;
		map[0, 1].RiverFlow = 100f;

		Assert.Equal(0.25f, map.GetRiverStrength(0, 0), 4);
		Assert.Equal(0f, map.GetRiverStrength(0, 1));

		map[0, 0].MapTile = MapTileType.River;
		map[1, 0].MapTile = MapTileType.River;
		map[0, 1].MapTile = MapTileType.Forest;

		Assert.Equal(2, map.Count(MapTileType.River));
		Assert.Equal(1, map.Count(MapTileType.Forest));
		Assert.Equal(0, map.Count(MapTileType.Water));
	}
}
