namespace UnboundRealmsSharp.World;

public sealed class LakeGenerator
{
	public const int DefaultMinLakeCells = 16;
	public const float DefaultMinLakeDepth = 0.01f;
	private const float DepressionEpsilon = 1e-5f;

	public int MinLakeCells { get; }
	public float MinLakeDepth { get; }

	public LakeGenerator(int minLakeCells = DefaultMinLakeCells, float minLakeDepth = DefaultMinLakeDepth)
	{
		if (minLakeCells < 1)
			throw new ArgumentOutOfRangeException(nameof(minLakeCells), minLakeCells, "Minimum lake cells must be at least 1.");
		if (!float.IsFinite(minLakeDepth) || minLakeDepth < 0f)
			throw new ArgumentOutOfRangeException(nameof(minLakeDepth), minLakeDepth, "Minimum lake depth must be a finite, non-negative number.");

		MinLakeCells = minLakeCells;
		MinLakeDepth = minLakeDepth;
	}

	public void Generate(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var parameters = map.Parameters;
		var width = map.Width;
		var height = map.Height;
		var count = width * height;
		var waterLevel = parameters.WaterLevel;

		foreach (var tile in map.Tiles)
		{
			tile.LakeId = -1;
			tile.LakeSurfaceLevel = 0f;
		}

		map.ResetLakes();

		var filled = new float[count];
		var visited = new bool[count];
		var queue = new PriorityQueue<int, float>();

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var index = y * width + x;
				var surfaceHeight = map[x, y].Height;
				var isBoundary = x == 0 || x == width - 1 || y == 0 || y == height - 1;
				if (isBoundary || surfaceHeight <= waterLevel)
				{
					visited[index] = true;
					filled[index] = surfaceHeight;
					queue.Enqueue(index, surfaceHeight);
				}
			}
		}

		while (queue.TryDequeue(out var index, out _))
		{
			var level = filled[index];
			var x = index % width;
			var y = index / width;

			for (var d = 0; d < WorldMap.Directions.Length; d++)
			{
				var (dx, dy) = WorldMap.Directions[d];
				var nx = x + dx;
				var ny = y + dy;
				if (nx < 0 || nx >= width || ny < 0 || ny >= height)
					continue;

				var neighborIndex = ny * width + nx;
				if (visited[neighborIndex])
					continue;

				visited[neighborIndex] = true;
				var neighborHeight = map[nx, ny].Height;
				var newLevel = MathF.Max(neighborHeight, level);
				filled[neighborIndex] = newLevel;
				queue.Enqueue(neighborIndex, newLevel);
			}
		}

		var isDepression = new bool[count];
		for (var i = 0; i < count; i++)
		{
			var surfaceHeight = map.Tiles[i].Height;
			isDepression[i] = visited[i] && filled[i] > surfaceHeight + DepressionEpsilon;
		}

		var component = new List<int>();
		var work = new Stack<int>();

		for (var start = 0; start < count; start++)
		{
			if (!isDepression[start] || map.Tiles[start].LakeId != -1)
				continue;

			component.Clear();
			work.Push(start);
			map.Tiles[start].LakeId = -2;

			while (work.Count > 0)
			{
				var index = work.Pop();
				component.Add(index);

				var x = index % width;
				var y = index / width;
				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (nx < 0 || nx >= width || ny < 0 || ny >= height)
						continue;

					var neighborIndex = ny * width + nx;
					if (!isDepression[neighborIndex] || map.Tiles[neighborIndex].LakeId != -1)
						continue;

					map.Tiles[neighborIndex].LakeId = -2;
					work.Push(neighborIndex);
				}
			}

			if (component.Count < MinLakeCells)
			{
				foreach (var index in component)
					map.Tiles[index].LakeId = -1;
				continue;
			}

			var lakeSurface = 0f;
			foreach (var index in component)
				lakeSurface = MathF.Max(lakeSurface, filled[index]);

			var lakeId = map.AddLake(component.Count, lakeSurface);
			foreach (var index in component)
			{
				var tile = map.Tiles[index];
				tile.LakeId = lakeId;
				tile.LakeSurfaceLevel = lakeSurface;
			}
		}

		foreach (var tile in map.Tiles)
		{
			if (tile.IsLake)
				tile.Height = MathF.Min(tile.Height, tile.LakeSurfaceLevel - MinLakeDepth);
		}
	}
}
