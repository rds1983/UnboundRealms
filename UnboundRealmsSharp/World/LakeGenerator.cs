namespace UnboundRealmsSharp.World;

/// <summary>
/// Priority-flood depression finder: turns enclosed depressions into named lakes or unnamed ponds
/// by physical surface area, assigns them to tiles, and carves their beds below the spill surface.
/// </summary>
public sealed class LakeGenerator
{
	/// <summary>Default minimum surface area (m²) for an accepted pond.</summary>
	public const float DefaultMinPondArea = 4000f;

	/// <summary>Default minimum surface area (m²) for a body to be classified as a lake.</summary>
	public const float DefaultMinLakeArea = 20000f;

	/// <summary>Default normalized depth to which shallow inland-water cells are carved.</summary>
	public const float DefaultMinLakeDepth = 0.01f;
	private const float DepressionEpsilon = 1e-5f;

	public float MinPondArea { get; }
	public float MinLakeArea { get; }
	public float MinLakeDepth { get; }

	public LakeGenerator(
		float minPondArea = DefaultMinPondArea,
		float minLakeArea = DefaultMinLakeArea,
		float minLakeDepth = DefaultMinLakeDepth)
	{
		if (!float.IsFinite(minPondArea) || minPondArea <= 0f)
			throw new ArgumentOutOfRangeException(nameof(minPondArea), minPondArea, "Minimum pond area must be a finite, positive number.");
		if (!float.IsFinite(minLakeArea) || minLakeArea < minPondArea)
			throw new ArgumentOutOfRangeException(nameof(minLakeArea), minLakeArea, "Minimum lake area must be finite and at least the minimum pond area.");
		if (!float.IsFinite(minLakeDepth) || minLakeDepth < 0f)
			throw new ArgumentOutOfRangeException(nameof(minLakeDepth), minLakeDepth, "Minimum lake depth must be a finite, non-negative number.");

		MinPondArea = minPondArea;
		MinLakeArea = minLakeArea;
		MinLakeDepth = minLakeDepth;
	}

	/// <summary>
	/// Detects depressions, classifies each connected basin as a pond or lake by area, assigns
	/// <see cref="Tile.WaterBody"/> references, and lowers lake/pond tiles below their surface.
	/// </summary>
	public void Generate(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var parameters = map.Parameters;
		var width = map.Width;
		var height = map.Height;
		var count = width * height;
		var waterLevel = parameters.WaterLevel;
		var cellArea = map.SpacingMeters * map.SpacingMeters;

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

			var area = component.Count * cellArea;
			if (area < MinPondArea)
				continue;

			var lakeSurface = 0f;
			foreach (var index in component)
				lakeSurface = MathF.Max(lakeSurface, filled[index]);

			var kind = area >= MinLakeArea ? WaterBodyKind.Lake : WaterBodyKind.Pond;
			var body = map.AddWaterBody(
				kind,
				lakeSurface,
				component.Count,
				minX,
				minY,
				maxX,
				maxY);
			foreach (var index in component)
				map.Tiles[index].WaterBody = body;
		}

		foreach (var tile in map.Tiles)
		{
			if (tile.WaterBody is { Kind: WaterBodyKind.Lake or WaterBodyKind.Pond } water)
				tile.Height = MathF.Min(tile.Height, water.SurfaceLevel - MinLakeDepth);
		}
	}
}
