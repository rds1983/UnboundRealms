namespace UnboundRealmsSharp.World;

/// <summary>
/// Creates the single Ocean water body at the global water level and assigns it to every
/// non-inland-water tile below that level. Regenerating replaces only the ocean body.
/// </summary>
public sealed class WaterBodyGenerator
{
	/// <summary>Creates/replaces the ocean body and links ocean-level tiles to it.</summary>
	public void Generate(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		foreach (var tile in map.Tiles)
		{
			if (tile.WaterBody is { Kind: WaterBodyKind.Ocean })
				tile.WaterBody = null;
		}
		map.RemoveWaterBodiesOfKind(WaterBodyKind.Ocean);

		var waterLevel = map.Parameters.WaterLevel;
		var oceanCount = 0;
		var oceanMinX = int.MaxValue;
		var oceanMinY = int.MaxValue;
		var oceanMaxX = int.MinValue;
		var oceanMaxY = int.MinValue;

		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var tile = map[x, y];
				if (tile.WaterBody is not null || tile.Height > waterLevel)
					continue;

				oceanCount++;
				if (x < oceanMinX) oceanMinX = x;
				if (y < oceanMinY) oceanMinY = y;
				if (x > oceanMaxX) oceanMaxX = x;
				if (y > oceanMaxY) oceanMaxY = y;
			}
		}

		if (oceanCount == 0)
			return;

		var ocean = map.AddWaterBody(
			WaterBodyKind.Ocean,
			waterLevel,
			oceanCount,
			oceanMinX,
			oceanMinY,
			oceanMaxX,
			oceanMaxY);

		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var tile = map[x, y];
				if (tile.WaterBody is null && tile.Height <= waterLevel)
					tile.WaterBody = ocean;
			}
		}
	}
}
