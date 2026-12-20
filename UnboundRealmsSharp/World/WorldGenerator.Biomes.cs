namespace UnboundRealmsSharp.World;

public sealed partial class WorldGenerator
{
	private static readonly BiomeType[,] BiomeTable =
	{
		// COLDEST      COLDER         COLD             WARM             WARMER                 WARMEST
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.Grassland, BiomeType.Desert, BiomeType.Desert, BiomeType.Desert }, // DRYEST
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.Grassland, BiomeType.Desert, BiomeType.Desert, BiomeType.Desert }, // DRYER
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.Woodland, BiomeType.Woodland, BiomeType.Savanna, BiomeType.Savanna }, // DRY
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.BorealForest, BiomeType.Woodland, BiomeType.Savanna, BiomeType.Savanna }, // WET
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.BorealForest, BiomeType.SeasonalForest, BiomeType.TropicalRainforest, BiomeType.TropicalRainforest }, // WETTER
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.BorealForest, BiomeType.TemperateRainforest, BiomeType.TropicalRainforest, BiomeType.TropicalRainforest } // WETTEST
	};

	private BiomeType GetBiomeType(Tile tile)
	{
		TileInfo info = Info(tile);
		return BiomeTable[(int)info.MoistureType, (int)info.HeatType];
	}

	private void GenerateBiomeMap()
	{
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile t = Tiles[x, y];
				TileInfo info = Info(t);
				if (!info.Collidable)
				{
					if (info.HeightType is HeightType.DeepWater or HeightType.ShallowWater)
					{
						t.Biome = BiomeType.Ocean;
						t.IsIce = info.HeatType is HeatType.Coldest or HeatType.Colder;
					}
					continue;
				}

				t.Biome = GetBiomeType(t);
				t.IsIce = false;
			}
		}
	}
}
