namespace UnboundRealmsSharp.World;

public sealed class MapTileClassifier
{
	/// <summary>Fraction of the water level below which water is visually deep.</summary>
	public const float DeepWaterDepthFraction = 0.5f;
	public const float MountainAltitude = 0.62f;
	public const float HillAltitude = 0.32f;

	public void Classify(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var parameters = map.Parameters;
		var waterLevel = parameters.WaterLevel;
		var deepWaterDepth = waterLevel * DeepWaterDepthFraction;
		var landRange = MathF.Max(1f - waterLevel, 0.0001f);

		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var tile = map[x, y];
				var waterBodyKind = tile.WaterBodyKind;
				MapTileType mapTile;

				if (waterBodyKind == WaterBodyKind.Ice)
				{
					mapTile = MapTileType.Ice;
				}
				else if (waterBodyKind is WaterBodyKind.Lake or WaterBodyKind.Pond)
				{
					mapTile = MapTileType.Lake;
				}
				else if (waterBodyKind == WaterBodyKind.Waterfall)
				{
					mapTile = MapTileType.Waterfall;
				}
				else if (waterBodyKind == WaterBodyKind.River)
				{
					mapTile = MapTileType.River;
				}
				else if (tile.Height <= waterLevel)
				{
					if (tile.Height < deepWaterDepth)
						mapTile = MapTileType.DeepWater;
					else
						mapTile = MapTileType.Water;
				}
				else
				{
					var altitude = Math.Clamp((tile.Height - waterLevel) / landRange, 0f, 1f);

					if (tile.Biome == BiomeType.Ice)
						mapTile = MapTileType.Snow;
					else if (altitude >= MountainAltitude)
						mapTile = MapTileType.Mountain;
					else if (altitude >= HillAltitude)
						mapTile = MapTileType.Hill;
					else
						mapTile = tile.Biome switch
						{
							BiomeType.Woodland or BiomeType.SeasonalForest or
								BiomeType.TemperateRainforest or BiomeType.TropicalRainforest or
								BiomeType.BorealForest => MapTileType.Forest,
							BiomeType.Desert => MapTileType.Desert,
							BiomeType.Tundra => MapTileType.Tundra,
							BiomeType.Grassland or BiomeType.Savanna => MapTileType.Grassland,
							BiomeType.Ice => MapTileType.Snow,
							_ => MapTileType.Grassland
						};
				}

				tile.MapTile = mapTile;
			}
		}
	}
}
