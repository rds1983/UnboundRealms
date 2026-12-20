using System.Text.RegularExpressions;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldNamingTests
{
	private static readonly string[] FrozenSuffixes =
	[
		"hold", "fell", "helm", "reach", "march", "gard", "heim", "watch", "crest", "ridge",
		"peak", "stone", "spire", "tarn", "barrow", "garth", "holm", "veil", "shield", "wall", "cairn"
	];

	private static readonly string[] WoodlandSuffixes =
	[
		"wood", "glen", "vale", "hollow", "haven", "field", "grove", "thicket", "dell",
		"copse", "bough", "shade", "glade", "dale"
	];

	private static readonly string[] AridSuffixes =
	[
		"waste", "reach", "barrens", "dunes", "crag", "mesa", "strand", "delve", "spire",
		"cairn", "barrow", "rock", "scar", "expanse", "rift", "pass", "march", "shore", "flats"
	];

	private static WorldMap CreateNamingMap(int seed)
	{
		var map = new WorldMap(new WorldParameters { Seed = seed, Size = 1 }, 3, 3);
		map.Tiles[0].IsRiver = true;
		map.Tiles[1].IsRiver = true;
		map.Tiles[8].IsRiver = true;
		map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 0, 0, 0, 0);
		map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 0, 0, 0, 0);
		map.AddRegion(1);
		map.AddRegion(1);
		return map;
	}

	[Fact]
	public void RegionNamesAndThemes_AreAssigned()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 1 }, 3, 3);
		var region0 = map.AddRegion(1);
		var region1 = map.AddRegion(1);
		var region2 = map.AddRegion(1);
		map[0, 0].Region = region0;
		map[1, 1].Region = region1;
		map[2, 2].Region = region2;

		new WorldNaming().Assign(map);

		Assert.Equal(3, map.RegionCount);
		Assert.Equal(3, map.Regions.Count);

		var unique = new HashSet<string>();
		var regex = new Regex("^[A-Z][a-z]+$");
		for (var regionId = 0; regionId < 3; regionId++)
		{
			var region = map.GetRegion(regionId);
			Assert.Matches(regex, region.Name);
			Assert.True(region.HasName);
			Assert.Equal(RegionTheme.Mixed, region.Theme);
			Assert.True(unique.Add(region.Name));
		}

		Assert.Same(region0, map[0, 0].Region);
		Assert.Equal(region0.Name, map[0, 0].Region!.Name);
		Assert.Equal(RegionTheme.Mixed, map[0, 0].Region!.Theme);
		Assert.Null(map[0, 1].Region);
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetRegion(3));
	}

	[Fact]
	public void SnowDominantRegion_UsesFrozenNameTheme()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 1 }, 5, 5);
		var region = map.AddRegion(25);
		foreach (var tile in map.Tiles)
		{
			tile.Region = region;
			tile.Biome = BiomeType.Snow;
			tile.MapTile = MapTileType.Snow;
		}

		new WorldNaming().Assign(map);

		Assert.Equal(RegionTheme.Frozen, region.Theme);
		Assert.Equal(RegionTheme.Frozen, map[0, 0].Region!.Theme);
		Assert.True(FrozenSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
		Assert.False(WoodlandSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
	}

	[Fact]
	public void DesertDominantRegion_UsesAridNameTheme()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 1 }, 5, 5);
		var region = map.AddRegion(25);
		foreach (var tile in map.Tiles)
		{
			tile.Region = region;
			tile.Biome = BiomeType.Desert;
			tile.MapTile = MapTileType.Desert;
		}

		new WorldNaming().Assign(map);

		Assert.Equal(RegionTheme.Arid, region.Theme);
		Assert.Equal(RegionTheme.Arid, map[0, 0].Region!.Theme);
		Assert.True(AridSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
		Assert.False(WoodlandSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
	}

	[Fact]
	public void WoodlandDominantRegion_UsesWoodlandNameTheme()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 1 }, 5, 5);
		var region = map.AddRegion(25);
		foreach (var tile in map.Tiles)
		{
			tile.Region = region;
			tile.Biome = BiomeType.Forest;
			tile.MapTile = MapTileType.Forest;
		}

		new WorldNaming().Assign(map);

		Assert.Equal(RegionTheme.Woodland, region.Theme);
		Assert.True(WoodlandSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
	}

	[Fact]
	public void HalfFrozenRegion_UsesFrozenNameTheme()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 1 }, 4, 4);
		var region = map.AddRegion(16);
		for (var y = 0; y < 4; y++)
		for (var x = 0; x < 4; x++)
		{
			var tile = map[x, y];
			tile.Region = region;
			if (y < 2)
			{
				tile.Biome = BiomeType.Snow;
				tile.MapTile = MapTileType.Snow;
			}
			else
			{
				tile.Biome = BiomeType.Forest;
				tile.MapTile = MapTileType.Forest;
			}
		}

		new WorldNaming().Assign(map);

		Assert.Equal(RegionTheme.Frozen, region.Theme);
		Assert.True(FrozenSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
	}

	[Fact]
	public void RiverComponents_AreLabeledAndNamed()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 1 }, 5, 5);
		foreach (var index in new[] { 0, 1, 5, 12, 13, 14, 24 })
			map.Tiles[index].IsRiver = true;

		new WorldNaming().Assign(map);

		Assert.Equal(3, map.RiverCount);
		Assert.Equal(map.GetRiverNameAt(0, 0), map.GetRiverNameAt(1, 0));
		Assert.Equal(map.GetRiverNameAt(0, 0), map.GetRiverNameAt(0, 1));
		Assert.Equal(map.GetRiverNameAt(2, 2), map.GetRiverNameAt(4, 2));
		Assert.NotEqual(map.GetRiverNameAt(0, 0), map.GetRiverNameAt(2, 2));
		Assert.NotEqual(map.GetRiverNameAt(0, 0), map.GetRiverNameAt(4, 4));
		Assert.Null(map.GetRiverNameAt(1, 1));
		Assert.Equal(-1, map[1, 1].RiverId);

		var unique = new HashSet<string>();
		for (var riverId = 0; riverId < map.RiverCount; riverId++)
		{
			var name = map.GetRiverName(riverId);
			Assert.EndsWith(" River", name);
			Assert.True(unique.Add(name));
			Assert.True(map.HasRiverName(riverId));
		}

		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetRiverName(map.RiverCount));
	}

	[Fact]
	public void LakeNames_AreAssignedPerLake()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 1 }, 2, 2);
		var first = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 0, 0, 0, 0);
		var second = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 1, 1, 1, 1);
		var ocean = map.AddWaterBody(WaterBodyKind.Ocean, 0.35f, 1, 0, 1, 0, 1);

		new WorldNaming().Assign(map);

		Assert.Equal(2, map.LakeCount);
		Assert.Equal(3, map.WaterBodyCount);

		var unique = new HashSet<string>();
		foreach (var lake in new[] { first, second })
		{
			var name = lake.Name;
			Assert.StartsWith("Lake ", name);
			Assert.True(unique.Add(name));
			Assert.True(lake.HasName);
		}

		Assert.False(ocean.HasName);
		Assert.Equal(0, map.RiverCount);
	}

	[Fact]
	public void SameSeed_IsDeterministicAndDifferentSeed_ChangesNames()
	{
		var a = CreateNamingMap(55);
		new WorldNaming().Assign(a);
		var b = CreateNamingMap(55);
		new WorldNaming().Assign(b);
		var c = CreateNamingMap(56);
		new WorldNaming().Assign(c);

		Assert.Equal(a.RiverCount, b.RiverCount);
		Assert.Equal(2, a.RegionCount);
		for (var y = 0; y < 3; y++)
		for (var x = 0; x < 3; x++)
		{
			Assert.Equal(a[x, y].RiverId, b[x, y].RiverId);
			Assert.Equal(a.GetRiverNameAt(x, y), b.GetRiverNameAt(x, y));
		}

		for (var i = 0; i < 2; i++)
		{
			Assert.Equal(a.WaterBodies[i].Name, b.WaterBodies[i].Name);
			Assert.StartsWith("Lake ", a.WaterBodies[i].Name);
		}
		for (var regionId = 0; regionId < a.RegionCount; regionId++)
		{
			Assert.Equal(a.GetRegion(regionId).Name, b.GetRegion(regionId).Name);
			Assert.Equal(a.GetRegion(regionId).Theme, b.GetRegion(regionId).Theme);
		}

		var allSame = true;
		for (var regionId = 0; regionId < a.RegionCount && allSame; regionId++)
			allSame = a.GetRegion(regionId).Name == c.GetRegion(regionId).Name;
		for (var i = 0; i < 2 && allSame; i++)
			allSame = a.WaterBodies[i].Name == c.WaterBodies[i].Name;
		for (var riverId = 0; riverId < a.RiverCount && allSame; riverId++)
			allSame = a.GetRiverName(riverId) == c.GetRiverName(riverId);

		Assert.False(allSame);
	}

	[Fact]
	public void GeneratedWorld_AssignsRegionLakeAndRiverNames()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 32 });

		Assert.Equal(map.RegionCount, map.Regions.Count);
		Assert.Equal(map.RegionCount, map.Regions.Count(r => r.HasName));
		Assert.True(map.RegionCount > 0);
		Assert.True(map.WaterBodyCount > 0);
		Assert.True(map.RiverCount > 0);

		var regionNames = new HashSet<string>();
		var regionRegex = new Regex("^[A-Z][a-z]+$");
		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			var region = map.GetRegion(regionId);
			Assert.Matches(regionRegex, region.Name);
			Assert.True(region.HasName);
			Assert.True(regionNames.Add(region.Name));
		}

		var regionTotals = new int[map.RegionCount];
		var regionFrozen = new int[map.RegionCount];
		foreach (var tile in map.Tiles)
		{
			var region = tile.Region;
			if (region is null)
				continue;

			regionTotals[region.Id]++;
			if (tile.IsIce ||
				tile.MapTile is MapTileType.Ice or MapTileType.Snow ||
				tile.Biome is BiomeType.Snow or BiomeType.Ice)
			{
				regionFrozen[region.Id]++;
			}
		}

		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			if (regionTotals[regionId] > 0 && regionFrozen[regionId] * 2 >= regionTotals[regionId])
			{
				var region = map.GetRegion(regionId);
				Assert.Equal(RegionTheme.Frozen, region.Theme);
				Assert.False(WoodlandSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
			}
		}

		var lakeNames = new HashSet<string>();
		foreach (var body in map.WaterBodies)
		{
			if (body.Kind != WaterBodyKind.Lake)
			{
				Assert.False(body.HasName);
				continue;
			}

			Assert.StartsWith("Lake ", body.Name);
			Assert.True(lakeNames.Add(body.Name));
		}

		var riverNames = new HashSet<string>();
		for (var riverId = 0; riverId < map.RiverCount; riverId++)
		{
			var name = map.GetRiverName(riverId);
			Assert.EndsWith(" River", name);
			Assert.True(riverNames.Add(name));
		}

		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
		{
			var tile = map[x, y];
			if (tile.Region is not null)
			{
				Assert.True(tile.Region.HasName);
				Assert.Equal(tile.Region, map.GetRegion(tile.Region.Id));
				Assert.False(string.IsNullOrWhiteSpace(tile.Region.Theme.ToString()));
			}

			if (tile.IsRiver)
			{
				Assert.True(tile.RiverId >= 0);
				Assert.NotNull(map.GetRiverNameAt(x, y));
			}
			else
			{
				Assert.Equal(-1, tile.RiverId);
			}
		}
	}

	[Fact]
	public void Assign_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WorldNaming().Assign(null!));
	}
}
