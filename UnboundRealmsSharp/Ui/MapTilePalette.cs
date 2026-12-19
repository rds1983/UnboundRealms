using Microsoft.Xna.Framework;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui;

public static class MapTilePalette
{
	public static Color GetColor(MapTileType tile) => tile switch
	{
		MapTileType.DeepWater => new Color(20, 46, 86),
		MapTileType.Water => new Color(42, 110, 168),
		MapTileType.Ice => new Color(207, 235, 247),
		MapTileType.Lake => new Color(68, 150, 200),
		MapTileType.River => new Color(94, 178, 230),
		MapTileType.Waterfall => new Color(236, 249, 255),
		MapTileType.Snow => new Color(240, 246, 250),
		MapTileType.Mountain => new Color(124, 118, 112),
		MapTileType.Hill => new Color(124, 134, 88),
		MapTileType.Forest => new Color(54, 108, 58),
		MapTileType.Grassland => new Color(98, 146, 78),
		MapTileType.Tundra => new Color(144, 142, 110),
		MapTileType.Desert => new Color(216, 194, 130),
		_ => Color.Magenta
	};
}
