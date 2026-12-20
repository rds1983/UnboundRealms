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
			tile.WaterBody = null;

		map.ResetWaterBodies();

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
		var inComponent = new bool[count];
		var work = new Stack<int>();

		for (var start = 0; start < count; start++)
		{
			if (!isDepression[start] || inComponent[start])
				continue;

			component.Clear();
			work.Push(start);
			inComponent[start] = true;
			var minX = int.MaxValue;
			var minY = int.MaxValue;
			var maxX = int.MinValue;
			var maxY = int.MinValue;

			while (work.Count > 0)
			{
				var index = work.Pop();
				component.Add(index);

				var x = index % width;
				var y = index / width;
				if (x < minX) minX = x;
				if (y < minY) minY = y;
				if (x > maxX) maxX = x;
				if (y > maxY) maxY = y;

				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (nx < 0 || nx >= width || ny < 0 || ny >= height)
						continue;

					var neighborIndex = ny * width + nx;
					if (!isDepression[neighborIndex] || inComponent[neighborIndex])
						continue;

					inComponent[neighborIndex] = true;
					work.Push(neighborIndex);
				}
			}

			if (component.Count < MinLakeCells)
				continue;

			var lakeSurface = 0f;
			foreach (var index in component)
				lakeSurface = MathF.Max(lakeSurface, filled[index]);

			var lake = map.AddWaterBody(
				WaterBodyKind.Lake,
				lakeSurface,
				component.Count,
				minX,
				minY,
				maxX,
				maxY);
			foreach (var index in component)
				map.Tiles[index].WaterBody = lake;
		}

		foreach (var tile in map.Tiles)
		{
			if (tile.WaterBody is { Kind: WaterBodyKind.Lake } lake)
				tile.Height = MathF.Min(tile.Height, lake.SurfaceLevel - MinLakeDepth);
		}
	}
}
