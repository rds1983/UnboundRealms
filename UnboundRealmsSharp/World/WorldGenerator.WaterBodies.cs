namespace UnboundRealmsSharp.World;

public sealed partial class WorldGenerator
{
	/// <summary>
	/// Creates the Ocean water body for unfrozen water tiles, one River body per connected river
	/// system, and one Ice body per connected frozen water patch, assigning each to its tiles.
	/// </summary>
	private void GenerateWaterBody()
	{
		GenerateOceanWaterBody();
		GenerateRiverWaterBodies();
		GenerateIceWaterBodies();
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
				if (!IsWaterTile(info) || IsFrozenWaterTile(info))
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
				if (IsWaterTile(info) && !IsFrozenWaterTile(info))
					tile.WaterBody = ocean;
			}
		}
	}

	private void GenerateIceWaterBodies()
	{
		GenerateComponentWaterBodies(
			WaterBodyKind.Ice,
			IsFrozenWaterTile,
			_ => ShallowWater);
	}

	private void GenerateRiverWaterBodies()
	{
		GenerateComponentWaterBodies(
			WaterBodyKind.River,
			info => info.HeightType == HeightType.River,
			component =>
			{
				var heightSum = 0f;
				for (var i = 0; i < component.Count; i++)
				{
					var index = component[i];
					heightSum += Tiles[index % Width, index / Width].Height;
				}

				return Math.Clamp(heightSum / component.Count, 0f, 1f);
			});
	}

	private static bool IsWaterTile(TileInfo info) =>
		info.HeightType is HeightType.DeepWater or HeightType.ShallowWater;

	private static bool IsFrozenWaterTile(TileInfo info) =>
		IsWaterTile(info) && (info.HeatType is HeatType.Coldest or HeatType.Colder);

	private void GenerateComponentWaterBodies(
		WaterBodyKind kind,
		Func<TileInfo, bool> containsTile,
		Func<List<int>, float> getSurfaceLevel)
	{
		var tileCount = Width * Height;
		var visited = new bool[tileCount];
		var component = new List<int>();
		var queue = new Queue<int>();

		for (var start = 0; start < tileCount; start++)
		{
			var startX = start % Width;
			var startY = start / Width;
			if (visited[start] || !containsTile(Info(Tiles[startX, startY])))
				continue;

			component.Clear();
			visited[start] = true;
			queue.Enqueue(start);

			var minX = startX;
			var minY = startY;
			var maxX = startX;
			var maxY = startY;

			while (queue.Count > 0)
			{
				var index = queue.Dequeue();
				component.Add(index);
				var x = index % Width;
				var y = index / Width;

				if (x < minX) minX = x;
				if (y < minY) minY = y;
				if (x > maxX) maxX = x;
				if (y > maxY) maxY = y;

				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (nx < 0 || nx >= Width || ny < 0 || ny >= Height)
						continue;

					var neighborIndex = ny * Width + nx;
					if (visited[neighborIndex] || !containsTile(Info(Tiles[nx, ny])))
						continue;

					visited[neighborIndex] = true;
					queue.Enqueue(neighborIndex);
				}
			}

			var body = _map.AddWaterBody(
				kind,
				getSurfaceLevel(component),
				component.Count,
				minX,
				minY,
				maxX,
				maxY);

			for (var i = 0; i < component.Count; i++)
			{
				var index = component[i];
				Tiles[index % Width, index / Width].WaterBody = body;
			}
		}
	}
}
