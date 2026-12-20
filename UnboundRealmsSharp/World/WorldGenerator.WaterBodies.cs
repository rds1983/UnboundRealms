namespace UnboundRealmsSharp.World;

public sealed partial class WorldGenerator
{
	/// <summary>
	/// Creates the single Ocean water body at the wrapped waterline and assigns it to all
	/// DeepWater/ShallowWater tiles so the retained water renderer has a surface to draw.
	/// </summary>
	private void GenerateWaterBody()
	{
		var count = 0;
		var minX = int.MaxValue;
		var minY = int.MaxValue;
		var maxX = int.MinValue;
		var maxY = int.MinValue;

		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile tile = Tiles[x, y];
				if (Info(tile).HeightType is not (HeightType.DeepWater or HeightType.ShallowWater))
					continue;

				count++;
				if (x < minX) minX = x;
				if (y < minY) minY = y;
				if (x > maxX) maxX = x;
				if (y > maxY) maxY = y;
			}
		}

		if (count == 0)
			return;

		var ocean = _map.AddWaterBody(
			WaterBodyKind.Ocean,
			ShallowWater,
			count,
			minX,
			minY,
			maxX,
			maxY);

		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile tile = Tiles[x, y];
				if (Info(tile).HeightType is HeightType.DeepWater or HeightType.ShallowWater)
					tile.WaterBody = ocean;
			}
		}
	}
}
