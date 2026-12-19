using System.Text.RegularExpressions;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldNamingTests
{
	private static WorldMap CreateNamingMap(int seed)
	{
		var map = new WorldMap(new WorldParameters { Seed = seed, Size = 1 }, 3, 3);
		map.Tiles[0].IsRiver = true;
		map.Tiles[1].IsRiver = true;
		map.Tiles[8].IsRiver = true;
		map.AddLake(1, 0.6f);
		map.AddLake(1, 0.6f);
		map.AddRegion(1);
		map.AddRegion(1);
		return map;
	}

	[Fact]
	public void RegionNames_AreAssigned()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 1 }, 3, 3);
		map.AddRegion(1);
		map.AddRegion(1);
		map.AddRegion(1);
		map[0, 0].RegionId = 0;
		map[1, 1].RegionId = 1;
		map[2, 2].RegionId = 2;

		new WorldNaming().Assign(map);

		Assert.Equal(3, map.RegionCount);
		Assert.Equal(3, map.RegionNames.Count);

		var unique = new HashSet<string>();
		var regex = new Regex("^[A-Z][a-z]+$");
		for (var regionId = 0; regionId < 3; regionId++)
		{
			var name = map.GetRegionName(regionId);
			Assert.Matches(regex, name);
			Assert.True(unique.Add(name));
			Assert.True(map.HasRegionName(regionId));
		}

		Assert.Equal(map.GetRegionName(0), map.GetRegionNameAt(0, 0));
		Assert.Null(map.GetRegionNameAt(0, 1));
		Assert.False(map.HasRegionName(3));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetRegionName(3));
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
		map.AddLake(1, 0.6f);
		map.AddLake(1, 0.6f);

		new WorldNaming().Assign(map);

		Assert.Equal(2, map.LakeCount);
		Assert.Equal(2, map.LakeNames.Count);

		var unique = new HashSet<string>();
		for (var lakeId = 0; lakeId < 2; lakeId++)
		{
			var name = map.GetLakeName(lakeId);
			Assert.StartsWith("Lake ", name);
			Assert.True(unique.Add(name));
			Assert.True(map.HasLakeName(lakeId));
		}

		Assert.False(map.HasLakeName(2));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetLakeName(2));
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

		for (var lakeId = 0; lakeId < 2; lakeId++)
			Assert.Equal(a.GetLakeName(lakeId), b.GetLakeName(lakeId));
		for (var regionId = 0; regionId < a.RegionCount; regionId++)
			Assert.Equal(a.GetRegionName(regionId), b.GetRegionName(regionId));

		var allSame = true;
		for (var regionId = 0; regionId < a.RegionCount && allSame; regionId++)
			allSame = a.GetRegionName(regionId) == c.GetRegionName(regionId);
		for (var lakeId = 0; lakeId < 2 && allSame; lakeId++)
			allSame = a.GetLakeName(lakeId) == c.GetLakeName(lakeId);
		for (var riverId = 0; riverId < a.RiverCount && allSame; riverId++)
			allSame = a.GetRiverName(riverId) == c.GetRiverName(riverId);

		Assert.False(allSame);
	}

	[Fact]
	public void GeneratedWorld_AssignsRegionLakeAndRiverNames()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 8 });

		Assert.Equal(map.RegionCount, map.RegionNames.Count);
		Assert.True(map.RegionCount > 0);
		Assert.Equal(map.LakeCount, map.LakeNames.Count);
		Assert.True(map.RiverCount > 0);

		var regionNames = new HashSet<string>();
		var regionRegex = new Regex("^[A-Z][a-z]+$");
		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			var name = map.GetRegionName(regionId);
			Assert.Matches(regionRegex, name);
			Assert.True(regionNames.Add(name));
		}

		var lakeNames = new HashSet<string>();
		for (var lakeId = 0; lakeId < map.LakeCount; lakeId++)
		{
			var name = map.GetLakeName(lakeId);
			Assert.StartsWith("Lake ", name);
			Assert.True(lakeNames.Add(name));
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
			if (tile.RegionId >= 0)
				Assert.NotNull(map.GetRegionNameAt(x, y));
			else
				Assert.Null(map.GetRegionNameAt(x, y));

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
