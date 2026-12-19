using Microsoft.Xna.Framework;

namespace UnboundRealmsSharp.Ui;

public static class WorldMapLayout
{
	public const int Padding = 16;

	public static Rectangle GetMapBounds(Rectangle widgetBounds)
	{
		var side = Math.Min(widgetBounds.Width, widgetBounds.Height) - Padding * 2;
		if (side <= 0)
			return Rectangle.Empty;

		return new Rectangle(
			widgetBounds.X + (widgetBounds.Width - side) / 2,
			widgetBounds.Y + (widgetBounds.Height - side) / 2,
			side,
			side);
	}

	public static bool TryGetTile(
		Point position,
		Rectangle widgetBounds,
		int mapWidth,
		int mapHeight,
		out int tileX,
		out int tileY)
	{
		if (mapWidth <= 0)
			throw new ArgumentOutOfRangeException(nameof(mapWidth), mapWidth, "Map width must be positive.");
		if (mapHeight <= 0)
			throw new ArgumentOutOfRangeException(nameof(mapHeight), mapHeight, "Map height must be positive.");

		tileX = 0;
		tileY = 0;

		var destination = GetMapBounds(widgetBounds);
		if (destination.Width <= 0 || destination.Height <= 0)
			return false;
		if (!destination.Contains(position))
			return false;

		var normalizedX = (position.X - destination.X) / (float)destination.Width;
		var normalizedY = (position.Y - destination.Y) / (float)destination.Height;
		tileX = Math.Clamp((int)(normalizedX * mapWidth), 0, mapWidth - 1);
		tileY = Math.Clamp((int)(normalizedY * mapHeight), 0, mapHeight - 1);
		return true;
	}
}
