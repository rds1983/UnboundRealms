using Microsoft.Xna.Framework;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Landscape;

public static class TerrainSplatMapBuilder
{
	public static Vector4 GetMaterialWeights(MapTileType tile) => tile switch
	{
		MapTileType.Forest => new Vector4(1f, 0f, 0f, 0f),
		MapTileType.Grassland => new Vector4(1f, 0f, 0f, 0f),
		MapTileType.Hill => new Vector4(0.5f, 0.5f, 0f, 0f),
		MapTileType.Mountain => new Vector4(0f, 1f, 0f, 0f),
		MapTileType.Snow => new Vector4(0f, 0f, 1f, 0f),
		MapTileType.Ice => new Vector4(0f, 0f, 1f, 0f),
		MapTileType.Desert => new Vector4(0f, 0f, 0f, 1f),
		MapTileType.Tundra => new Vector4(0.6f, 0f, 0f, 0.4f),
		MapTileType.DeepWater => new Vector4(0f, 0f, 0f, 1f),
		MapTileType.Water => new Vector4(0f, 0f, 0f, 1f),
		MapTileType.Lake => new Vector4(0f, 0f, 0f, 1f),
		MapTileType.River => new Vector4(0f, 0f, 0f, 1f),
		MapTileType.Waterfall => new Vector4(0f, 0f, 0f, 1f),
		_ => new Vector4(1f, 0f, 0f, 0f)
	};

	public static Color[] BuildColors(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var colors = new Color[map.Width * map.Height];
		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var weights = GetMaterialWeights(map[x, y].MapTile);
				colors[y * map.Width + x] = new Color(
					ToByte(weights.X),
					ToByte(weights.Y),
					ToByte(weights.Z),
					ToByte(weights.W));
			}
		}

		return colors;
	}

	private static byte ToByte(float value) =>
		(byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);
}
