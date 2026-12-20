namespace UnboundRealmsSharp.World;

/// <summary>
/// Partitions land into large, balanced, compact regions (Skyrim holds): determines the auto
/// region count from total land area, places seeds only on major landmasses, grows regions in
/// equal-sized round-robin waves, and attaches minor islands to their nearest region.
/// </summary>
public sealed class RegionPartitioner
{
	public const int MaxAutoRegions = 16;

	/// <summary>Target average land area per hold in square meters (~1.5 km² → 9 holds on the default 4 km world).</summary>
	public const float DefaultTargetRegionArea = 1_500_000f;

	private const int SeedSalt = 1009;

	/// <summary>Explicit region count, or null to derive it from land area.</summary>
	public int? DesiredRegionCount { get; }

	public RegionPartitioner(int? desiredRegionCount = null)
	{
		if (desiredRegionCount is not null && desiredRegionCount < 1)
			throw new ArgumentOutOfRangeException(nameof(desiredRegionCount), desiredRegionCount, "Desired region count must be at least 1.");

		DesiredRegionCount = desiredRegionCount;
	}

	/// <summary>Clears and assigns <see cref="Tile.Region"/> for every land tile on the map.</summary>
	public void Generate(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var parameters = map.Parameters;
		var width = map.Width;
		var height = map.Height;
		var waterLevel = parameters.WaterLevel;
		var tileCount = width * height;

		foreach (var tile in map.Tiles)
			tile.Region = null;
		map.ResetRegions();

		var isLand = new bool[tileCount];
		for (var i = 0; i < tileCount; i++)
			isLand[i] = IsLand(map.Tiles[i], waterLevel);

		var components = FindLandComponents(map, isLand);
		if (components.Count == 0)
			return;

		var totalLand = 0;
		foreach (var component in components)
			totalLand += component.Count;

		var cellArea = map.SpacingMeters * map.SpacingMeters;
		var requested = DesiredRegionCount ?? ComputeAutoRegionCount(totalLand, cellArea);
		var regionTarget = Math.Min(requested, totalLand);

		// Components much smaller than a hold are treated as minor islands and attached later.
		var targetCellsPerRegion = totalLand / (float)regionTarget;
		var minComponentCells = MathF.Max(1f, targetCellsPerRegion * 0.25f);
		var majorComponents = new List<int>();
		var largestComponent = 0;
		for (var i = 0; i < components.Count; i++)
		{
			if (components[i].Count > components[largestComponent].Count)
				largestComponent = i;
			if (components[i].Count >= minComponentCells)
				majorComponents.Add(i);
		}

		if (majorComponents.Count == 0)
			majorComponents.Add(largestComponent);

		majorComponents.Sort((a, b) =>
		{
			var comparison = components[b].Count.CompareTo(components[a].Count);
			return comparison != 0 ? comparison : a.CompareTo(b);
		});

		if (majorComponents.Count > regionTarget)
			majorComponents.RemoveRange(regionTarget, majorComponents.Count - regionTarget);

		var allocations = AllocateRegions(components, majorComponents, regionTarget);
		var regionIds = new int[tileCount];
		Array.Fill(regionIds, -1);
		var regionSizes = new int[regionTarget];
		var random = new WorldRandom(unchecked(parameters.Seed + SeedSalt));
		var nextRegionId = 0;

		for (var c = 0; c < majorComponents.Count; c++)
		{
			var componentIndex = majorComponents[c];
			var component = components[componentIndex];
			var count = allocations[c];
			var seeds = SelectComponentSeeds(component, count, width, random);
			if (seeds.Count > 1)
				seeds = RefineSeedsWithLloyd(map, component, seeds, waterLevel, regionIds);
			GrowBalancedRegions(map, component, seeds, nextRegionId, waterLevel, regionIds, regionSizes);
			nextRegionId += count;
		}

		// Attach every minor island component to the nearest already-assigned region.
		var isMajor = new bool[components.Count];
		foreach (var major in majorComponents)
			isMajor[major] = true;

		for (var c = 0; c < components.Count; c++)
		{
			if (isMajor[c])
				continue;

			var component = components[c];
			var targetRegionId = FindNearestRegion(map, component, regionIds, regionTarget);
			foreach (var index in component)
				regionIds[index] = targetRegionId;
			regionSizes[targetRegionId] += component.Count;
		}

		var regions = new Region[nextRegionId];
		for (var regionId = 0; regionId < nextRegionId; regionId++)
			regions[regionId] = map.AddRegion(Math.Max(1, regionSizes[regionId]));

		for (var i = 0; i < tileCount; i++)
		{
			if (regionIds[i] >= 0 && regionIds[i] < regions.Length)
				map.Tiles[i].Region = regions[regionIds[i]];
		}
	}

	/// <summary>Computes the automatic hold count from total land area (~1.5 km² per hold).</summary>
	private static int ComputeAutoRegionCount(int landCells, float cellArea)
	{
		var landArea = landCells * cellArea;
		var count = (int)MathF.Round(landArea / DefaultTargetRegionArea);
		return Math.Clamp(count, 1, MaxAutoRegions);
	}

	private static bool IsLand(Tile tile, float waterLevel) =>
		(tile.WaterBodyKind is WaterBodyKind.Lake or WaterBodyKind.Pond) || tile.Height > waterLevel;

	/// <summary>Finds 8-connected land components and returns their row-major tile index lists.</summary>
	private static List<List<int>> FindLandComponents(WorldMap map, bool[] isLand)
	{
		var width = map.Width;
		var height = map.Height;
		var components = new List<List<int>>();
		var componentId = new int[isLand.Length];
		Array.Fill(componentId, -1);
		var queue = new Queue<int>();

		for (var start = 0; start < isLand.Length; start++)
		{
			if (!isLand[start] || componentId[start] != -1)
				continue;

			var id = components.Count;
			var cells = new List<int>();
			components.Add(cells);
			componentId[start] = id;
			queue.Enqueue(start);

			while (queue.Count > 0)
			{
				var index = queue.Dequeue();
				cells.Add(index);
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
					if (!isLand[neighborIndex] || componentId[neighborIndex] != -1)
						continue;

					componentId[neighborIndex] = id;
					queue.Enqueue(neighborIndex);
				}
			}
		}

		return components;
	}

	/// <summary>Distributes the target region count across major components by area, at least one each.</summary>
	private static int[] AllocateRegions(List<List<int>> components, List<int> majorComponents, int regionTarget)
	{
		var allocations = new int[majorComponents.Count];
		Array.Fill(allocations, 1);

		var remaining = regionTarget - majorComponents.Count;
		if (remaining <= 0)
			return allocations;

		long totalMajorCells = 0;
		foreach (var componentIndex in majorComponents)
			totalMajorCells += components[componentIndex].Count;

		var remainders = new (int Index, double Fraction)[majorComponents.Count];
		var distributed = 0;
		for (var i = 0; i < majorComponents.Count; i++)
		{
			var exact = remaining * (double)components[majorComponents[i]].Count / totalMajorCells;
			var whole = (int)Math.Floor(exact);
			allocations[i] += whole;
			distributed += whole;
			remainders[i] = (i, exact - whole);
		}

		Array.Sort(remainders, (a, b) =>
		{
			var comparison = b.Fraction.CompareTo(a.Fraction);
			return comparison != 0 ? comparison : a.Index.CompareTo(b.Index);
		});

		for (var i = 0; i < remainders.Length && distributed < remaining; i++, distributed++)
			allocations[remainders[i].Index]++;

		// Never allocate more regions than a component has cells; redistribute any overflow.
		var allocated = 0;
		for (var i = 0; i < allocations.Length; i++)
		{
			var maxSeeds = components[majorComponents[i]].Count;
			if (allocations[i] > maxSeeds)
				allocations[i] = maxSeeds;
			allocated += allocations[i];
		}

		while (allocated < regionTarget)
		{
			var bestIndex = -1;
			var bestCapacity = 0;
			for (var i = 0; i < allocations.Length; i++)
			{
				var capacity = components[majorComponents[i]].Count - allocations[i];
				if (capacity > bestCapacity)
				{
					bestCapacity = capacity;
					bestIndex = i;
				}
			}

			if (bestIndex < 0)
				break;

			allocations[bestIndex]++;
			allocated++;
		}

		return allocations;
	}

	/// <summary>Places seeds inside one component with deterministic farthest-point sampling.</summary>
	private static List<int> SelectComponentSeeds(List<int> cells, int count, int width, WorldRandom random)
	{
		var seedCount = Math.Min(count, cells.Count);
		var seeds = new List<int>(seedCount);
		if (seedCount == 0)
			return seeds;

		var distances = new int[cells.Count];
		Array.Fill(distances, int.MaxValue);
		var first = cells[random.NextInt(0, cells.Count)];
		seeds.Add(first);
		UpdateSeedDistances(cells, distances, first, width);

		while (seeds.Count < seedCount)
		{
			var bestPosition = -1;
			var bestDistance = -1;
			for (var i = 0; i < cells.Count; i++)
			{
				if (distances[i] > bestDistance)
				{
					bestDistance = distances[i];
					bestPosition = i;
				}
			}

			if (bestPosition < 0 || bestDistance <= 0)
				break;

			var nextSeed = cells[bestPosition];
			seeds.Add(nextSeed);
			UpdateSeedDistances(cells, distances, nextSeed, width);
		}

		return seeds;
	}

	/// <summary>
	/// Lloyd relaxation on the component's graph: computes a Voronoi assignment from the seeds,
	/// moves each seed to the tile nearest its Voronoi centroid, and repeats. This spreads seeds
	/// relative to land shape before balanced growth so regions end up compact and even.
	/// </summary>
	private static List<int> RefineSeedsWithLloyd(
		WorldMap map,
		List<int> component,
		List<int> seeds,
		float waterLevel,
		int[] scratchRegionIds)
	{
		if (seeds.Count <= 1 || component.Count == 0)
			return seeds;

		var current = new List<int>(seeds);
		var width = map.Width;
		var height = map.Height;
		const int iterations = 2;

		foreach (var index in component)
			scratchRegionIds[index] = -1;

		var queue = new Queue<int>();
		for (var iteration = 0; iteration < iterations; iteration++)
		{
			var count = current.Count;
			var counts = new int[count];
			var sumX = new long[count];
			var sumY = new long[count];
			var nextSeeds = new List<int>(current);

			for (var i = 0; i < count; i++)
			{
				scratchRegionIds[current[i]] = i;
				queue.Enqueue(current[i]);
			}

			while (queue.Count > 0)
			{
				var index = queue.Dequeue();
				var label = scratchRegionIds[index];
				counts[label]++;
				sumX[label] += index % width;
				sumY[label] += index / width;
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
					if (scratchRegionIds[neighborIndex] != -1 || !IsLand(map.Tiles[neighborIndex], waterLevel))
						continue;

					scratchRegionIds[neighborIndex] = label;
					queue.Enqueue(neighborIndex);
				}
			}

			for (var i = 0; i < count; i++)
			{
				if (counts[i] == 0)
					continue;

				var centerX = sumX[i] / (double)counts[i];
				var centerY = sumY[i] / (double)counts[i];
				var bestIndex = -1;
				var bestDistance = double.PositiveInfinity;
				for (var j = 0; j < component.Count; j++)
				{
					var index = component[j];
					if (scratchRegionIds[index] != i)
						continue;

					var dx = index % width - centerX;
					var dy = index / width - centerY;
					var distance = dx * dx + dy * dy;
					if (distance < bestDistance)
					{
						bestDistance = distance;
						bestIndex = index;
					}
				}

				if (bestIndex >= 0)
					nextSeeds[i] = bestIndex;
			}

			// Keep seeds unique so Voronoi BFS queues cannot start on the same tile.
			var unique = new HashSet<int>(count);
			var seedsUnique = true;
			for (var i = 0; i < count; i++)
			{
				if (!unique.Add(nextSeeds[i]))
				{
					seedsUnique = false;
					break;
				}
			}

			if (seedsUnique)
				current = nextSeeds;

			foreach (var index in component)
				scratchRegionIds[index] = -1;

			if (!seedsUnique)
				break;
		}

		return current;
	}

	private static void UpdateSeedDistances(List<int> cells, int[] distances, int seedIndex, int width)
	{
		var seedX = seedIndex % width;
		var seedY = seedIndex / width;
		for (var i = 0; i < cells.Count; i++)
		{
			var index = cells[i];
			var dx = index % width - seedX;
			var dy = index / width - seedY;
			var distance = dx * dx + dy * dy;
			if (distance < distances[i])
				distances[i] = distance;
		}
	}

	/// <summary>
	/// Grows all seeds of one component in round-robin BFS waves so each region receives an equal
	/// quota of cells; each region stays connected to its seed.
	/// </summary>
	private static void GrowBalancedRegions(
		WorldMap map,
		List<int> component,
		List<int> seeds,
		int baseRegionId,
		float waterLevel,
		int[] regionIds,
		int[] regionSizes)
	{
		var count = seeds.Count;
		if (count == 0)
			return;

		var width = map.Width;
		var height = map.Height;
		var quotas = new int[count];
		var baseQuota = component.Count / count;
		var remainder = component.Count % count;
		for (var i = 0; i < count; i++)
			quotas[i] = baseQuota + (i < remainder ? 1 : 0);

		var counts = new int[count];
		var frontiers = new Queue<int>[count];
		for (var i = 0; i < count; i++)
		{
			frontiers[i] = new Queue<int>();
			var seed = seeds[i];
			regionIds[seed] = baseRegionId + i;
			counts[i] = 1;
			EnqueueUnassignedNeighbors(map, seed, width, height, waterLevel, regionIds, frontiers[i]);
		}

		var progress = true;
		while (progress)
		{
			progress = false;
			for (var i = 0; i < count; i++)
			{
				if (counts[i] >= quotas[i])
					continue;

				var frontier = frontiers[i];
				var next = -1;
				while (frontier.Count > 0)
				{
					var candidate = frontier.Dequeue();
					if (regionIds[candidate] != -1)
						continue;

					next = candidate;
					break;
				}

				if (next < 0)
					continue;

				regionIds[next] = baseRegionId + i;
				counts[i]++;
				progress = true;
				EnqueueUnassignedNeighbors(map, next, width, height, waterLevel, regionIds, frontier);
			}
		}

		// Rare leftover cells (blocked fronts) attach to the least-loaded adjacent region.
		var filledAny = true;
		while (filledAny)
		{
			filledAny = false;
			for (var i = 0; i < component.Count; i++)
			{
				var index = component[i];
				if (regionIds[index] != -1)
					continue;

				var bestRegionId = -1;
				var bestCount = int.MaxValue;
				var x = index % width;
				var y = index / width;
				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (nx < 0 || nx >= width || ny < 0 || ny >= height)
						continue;

					var neighborRegion = regionIds[ny * width + nx];
					if (neighborRegion < baseRegionId || neighborRegion >= baseRegionId + count)
						continue;

					var local = neighborRegion - baseRegionId;
					if (counts[local] < bestCount)
					{
						bestCount = counts[local];
						bestRegionId = neighborRegion;
					}
				}

				if (bestRegionId < 0)
					continue;

				regionIds[index] = bestRegionId;
				counts[bestRegionId - baseRegionId]++;
				filledAny = true;
			}
		}

		RebalanceRegions(map, component, baseRegionId, count, counts, regionIds);

		for (var i = 0; i < count; i++)
			regionSizes[baseRegionId + i] = counts[i];
	}

	/// <summary>
	/// Reduces size differences by moving removable boundary cells between adjacent regions whose
	/// sizes differ by at least two. Removing a cell is allowed only when its same-region
	/// neighbours remain locally connected, so neither region loses connectivity.
	/// </summary>
	private static void RebalanceRegions(
		WorldMap map,
		List<int> component,
		int baseRegionId,
		int regionCount,
		int[] counts,
		int[] regionIds)
	{
		if (regionCount <= 1)
			return;

		var width = map.Width;
		var height = map.Height;
		const int maxPasses = 64;
		for (var pass = 0; pass < maxPasses; pass++)
		{
			var changed = false;
			for (var i = 0; i < component.Count; i++)
			{
				var index = component[i];
				var fromRegion = regionIds[index];
				if (fromRegion < baseRegionId || fromRegion >= baseRegionId + regionCount)
					continue;

				var fromLocal = fromRegion - baseRegionId;
				if (counts[fromLocal] <= 1)
					continue;

				var x = index % width;
				var y = index / width;
				var bestToLocal = -1;
				var bestCount = counts[fromLocal] - 1;
				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (nx < 0 || nx >= width || ny < 0 || ny >= height)
						continue;

					var neighborRegion = regionIds[ny * width + nx];
					if (neighborRegion < baseRegionId || neighborRegion >= baseRegionId + regionCount)
						continue;

					var toLocal = neighborRegion - baseRegionId;
					if (counts[toLocal] < bestCount)
					{
						bestCount = counts[toLocal];
						bestToLocal = toLocal;
					}
				}

				if (bestToLocal < 0 || !CanRemoveCell(index, fromRegion, width, height, regionIds))
					continue;

				regionIds[index] = baseRegionId + bestToLocal;
				counts[fromLocal]--;
				counts[bestToLocal]++;
				changed = true;
			}

			if (!changed)
				break;
		}
	}

	/// <summary>Checks that a cell's same-region neighbours stay connected after removing the cell.</summary>
	private static bool CanRemoveCell(int index, int regionId, int width, int height, int[] regionIds)
	{
		Span<int> neighbors = stackalloc int[8];
		var neighborCount = 0;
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
			if (regionIds[neighborIndex] == regionId)
				neighbors[neighborCount++] = neighborIndex;
		}

		if (neighborCount <= 1)
			return true;

		// BFS across the (at most eight) neighbouring cells using 8-connectivity.
		Span<bool> visited = stackalloc bool[neighborCount];
		Span<int> queue = stackalloc int[neighborCount];
		var head = 0;
		var tail = 0;
		visited[0] = true;
		queue[tail++] = 0;
		var reached = 1;

		while (head < tail)
		{
			var current = queue[head++];
			var currentX = neighbors[current] % width;
			var currentY = neighbors[current] / width;
			for (var i = 0; i < neighborCount; i++)
			{
				if (visited[i])
					continue;

				var nx = neighbors[i] % width;
				var ny = neighbors[i] / width;
				if (Math.Abs(nx - currentX) > 1 || Math.Abs(ny - currentY) > 1)
					continue;

				visited[i] = true;
				queue[tail++] = i;
				reached++;
			}
		}

		return reached == neighborCount;
	}

	private static void EnqueueUnassignedNeighbors(
		WorldMap map,
		int index,
		int width,
		int height,
		float waterLevel,
		int[] regionIds,
		Queue<int> frontier)
	{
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
			if (regionIds[neighborIndex] != -1 || !IsLand(map.Tiles[neighborIndex], waterLevel))
				continue;

			frontier.Enqueue(neighborIndex);
		}
	}

	/// <summary>Finds the region owning the land tile closest to a minor island's centroid.</summary>
	private static int FindNearestRegion(WorldMap map, List<int> island, int[] regionIds, int regionCount)
	{
		var width = map.Width;
		long sumX = 0;
		long sumY = 0;
		foreach (var index in island)
		{
			sumX += index % width;
			sumY += index / width;
		}

		var centerX = sumX / (double)island.Count;
		var centerY = sumY / (double)island.Count;
		var bestRegionId = 0;
		var bestDistance = double.PositiveInfinity;

		for (var i = 0; i < regionIds.Length; i++)
		{
			var regionId = regionIds[i];
			if (regionId < 0 || regionId >= regionCount)
				continue;

			var dx = i % width - centerX;
			var dy = i / width - centerY;
			var distance = dx * dx + dy * dy;
			if (distance < bestDistance)
			{
				bestDistance = distance;
				bestRegionId = regionId;
			}
		}

		return bestRegionId;
	}
}
