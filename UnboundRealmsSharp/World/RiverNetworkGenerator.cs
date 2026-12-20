namespace UnboundRealmsSharp.World;

public sealed class RiverNetworkGenerator
{
	public const float DefaultRiverThreshold = 96f;

	/// <summary>Default flow threshold as a fraction of land cells (~0.36% → ~3,000 on the default 4 km world).</summary>
	public const float DefaultRiverThresholdFraction = 0.0036f;

	/// <summary>Minimum connected river-system length as a fraction of the map width (8% by default).</summary>
	public const float DefaultMinRiverLengthFraction = 0.08f;

	/// <summary>Explicit flow threshold, or null to derive it from <see cref="RiverThresholdFraction"/> and land area.</summary>
	public float? RiverThreshold { get; }

	/// <summary>Flow threshold applied when <see cref="RiverThreshold"/> is null.</summary>
	public float RiverThresholdFraction { get; }

	/// <summary>Shorter connected river systems are removed; 0 disables filtering.</summary>
	public float MinRiverLengthFraction { get; }

	public RiverNetworkGenerator(
		float? riverThreshold = null,
		float minRiverLengthFraction = DefaultMinRiverLengthFraction,
		float riverThresholdFraction = DefaultRiverThresholdFraction)
	{
		if (riverThreshold is not null && (!float.IsFinite(riverThreshold.Value) || riverThreshold.Value <= 0f))
			throw new ArgumentOutOfRangeException(nameof(riverThreshold), riverThreshold, "River threshold must be a finite, positive number.");
		if (!float.IsFinite(minRiverLengthFraction) || minRiverLengthFraction < 0f || minRiverLengthFraction >= 1f)
			throw new ArgumentOutOfRangeException(nameof(minRiverLengthFraction), minRiverLengthFraction, "Minimum river length fraction must be in the range 0..1.");
		if (!float.IsFinite(riverThresholdFraction) || riverThresholdFraction <= 0f || riverThresholdFraction >= 1f)
			throw new ArgumentOutOfRangeException(nameof(riverThresholdFraction), riverThresholdFraction, "River threshold fraction must be in the range 0..1.");

		RiverThreshold = riverThreshold;
		MinRiverLengthFraction = minRiverLengthFraction;
		RiverThresholdFraction = riverThresholdFraction;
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
		var slopeScale = parameters.Elevation / map.SpacingMeters;
		var landCells = 0;

		foreach (var tile in map.Tiles)
		{
			tile.RiverFlow = 0f;
			tile.IsRiver = false;
			tile.RiverDirection = -1;
			tile.RiverId = -1;
			tile.Slope = 0f;
			if (tile.Height > waterLevel)
				landCells++;
		}

		var riverThreshold = RiverThreshold ?? MathF.Max(1f, MathF.Round(landCells * RiverThresholdFraction));
		map.RiverThreshold = riverThreshold;

		var downstream = new int[count];
		Array.Fill(downstream, -1);

		// Priority-flood the heightfield from oceans and map edges. Depressions are filled to their
		// spill level; the resulting parent tree lets rivers route through basins instead of stopping
		// at every local sink.
		var filled = new float[count];
		var parents = new int[count];
		Array.Fill(parents, -1);
		var order = new int[count];
		var orderCount = ComputeDrainageSurface(map, waterLevel, filled, parents, order);
		ComputeFlowDirections(map, waterLevel, filled, parents, downstream, slopeScale);

		var flow = new float[count];
		Array.Fill(flow, 1f);
		for (var i = orderCount - 1; i >= 0; i--)
		{
			var index = order[i];
			var target = downstream[index];
			if (target >= 0)
				flow[target] += flow[index];
		}

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var tile = map[x, y];
				var index = y * width + x;
				tile.RiverFlow = flow[index];
				tile.IsRiver = tile.Height > waterLevel && flow[index] >= riverThreshold;
			}
		}

		FilterShortRiverSystems(map);
	}

	/// <summary>
	/// Priority-floods all tiles from ocean/water cells and map edges, filling depressions to their
	/// spill level. Records the pop order (ascending drainage level) and each cell's flood parent.
	/// </summary>
	private static int ComputeDrainageSurface(
		WorldMap map,
		float waterLevel,
		float[] filled,
		int[] parents,
		int[] order)
	{
		var width = map.Width;
		var height = map.Height;
		var count = width * height;
		var visited = new bool[count];
		var queue = new PriorityQueue<int, float>();

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var index = y * width + x;
				var surfaceHeight = map.Tiles[index].Height;
				var isBoundary = x == 0 || x == width - 1 || y == 0 || y == height - 1;
				if (!isBoundary && surfaceHeight > waterLevel)
					continue;

				visited[index] = true;
				filled[index] = surfaceHeight;
				queue.Enqueue(index, surfaceHeight);
			}
		}

		var orderCount = 0;
		while (queue.TryDequeue(out var index, out _))
		{
			order[orderCount++] = index;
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
				var fillLevel = MathF.Max(map.Tiles[neighborIndex].Height, level);
				filled[neighborIndex] = fillLevel;
				parents[neighborIndex] = index;
				queue.Enqueue(neighborIndex, fillLevel);
			}
		}

		return orderCount;
	}

	/// <summary>
	/// Chooses downstream neighbors on the filled drainage surface. Lower filled neighbors give
	/// normal downhill flow; on flat depression surfaces the flood parent (toward the spill outlet)
	/// supplies a strictly earlier drainage order so the network stays acyclic.
	/// </summary>
	private static void ComputeFlowDirections(
		WorldMap map,
		float waterLevel,
		float[] filled,
		int[] parents,
		int[] downstream,
		float slopeScale)
	{
		var width = map.Width;
		var height = map.Height;

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var tile = map[x, y];
				if (tile.Height <= waterLevel)
					continue;

				var index = y * width + x;
				var bestSlope = 0f;
				var bestDirection = -1;

				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (nx < 0 || nx >= width || ny < 0 || ny >= height)
						continue;

					var neighborIndex = ny * width + nx;
					var drop = filled[index] - filled[neighborIndex];
					if (drop <= 0f)
						continue;

					var distance = dx != 0 && dy != 0 ? WorldMap.DiagonalDistance : 1f;
					var slope = drop / distance;
					if (slope > bestSlope)
					{
						bestSlope = slope;
						bestDirection = d;
					}
				}

				if (bestDirection < 0)
				{
					var parent = parents[index];
					if (parent >= 0)
						bestDirection = DirectionTo(index, parent, width);
				}

				if (bestDirection < 0)
					continue;

				var (bestDx, bestDy) = WorldMap.Directions[bestDirection];
				var targetIndex = (y + bestDy) * width + (x + bestDx);
				tile.RiverDirection = (sbyte)bestDirection;
				downstream[index] = targetIndex;

				var actualDrop = tile.Height - map.Tiles[targetIndex].Height;
				if (actualDrop > 0f)
				{
					var distance = bestDx != 0 && bestDy != 0 ? WorldMap.DiagonalDistance : 1f;
					tile.Slope = actualDrop / distance * slopeScale;
				}
			}
		}
	}

	private static int DirectionTo(int fromIndex, int toIndex, int width)
	{
		var dx = toIndex % width - fromIndex % width;
		var dy = toIndex / width - fromIndex / width;
		for (var d = 0; d < WorldMap.Directions.Length; d++)
		{
			var (dirX, dirY) = WorldMap.Directions[d];
			if (dirX == dx && dirY == dy)
				return d;
		}

		return -1;
	}

	/// <summary>
	/// Keeps only connected river systems at least <see cref="MinRiverLengthFraction"/> of the map
	/// width long. Lake cells count as connectivity bridges but not toward the visible length, so
	/// brief streams feeding a lake do not become named rivers.
	/// </summary>
	private void FilterShortRiverSystems(WorldMap map)
	{
		if (MinRiverLengthFraction <= 0f)
			return;

		var minTiles = Math.Max(1, (int)MathF.Round(map.Width * MinRiverLengthFraction));
		var width = map.Width;
		var height = map.Height;
		var visited = new bool[map.Tiles.Count];
		var component = new List<int>();
		var work = new Stack<int>();

		for (var start = 0; start < map.Tiles.Count; start++)
		{
			if (!map.Tiles[start].IsRiver || visited[start])
				continue;

			component.Clear();
			work.Push(start);
			visited[start] = true;
			var visibleCount = 0;

			while (work.Count > 0)
			{
				var index = work.Pop();
				component.Add(index);
				var tile = map.Tiles[index];
				if (!tile.IsLake)
					visibleCount++;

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
					if (visited[neighborIndex] || !map.Tiles[neighborIndex].IsRiver)
						continue;

					visited[neighborIndex] = true;
					work.Push(neighborIndex);
				}
			}

			if (visibleCount >= minTiles)
				continue;

			foreach (var index in component)
				map.Tiles[index].IsRiver = false;
		}
	}
}
