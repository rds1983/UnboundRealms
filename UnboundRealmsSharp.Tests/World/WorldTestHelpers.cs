using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

internal static class WorldTestHelpers
{
	public static WorldMap CreateMap(WorldParameters parameters, int width, int height, params float[] heights)
	{
		var map = new WorldMap(parameters, width, height);
		SetHeights(map, heights);
		return map;
	}

	public static WorldMap CreateFlatMap(WorldParameters parameters, int width, int height, float value)
	{
		var map = new WorldMap(parameters, width, height);
		foreach (var tile in map.Tiles)
			tile.Height = value;
		return map;
	}

	public static void SetHeights(WorldMap map, params float[] heights)
	{
		if (heights.Length != map.Tiles.Count)
			throw new ArgumentException($"Expected {map.Tiles.Count} heights, got {heights.Length}.", nameof(heights));

		for (var i = 0; i < heights.Length; i++)
			map.Tiles[i].Height = heights[i];
	}

	public static void FillHeights(WorldMap map)
	{
		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var worldX = x * map.SpacingMeters;
				var worldY = y * map.SpacingMeters;
				var height = 0.5f
					+ 0.15f * MathF.Sin(worldX * 0.01f)
					+ 0.15f * MathF.Cos(worldY * 0.013f)
					+ 0.05f * MathF.Sin((worldX + worldY) * 0.03f);
				map[x, y].Height = Math.Clamp(height, 0.01f, 0.99f);
			}
		}
	}

	public static WaterBody CreateLake(WorldMap map, float surfaceLevel, params (int X, int Y)[] cells)
	{
		if (cells.Length == 0)
			throw new ArgumentException("At least one lake cell is required.", nameof(cells));

		var minX = int.MaxValue;
		var minY = int.MaxValue;
		var maxX = int.MinValue;
		var maxY = int.MinValue;
		foreach (var (x, y) in cells)
		{
			if (!map.InBounds(x, y))
				throw new ArgumentOutOfRangeException(nameof(cells), $"Cell ({x}, {y}) is out of bounds.");
			if (x < minX) minX = x;
			if (y < minY) minY = y;
			if (x > maxX) maxX = x;
			if (y > maxY) maxY = y;
		}

		var body = map.AddWaterBody(WaterBodyKind.Lake, surfaceLevel, cells.Length, minX, minY, maxX, maxY);
		foreach (var (x, y) in cells)
			map[x, y].WaterBody = body;
		return body;
	}
}
