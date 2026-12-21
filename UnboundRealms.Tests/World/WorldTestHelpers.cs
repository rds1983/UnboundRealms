using UnboundRealms.World;

namespace UnboundRealms.Tests.World;

internal static class WorldTestHelpers
{
	public static WorldMap CreateFlatMap(WorldParameters parameters, float value)
	{
		var map = new WorldMap(parameters);
		foreach (var tile in map.Tiles)
			tile.Height = value;
		return map;
	}

	public static void FillHeights(WorldMap map)
	{
		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var worldX = x * Constants.TileSizeMeters;
				var worldY = y * Constants.TileSizeMeters;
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
		return CreateWaterBody(map, WaterBodyKind.Lake, surfaceLevel, cells);
	}

	public static WaterBody CreateRiver(WorldMap map, float surfaceLevel, params (int X, int Y)[] cells)
	{
		return CreateWaterBody(map, WaterBodyKind.River, surfaceLevel, cells);
	}

	public static WaterBody CreateIce(WorldMap map, float surfaceLevel, params (int X, int Y)[] cells)
	{
		return CreateWaterBody(map, WaterBodyKind.Ice, surfaceLevel, cells);
	}

	public static WaterBody CreateWaterfall(
		WorldMap map,
		float surfaceLevel,
		float waterfallDropMeters,
		params (int X, int Y)[] cells)
	{
		return CreateWaterBody(map, WaterBodyKind.Waterfall, surfaceLevel, cells, waterfallDropMeters);
	}

	private static WaterBody CreateWaterBody(
		WorldMap map,
		WaterBodyKind kind,
		float surfaceLevel,
		(int X, int Y)[] cells,
		float waterfallDropMeters = 0f)
	{
		if (cells.Length == 0)
			throw new ArgumentException("At least one water body cell is required.", nameof(cells));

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

		var body = map.AddWaterBody(
			kind,
			surfaceLevel,
			cells.Length,
			minX,
			minY,
			maxX,
			maxY,
			waterfallDropMeters);
		foreach (var (x, y) in cells)
			map[x, y].WaterBody = body;
		return body;
	}
}
