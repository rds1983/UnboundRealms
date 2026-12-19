using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui;

public static class WorldMapTextureBuilder
{
	public static Texture2D Build(GraphicsDevice graphicsDevice, WorldMap map)
	{
		if (graphicsDevice is null)
			throw new ArgumentNullException(nameof(graphicsDevice));
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var pixels = new Color[map.Width * map.Height];
		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
				pixels[y * map.Width + x] = MapTilePalette.GetColor(map[x, y].MapTile);
		}

		var texture = new Texture2D(graphicsDevice, map.Width, map.Height, false, SurfaceFormat.Color);
		texture.SetData(pixels);
		return texture;
	}
}
