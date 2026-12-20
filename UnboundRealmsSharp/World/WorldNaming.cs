namespace UnboundRealmsSharp.World;

public sealed class WorldNaming
{
	public void Assign(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		map.ResetNames();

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

		for (var i = 0; i < map.WaterBodies.Count; i++)
		{
			var body = map.WaterBodies[i];
			if (body.Kind == WaterBodyKind.River)
				body.Name = nameGenerator.NextRiverName();
		}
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
		tile.WaterBodyKind == WaterBodyKind.Ice ||
		tile.MapTile is MapTileType.Ice or MapTileType.Snow ||
		tile.Biome == BiomeType.Ice;

	private static bool IsAridTile(Tile tile) =>
		tile.Biome == BiomeType.Desert || tile.MapTile == MapTileType.Desert;

	private static bool IsWoodlandTile(Tile tile) =>
		tile.Biome is BiomeType.Woodland or BiomeType.SeasonalForest or
			BiomeType.TemperateRainforest or BiomeType.TropicalRainforest or BiomeType.BorealForest ||
		tile.MapTile == MapTileType.Forest;
}
