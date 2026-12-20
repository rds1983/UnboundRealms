using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class RegionPartitionerTests
{
	private static WorldMap BuildWorldMap(WorldParameters parameters)
	{
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		new LakeGenerator().Generate(map);
		return map;
	}

	private static bool IsLand(Tile tile, float waterLevel) => tile.IsInlandWater || tile.Height > waterLevel;

	private static int CountRegionCells(WorldMap map, int regionId) => map.Tiles.Count(t => t.Region?.Id == regionId);

	private static bool IsRegionConnected(WorldMap map, int regionId)
	{
		var startIndex = -1;
		for (var i = 0; i < map.Tiles.Count; i++)
		{
			if (map.Tiles[i].Region?.Id == regionId)
			{
				startIndex = i;
				break;
			}
		}

		if (startIndex < 0)
			return false;

		var visited = new HashSet<int>();
		var queue = new Queue<int>();
		visited.Add(startIndex);
		queue.Enqueue(startIndex);

		while (queue.Count > 0)
		{
			var index = queue.Dequeue();
			var x = index % map.Width;
			var y = index / map.Width;

			for (var dy = -1; dy <= 1; dy++)
			{
				for (var dx = -1; dx <= 1; dx++)
				{
					if (dx == 0 && dy == 0)
						continue;

					var nx = x + dx;
					var ny = y + dy;
					if (!map.InBounds(nx, ny))
						continue;

					var neighborIndex = ny * map.Width + nx;
					if (map.Tiles[neighborIndex].Region?.Id != regionId || !visited.Add(neighborIndex))
						continue;

					queue.Enqueue(neighborIndex);
				}
			}
		}

		return visited.Count == CountRegionCells(map, regionId);
	}

	[Fact]
	public void SameSeed_ProducesIdenticalRegions()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 8 };
		var a = BuildWorldMap(parameters);
		var b = BuildWorldMap(new WorldParameters { Seed = 1234, Size = 8 });
		new RegionPartitioner().Generate(a);
		new RegionPartitioner().Generate(b);

		Assert.Equal(a.RegionCount, b.RegionCount);
		for (var regionId = 0; regionId < a.RegionCount; regionId++)
		{
			Assert.Equal(a.GetRegion(regionId).Id, regionId);
			Assert.Equal(a.GetRegion(regionId).Size, b.GetRegion(regionId).Size);
		}

		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
			Assert.Equal(a[x, y].Region?.Id, b[x, y].Region?.Id);
	}

	[Fact]
	public void GeneratedWorld_PartitionsAllLandIntoRegions()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 8 };
		var map = new WorldGenerator().Generate(parameters);

		Assert.True(map.RegionCount > 0);

		var landCells = 0;
		foreach (var tile in map.Tiles)
		{
			if (IsLand(tile, parameters.WaterLevel))
			{
				landCells++;
				Assert.NotNull(tile.Region);
				Assert.InRange(tile.Region!.Id, 0, map.RegionCount - 1);
			}
			else
			{
				Assert.Null(tile.Region);
			}
		}

		var totalSize = 0;
		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			var region = map.GetRegion(regionId);
			Assert.Equal(regionId, region.Id);
			Assert.True(region.Size > 0);
			Assert.Equal(region.Size, CountRegionCells(map, regionId));
			totalSize += region.Size;
		}

		Assert.Equal(landCells, totalSize);
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetRegion(map.RegionCount));
	}

	[Fact]
	public void DesiredRegionCount_IsRespectedOnConnectedLand()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 4, WaterLevel = 0.35f };

		var map = WorldTestHelpers.CreateFlatMap(parameters, 20, 20, 0.5f);
		new RegionPartitioner(5).Generate(map);

		Assert.Equal(5, map.RegionCount);
		Assert.All(map.Tiles, tile =>
		{
			Assert.NotNull(tile.Region);
			Assert.InRange(tile.Region!.Id, 0, 4);
		});

		var totalSize = 0;
		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			var size = map.GetRegion(regionId).Size;
			Assert.True(size > 0);
			Assert.True(IsRegionConnected(map, regionId));
			totalSize += size;
		}

		Assert.Equal(map.Tiles.Count, totalSize);

		var single = WorldTestHelpers.CreateFlatMap(parameters, 20, 20, 0.5f);
		new RegionPartitioner(1).Generate(single);
		Assert.Equal(1, single.RegionCount);
	}

	[Fact]
	public void BalancedRegions_HaveEqualSizesAndRemainConnected()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 4, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 40, 40, 0.5f);

		new RegionPartitioner(4).Generate(map);

		Assert.Equal(4, map.RegionCount);
		Assert.All(map.Tiles, tile => Assert.NotNull(tile.Region));
		var sizes = new int[map.RegionCount];
		for (var i = 0; i < map.RegionCount; i++)
		{
			sizes[i] = map.GetRegion(i).Size;
			Assert.True(IsRegionConnected(map, i), $"Region {i} is not contiguous.");
		}

		Assert.True(sizes.Max() - sizes.Min() <= 1, $"Region sizes are not balanced: {string.Join(", ", sizes)}.");
	}

	[Fact]
	public void DisconnectedIslands_AreAttachedWhenOneRegionRequested()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 5, 5, 0.1f);
		map[0, 0].Height = 0.8f;
		map[4, 4].Height = 0.8f;

		new RegionPartitioner(1).Generate(map);

		Assert.Equal(1, map.RegionCount);
		Assert.NotNull(map[0, 0].Region);
		Assert.NotNull(map[4, 4].Region);
		Assert.Same(map[0, 0].Region, map[4, 4].Region);
		Assert.Equal(2, map.GetRegion(0).Size);
		Assert.Null(map[1, 1].Region);
	}

	[Fact]
	public void DisconnectedIslands_GetSeparateRegionsWhenRequested()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 5, 5, 0.1f);
		map[0, 0].Height = 0.8f;
		map[4, 4].Height = 0.8f;

		new RegionPartitioner(2).Generate(map);

		Assert.Equal(2, map.RegionCount);
		Assert.NotNull(map[0, 0].Region);
		Assert.NotNull(map[4, 4].Region);
		Assert.NotEqual(map[0, 0].Region!.Id, map[4, 4].Region!.Id);
		Assert.Null(map[1, 1].Region);
		Assert.Equal(1, map.GetRegion(0).Size);
		Assert.Equal(1, map.GetRegion(1).Size);
	}

	[Fact]
	public void NoLand_ProducesNoRegions()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 5, 5, 0.1f);

		new RegionPartitioner(3).Generate(map);

		Assert.Equal(0, map.RegionCount);
		Assert.All(map.Tiles, tile => Assert.Null(tile.Region));
	}

	[Fact]
	public void LakeTiles_BelongToRegions()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 2, 2, 0.1f);
		WorldTestHelpers.CreateLake(map, 0.5f, (1, 1));

		new RegionPartitioner(1).Generate(map);

		Assert.Equal(1, map.RegionCount);
		Assert.NotNull(map[1, 1].Region);
		Assert.Equal(0, map[1, 1].Region!.Id);
		Assert.Equal(1, map.GetRegion(0).Size);
		Assert.Null(map[0, 0].Region);
	}

	[Fact]
	public void Generate_ValidatesInput()
	{
		Assert.Throws<ArgumentNullException>(() => new RegionPartitioner().Generate(null!));
		Assert.Throws<ArgumentOutOfRangeException>(() => new RegionPartitioner(0));
		Assert.Throws<ArgumentOutOfRangeException>(() => new RegionPartitioner(-3));
	}
}
