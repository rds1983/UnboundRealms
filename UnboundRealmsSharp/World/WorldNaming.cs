namespace UnboundRealmsSharp.World;

public sealed class WorldNaming
{
	public void Assign(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		map.ResetNames();
		foreach (var tile in map.Tiles)
			tile.RiverId = -1;

		var nameGenerator = new NameGenerator(map.Parameters.Seed);

		for (var regionId = 0; regionId < map.RegionCount; regionId++)
			map.SetRegionName(regionId, nameGenerator.NextRegionName());

		for (var lakeId = 0; lakeId < map.LakeCount; lakeId++)
			map.SetLakeName(lakeId, nameGenerator.NextLakeName());

		var width = map.Width;
		var height = map.Height;
		var count = width * height;
		var work = new Stack<int>();
		var riverCount = 0;

		for (var start = 0; start < count; start++)
		{
			var startTile = map.Tiles[start];
			if (!startTile.IsRiver || startTile.RiverId != -1)
				continue;

			var riverId = riverCount++;
			startTile.RiverId = riverId;
			work.Push(start);

			while (work.Count > 0)
			{
				var index = work.Pop();
				var x = index % width;
				var y = index / width;

				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (nx < 0 || nx >= width || ny < 0 || ny >= height)
						continue;

					var neighbor = map[nx, ny];
					if (!neighbor.IsRiver || neighbor.RiverId != -1)
						continue;

					neighbor.RiverId = riverId;
					work.Push(ny * width + nx);
				}
			}
		}

		for (var riverId = 0; riverId < riverCount; riverId++)
			map.SetRiverName(riverId, nameGenerator.NextRiverName());
	}
}
