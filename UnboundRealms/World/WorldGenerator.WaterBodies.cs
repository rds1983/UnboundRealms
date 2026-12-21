namespace UnboundRealms.World;

public sealed partial class WorldGenerator
{
	/// <summary>
	/// Creates the single Ocean water body at the waterline and assigns it to every
	/// DeepWater/ShallowWater tile, including frozen polar water.
	/// </summary>
	private void GenerateWaterBody()
	{
		GenerateOceanWaterBody();
	}

	private void GenerateOceanWaterBody()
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
				TileInfo info = Info(tile);
				if (!IsWaterTile(info))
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
				TileInfo info = Info(tile);
				if (IsWaterTile(info))
					tile.WaterBody = ocean;
			}
		}
	}

	private static bool IsWaterTile(TileInfo info) =>
		info.HeightType is HeightType.DeepWater or HeightType.ShallowWater;
}
