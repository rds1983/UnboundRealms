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

	public static float[] GetHeights(WorldMap map) => map.Tiles.Select(t => t.Height).ToArray();
}
