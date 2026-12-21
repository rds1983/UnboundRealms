using System.Text.RegularExpressions;
using UnboundRealms.World;

namespace UnboundRealms.Tests.World;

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
		var map = new WorldMap(new WorldParameters { Seed = seed, Size = 17 });
		map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 0, 0, 0, 0);
		map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 0, 0, 0, 0);
		map.AddRegion(1);
		map.AddRegion(1);
		return map;
	}

	[Fact]
	public void RegionNames_AreAssigned()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 17 });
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
			Assert.True(unique.Add(region.Name));
		}

		Assert.Same(region0, map[0, 0].Region);
		Assert.Equal(region0.Name, map[0, 0].Region!.Name);
		Assert.Null(map[0, 1].Region);
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetRegion(3));
	}

	[Fact]
	public void SnowDominantRegion_UsesFrozenNameTheme()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 17 });
		var region = map.AddRegion(map.Tiles.Count);
		foreach (var tile in map.Tiles)
		{
			tile.Region = region;
			tile.Biome = BiomeType.Ice;
			tile.MapTile = MapTileType.Snow;
		}

		new WorldNaming().Assign(map);

		Assert.True(FrozenSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
		Assert.False(WoodlandSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
	}

	[Fact]
	public void DesertDominantRegion_UsesAridNameTheme()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 17 });
		var region = map.AddRegion(map.Tiles.Count);
		foreach (var tile in map.Tiles)
		{
			tile.Region = region;
			tile.Biome = BiomeType.Desert;
			tile.MapTile = MapTileType.Desert;
		}

		new WorldNaming().Assign(map);

		Assert.True(AridSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
		Assert.False(WoodlandSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
	}

	[Fact]
	public void WoodlandDominantRegion_UsesWoodlandNameTheme()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 17 });
		var region = map.AddRegion(map.Tiles.Count);
		foreach (var tile in map.Tiles)
		{
			tile.Region = region;
			tile.Biome = BiomeType.Woodland;
			tile.MapTile = MapTileType.Forest;
		}

		new WorldNaming().Assign(map);

		Assert.True(WoodlandSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
	}

	[Fact]
	public void HalfFrozenRegion_UsesFrozenNameTheme()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 17 });
		var region = map.AddRegion(map.Tiles.Count);
		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
		{
			var tile = map[x, y];
			tile.Region = region;
			if (y < 9)
			{
				tile.Biome = BiomeType.Ice;
				tile.MapTile = MapTileType.Snow;
			}
			else
			{
				tile.Biome = BiomeType.Woodland;
				tile.MapTile = MapTileType.Forest;
			}
		}

		new WorldNaming().Assign(map);

		Assert.True(FrozenSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
	}

	[Fact]
	public void LakeNames_AreAssignedPerLake()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 17 });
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

		Assert.Equal(2, a.RegionCount);
		Assert.Equal(a.WaterBodyCount, b.WaterBodyCount);
		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
			Assert.Equal(a[x, y].WaterBody?.Id, b[x, y].WaterBody?.Id);

		for (var i = 0; i < a.WaterBodies.Count; i++)
		{
			var bodyA = a.WaterBodies[i];
			var bodyB = b.WaterBodies[i];
			Assert.Equal(bodyA.Name, bodyB.Name);
			if (bodyA.Kind == WaterBodyKind.Lake)
				Assert.StartsWith("Lake ", bodyA.Name);
			else
				Assert.False(bodyA.HasName);
		}

		for (var regionId = 0; regionId < a.RegionCount; regionId++)
			Assert.Equal(a.GetRegion(regionId).Name, b.GetRegion(regionId).Name);

		var allSame = true;
		for (var regionId = 0; regionId < a.RegionCount && allSame; regionId++)
			allSame = a.GetRegion(regionId).Name == c.GetRegion(regionId).Name;
		for (var i = 0; i < a.WaterBodies.Count && allSame; i++)
			allSame = a.WaterBodies[i].Name == c.WaterBodies[i].Name;

		Assert.False(allSame);
	}

	[Fact]
	public void GeneratedWorld_AssignsRegionAndLakeNames()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 513 });

		Assert.Equal(map.RegionCount, map.Regions.Count);
		Assert.Equal(map.RegionCount, map.Regions.Count(r => r.HasName));
		Assert.True(map.RegionCount > 0);
		Assert.True(map.WaterBodyCount > 0);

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
			if (tile.WaterBodyKind == WaterBodyKind.Ice ||
				tile.MapTile is MapTileType.Ice or MapTileType.Snow ||
				tile.Biome == BiomeType.Ice)
			{
				regionFrozen[region.Id]++;
			}
		}

		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			if (regionTotals[regionId] > 0 && regionFrozen[regionId] * 2 >= regionTotals[regionId])
			{
				var region = map.GetRegion(regionId);
				Assert.False(WoodlandSuffixes.Any(s => region.Name.EndsWith(s, StringComparison.Ordinal)), region.Name);
			}
		}

		foreach (var body in map.WaterBodies)
		{
			if (body.Kind == WaterBodyKind.Lake)
			{
				Assert.StartsWith("Lake ", body.Name);
				Assert.True(body.HasName);
			}
			else
			{
				Assert.False(body.HasName);
			}
		}

		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
		{
			var tile = map[x, y];
			if (tile.Region is not null)
			{
				Assert.True(tile.Region.HasName);
				Assert.Equal(tile.Region, map.GetRegion(tile.Region.Id));
			}
		}
	}

	[Fact]
	public void Assign_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new WorldNaming().Assign(null!));
	}
}
