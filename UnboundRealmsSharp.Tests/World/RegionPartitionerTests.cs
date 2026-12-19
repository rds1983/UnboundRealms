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

	private static bool IsLand(Tile tile, float waterLevel) => tile.IsLake || tile.Height > waterLevel;

	private static int CountRegionCells(WorldMap map, int regionId) => map.Tiles.Count(t => t.RegionId == regionId);

	private static bool IsRegionConnected(WorldMap map, int regionId)
	{
		var startIndex = -1;
		for (var i = 0; i < map.Tiles.Count; i++)
		{
			if (map.Tiles[i].RegionId == regionId)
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
					if (map.Tiles[neighborIndex].RegionId != regionId || !visited.Add(neighborIndex))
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
			Assert.Equal(a.GetRegionSize(regionId), b.GetRegionSize(regionId));

		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
			Assert.Equal(a[x, y].RegionId, b[x, y].RegionId);
	}

	[Fact]
	public void GeneratedWorld_PartitionsAllLandIntoConnectedRegions()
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
				Assert.InRange(tile.RegionId, 0, map.RegionCount - 1);
			}
			else
			{
				Assert.Equal(-1, tile.RegionId);
			}
		}

		var totalSize = 0;
		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			var size = map.GetRegionSize(regionId);
			Assert.True(size > 0);
			Assert.Equal(size, CountRegionCells(map, regionId));
			Assert.True(IsRegionConnected(map, regionId), $"Region {regionId} is not contiguous.");
			totalSize += size;
		}

		Assert.Equal(landCells, totalSize);
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetRegionSize(map.RegionCount));
	}

	[Fact]
	public void DesiredRegionCount_IsRespectedOnConnectedLand()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 4, WaterLevel = 0.35f };

		var map = WorldTestHelpers.CreateFlatMap(parameters, 20, 20, 0.5f);
		new RegionPartitioner(5).Generate(map);

		Assert.Equal(5, map.RegionCount);
		Assert.All(map.Tiles, tile => Assert.InRange(tile.RegionId, 0, 4));

		var totalSize = 0;
		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			var size = map.GetRegionSize(regionId);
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
	public void DisconnectedIslands_GetSeparateRegions()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 5, 5, 0.1f);
		map[0, 0].Height = 0.8f;
		map[4, 4].Height = 0.8f;

		new RegionPartitioner(1).Generate(map);

		Assert.Equal(2, map.RegionCount);
		Assert.True(map[0, 0].RegionId >= 0);
		Assert.True(map[4, 4].RegionId >= 0);
		Assert.NotEqual(map[0, 0].RegionId, map[4, 4].RegionId);
		Assert.Equal(-1, map[1, 1].RegionId);
		Assert.Equal(1, map.GetRegionSize(0));
		Assert.Equal(1, map.GetRegionSize(1));
	}

	[Fact]
	public void NoLand_ProducesNoRegions()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 5, 5, 0.1f);

		new RegionPartitioner(3).Generate(map);

		Assert.Equal(0, map.RegionCount);
		Assert.All(map.Tiles, tile => Assert.Equal(-1, tile.RegionId));
	}

	[Fact]
	public void LakeTiles_BelongToRegions()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, WaterLevel = 0.35f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 2, 2, 0.1f);
		var lakeId = map.AddLake(1, 0.5f);
		map[1, 1].LakeId = lakeId;
		map[1, 1].LakeSurfaceLevel = 0.5f;

		new RegionPartitioner(1).Generate(map);

		Assert.Equal(1, map.RegionCount);
		Assert.Equal(0, map[1, 1].RegionId);
		Assert.Equal(1, map.GetRegionSize(0));
		Assert.Equal(-1, map[0, 0].RegionId);
	}

	[Fact]
	public void Generate_ValidatesInput()
	{
		Assert.Throws<ArgumentNullException>(() => new RegionPartitioner().Generate(null!));
		Assert.Throws<ArgumentOutOfRangeException>(() => new RegionPartitioner(0));
		Assert.Throws<ArgumentOutOfRangeException>(() => new RegionPartitioner(-3));
	}
}
