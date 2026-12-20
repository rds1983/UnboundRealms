namespace UnboundRealmsSharp.World;

public sealed partial class WorldGenerator
{
	/// <summary>
	/// Creates the single Ocean water body at the wrapped waterline, then creates one River body
	/// per connected river system and assigns it to the system's tiles.
	/// </summary>
	private void GenerateWaterBody()
	{
		GenerateOceanWaterBody();
		GenerateRiverWaterBodies();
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

	private void GenerateRiverWaterBodies()
	{
		var tileCount = Width * Height;
		var visited = new bool[tileCount];
		var component = new List<int>();
		var queue = new Queue<int>();

		for (var start = 0; start < tileCount; start++)
		{
			var startX = start % Width;
			var startY = start / Width;
			if (visited[start] || Info(Tiles[startX, startY]).HeightType != HeightType.River)
				continue;

			component.Clear();
			visited[start] = true;
			queue.Enqueue(start);

			var minX = startX;
			var minY = startY;
			var maxX = startX;
			var maxY = startY;
			var heightSum = 0f;

			while (queue.Count > 0)
			{
				var index = queue.Dequeue();
				component.Add(index);
				var x = index % Width;
				var y = index / Width;

				heightSum += Tiles[x, y].Height;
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
					if (visited[neighborIndex] || Info(Tiles[nx, ny]).HeightType != HeightType.River)
						continue;

					visited[neighborIndex] = true;
					queue.Enqueue(neighborIndex);
				}
			}

			var surfaceLevel = Math.Clamp(heightSum / component.Count, 0f, 1f);
			var river = _map.AddWaterBody(
				WaterBodyKind.River,
				surfaceLevel,
				component.Count,
				minX,
				minY,
				maxX,
				maxY);

			for (var i = 0; i < component.Count; i++)
			{
				var index = component[i];
				Tiles[index % Width, index / Width].WaterBody = river;
			}
		}
	}
}
