namespace UnboundRealmsSharp.World;

public sealed class RegionPartitioner
{
	public const int MaxAutoRegions = 16;
	private const int SeedSalt = 1009;

	public int? DesiredRegionCount { get; }

	public RegionPartitioner(int? desiredRegionCount = null)
	{
		if (desiredRegionCount is not null && desiredRegionCount < 1)
			throw new ArgumentOutOfRangeException(nameof(desiredRegionCount), desiredRegionCount, "Desired region count must be at least 1.");

		DesiredRegionCount = desiredRegionCount;
	}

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

		var landIndices = new List<int>();
		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				if (IsLand(map[x, y], waterLevel))
					landIndices.Add(y * width + x);
			}
		}

		if (landIndices.Count == 0)
			return;

		var requested = DesiredRegionCount ?? Math.Clamp(parameters.Size / 2, 1, MaxAutoRegions);
		var regionTarget = Math.Min(requested, landIndices.Count);

		var seeds = SelectSeeds(landIndices, width, regionTarget, parameters.Seed);
		var regionIds = new int[tileCount];
		Array.Fill(regionIds, -1);
		var queue = new Queue<int>();
		var regionCount = 0;

		foreach (var seed in seeds)
		{
			regionIds[seed] = regionCount++;
			queue.Enqueue(seed);
		}

		GrowRegions(map, waterLevel, regionIds, queue);

		foreach (var index in landIndices)
		{
			if (regionIds[index] != -1)
				continue;

			regionIds[index] = regionCount++;
			queue.Enqueue(index);
			GrowRegions(map, waterLevel, regionIds, queue);
		}

		var sizes = new int[regionCount];
		for (var i = 0; i < tileCount; i++)
		{
			if (regionIds[i] >= 0)
				sizes[regionIds[i]]++;
		}

		var regions = new Region[regionCount];
		for (var regionId = 0; regionId < regionCount; regionId++)
			regions[regionId] = map.AddRegion(sizes[regionId]);

		for (var i = 0; i < tileCount; i++)
		{
			if (regionIds[i] >= 0)
				map.Tiles[i].Region = regions[regionIds[i]];
		}
	}

	private static bool IsLand(Tile tile, float waterLevel) => tile.IsInlandWater || tile.Height > waterLevel;

	private static List<int> SelectSeeds(List<int> landIndices, int width, int count, int seed)
	{
		var random = new WorldRandom(unchecked(seed + SeedSalt));
		var seeds = new List<int>(count);
		var distances = new int[landIndices.Count];
		Array.Fill(distances, int.MaxValue);

		var first = landIndices[random.NextInt(0, landIndices.Count)];
		seeds.Add(first);
		UpdateDistances(landIndices, distances, first, width);

		while (seeds.Count < count)
		{
			var bestPosition = -1;
			var bestDistance = -1;
			for (var i = 0; i < landIndices.Count; i++)
			{
				if (distances[i] > bestDistance)
				{
					bestDistance = distances[i];
					bestPosition = i;
				}
			}

			if (bestPosition < 0 || bestDistance <= 0)
				break;

			var nextSeed = landIndices[bestPosition];
			seeds.Add(nextSeed);
			UpdateDistances(landIndices, distances, nextSeed, width);
		}

		return seeds;
	}

	private static void UpdateDistances(List<int> landIndices, int[] distances, int seedIndex, int width)
	{
		var seedX = seedIndex % width;
		var seedY = seedIndex / width;
		for (var i = 0; i < landIndices.Count; i++)
		{
			var index = landIndices[i];
			var dx = index % width - seedX;
			var dy = index / width - seedY;
			var distance = dx * dx + dy * dy;
			if (distance < distances[i])
				distances[i] = distance;
		}
	}

	private static void GrowRegions(WorldMap map, float waterLevel, int[] regionIds, Queue<int> queue)
	{
		var width = map.Width;
		var height = map.Height;

		while (queue.Count > 0)
		{
			var index = queue.Dequeue();
			var regionId = regionIds[index];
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
				if (regionIds[neighborIndex] != -1)
					continue;

				var neighbor = map.Tiles[neighborIndex];
				if (!IsLand(neighbor, waterLevel))
					continue;

				regionIds[neighborIndex] = regionId;
				queue.Enqueue(neighborIndex);
			}
		}
	}
}
