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
		var regionThemes = ClassifyRegionThemes(map, map.RegionCount);

		for (var regionId = 0; regionId < map.RegionCount; regionId++)
		{
			var region = map.GetRegion(regionId);
			region.Name = nameGenerator.NextRegionName(regionThemes[regionId]);
		}

		for (var i = 0; i < map.WaterBodies.Count; i++)
		{
			var body = map.WaterBodies[i];
			if (body.Kind == WaterBodyKind.Lake)
				body.Name = nameGenerator.NextLakeName();
		}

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

	private static RegionTheme[] ClassifyRegionThemes(WorldMap map, int regionCount)
	{
		var themes = new RegionTheme[regionCount];
		if (regionCount == 0)
			return themes;

		var totals = new int[regionCount];
		var frozen = new int[regionCount];
		var arid = new int[regionCount];
		var forest = new int[regionCount];

		foreach (var tile in map.Tiles)
		{
			var region = tile.Region;
			if (region is null || region.Id < 0 || region.Id >= regionCount)
				continue;

			var regionId = region.Id;
			totals[regionId]++;
			if (IsFrozenTile(tile))
				frozen[regionId]++;
			else if (IsAridTile(tile))
				arid[regionId]++;
			else if (IsWoodlandTile(tile))
				forest[regionId]++;
		}

		for (var regionId = 0; regionId < regionCount; regionId++)
		{
			if (totals[regionId] == 0)
				continue;

			if (frozen[regionId] * 2 >= totals[regionId])
				themes[regionId] = RegionTheme.Frozen;
			else if (arid[regionId] * 2 >= totals[regionId])
				themes[regionId] = RegionTheme.Arid;
			else if (forest[regionId] * 100 >= totals[regionId] * 35)
				themes[regionId] = RegionTheme.Woodland;
			else
				themes[regionId] = RegionTheme.Mixed;
		}

		return themes;
	}

	private static bool IsFrozenTile(Tile tile) =>
		tile.IsIce ||
		tile.MapTile is MapTileType.Ice or MapTileType.Snow ||
		tile.Biome == BiomeType.Ice;

	private static bool IsAridTile(Tile tile) =>
		tile.Biome == BiomeType.Desert || tile.MapTile == MapTileType.Desert;

	private static bool IsWoodlandTile(Tile tile) =>
		tile.Biome is BiomeType.Woodland or BiomeType.SeasonalForest or
			BiomeType.TemperateRainforest or BiomeType.TropicalRainforest or BiomeType.BorealForest ||
		tile.MapTile == MapTileType.Forest;
}
