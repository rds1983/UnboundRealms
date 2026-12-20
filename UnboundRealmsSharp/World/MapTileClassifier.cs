namespace UnboundRealmsSharp.World;

public sealed class MapTileClassifier
{
	public const float DeepWaterDepth = 0.12f;
	public const float MountainAltitude = 0.62f;
	public const float HillAltitude = 0.32f;

	public void Classify(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var parameters = map.Parameters;
		var waterLevel = parameters.WaterLevel;
		var landRange = MathF.Max(1f - waterLevel, 0.0001f);

		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var tile = map[x, y];
				MapTileType mapTile;

				if (tile.IsInlandWater)
				{
					mapTile = tile.IsIce ? MapTileType.Ice : MapTileType.Lake;
				}
				else if (tile.IsRiver)
				{
					mapTile = tile.IsWaterfall ? MapTileType.Waterfall : MapTileType.River;
				}
				else if (tile.Height <= waterLevel)
				{
					if (tile.IsIce)
						mapTile = MapTileType.Ice;
					else if (tile.Height < waterLevel - DeepWaterDepth)
						mapTile = MapTileType.DeepWater;
					else
						mapTile = MapTileType.Water;
				}
				else
				{
					var altitude = Math.Clamp((tile.Height - waterLevel) / landRange, 0f, 1f);

					if (tile.Biome == BiomeType.Snow)
						mapTile = MapTileType.Snow;
					else if (altitude >= MountainAltitude)
						mapTile = MapTileType.Mountain;
					else if (altitude >= HillAltitude)
						mapTile = MapTileType.Hill;
					else
						mapTile = tile.Biome switch
						{
							BiomeType.Forest => MapTileType.Forest,
							BiomeType.Desert => MapTileType.Desert,
							BiomeType.Tundra => MapTileType.Tundra,
							BiomeType.Snow => MapTileType.Snow,
							_ => MapTileType.Grassland
						};
				}

				tile.MapTile = mapTile;
			}
		}
	}
}
