namespace UnboundRealmsSharp.World;

public sealed class MapLabelGenerator
{
	public const int MinRegionSize = 1;
	public const int MinLakeSize = 24;
	public const int MinRiverSize = 16;

	public IReadOnlyList<WorldMapLabel> Generate(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var regionCount = map.RegionCount;
		var waterBodyCount = map.WaterBodyCount;

		var regionCounts = new int[regionCount];
		var regionSumX = new long[regionCount];
		var regionSumY = new long[regionCount];
		var lakeCounts = new int[waterBodyCount];
		var lakeSumX = new long[waterBodyCount];
		var lakeSumY = new long[waterBodyCount];
		var riverCounts = new int[waterBodyCount];
		var riverSumX = new long[waterBodyCount];
		var riverSumY = new long[waterBodyCount];

		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var tile = map[x, y];
				var region = tile.Region;

				if (region is not null && region.Id >= 0 && region.Id < regionCount)
				{
					regionCounts[region.Id]++;
					regionSumX[region.Id] += x;
					regionSumY[region.Id] += y;
				}

				if (tile.WaterBody is { Kind: WaterBodyKind.Lake } lake)
				{
					lakeCounts[lake.Id]++;
					lakeSumX[lake.Id] += x;
					lakeSumY[lake.Id] += y;
				}

				if (tile.WaterBody is { Kind: WaterBodyKind.River } river)
				{
					riverCounts[river.Id]++;
					riverSumX[river.Id] += x;
					riverSumY[river.Id] += y;
				}
			}
		}

		var regionBestX = CreateAnchorArray(regionCount);
		var regionBestY = CreateAnchorArray(regionCount);
		var regionBestDist = CreateDistanceArray(regionCount);
		var lakeBestX = CreateAnchorArray(waterBodyCount);
		var lakeBestY = CreateAnchorArray(waterBodyCount);
		var lakeBestDist = CreateDistanceArray(waterBodyCount);
		var riverBestX = CreateAnchorArray(waterBodyCount);
		var riverBestY = CreateAnchorArray(waterBodyCount);
		var riverBestDist = CreateDistanceArray(waterBodyCount);

		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var tile = map[x, y];
				var region = tile.Region;

				if (region is not null && region.Id >= 0 && region.Id < regionCount)
				{
					UpdateAnchor(
						region.Id, x, y, MinRegionSize,
						regionCounts, regionSumX, regionSumY,
						regionBestDist, regionBestX, regionBestY);
				}

				if (tile.WaterBody is { Kind: WaterBodyKind.Lake } lake)
				{
					UpdateAnchor(
						lake.Id, x, y, MinLakeSize,
						lakeCounts, lakeSumX, lakeSumY,
						lakeBestDist, lakeBestX, lakeBestY);
				}

				if (tile.WaterBody is { Kind: WaterBodyKind.River } river)
				{
					UpdateAnchor(
						river.Id, x, y, MinRiverSize,
						riverCounts, riverSumX, riverSumY,
						riverBestDist, riverBestX, riverBestY);
				}
			}
		}

		var labels = new List<WorldMapLabel>();
		AddLabels(
			labels,
			id =>
			{
				var region = map.GetRegion(id);
				return region.HasName ? region.Name : null;
			},
			regionCounts, regionBestX, regionBestY, WorldMapLabelKind.Region);
		AddLabels(
			labels,
			id =>
			{
				var body = map.GetWaterBody(id);
				return body.Kind == WaterBodyKind.Lake && body.HasName ? body.Name : null;
			},
			lakeCounts, lakeBestX, lakeBestY, WorldMapLabelKind.Lake);
		AddLabels(
			labels,
			id =>
			{
				var body = map.GetWaterBody(id);
				return body.Kind == WaterBodyKind.River && body.HasName ? body.Name : null;
			},
			riverCounts, riverBestX, riverBestY, WorldMapLabelKind.River);
		return labels;
	}

	private static int[] CreateAnchorArray(int count)
	{
		var values = new int[count];
		Array.Fill(values, -1);
		return values;
	}

	private static double[] CreateDistanceArray(int count)
	{
		var values = new double[count];
		Array.Fill(values, double.PositiveInfinity);
		return values;
	}

	private static void UpdateAnchor(
		int id,
		int x,
		int y,
		int minSize,
		int[] counts,
		long[] sumX,
		long[] sumY,
		double[] bestDistances,
		int[] bestX,
		int[] bestY)
	{
		var count = counts[id];
		if (count < minSize)
			return;

		var centerX = (double)sumX[id] / count;
		var centerY = (double)sumY[id] / count;
		var dx = x - centerX;
		var dy = y - centerY;
		var distance = dx * dx + dy * dy;

		if (distance < bestDistances[id])
		{
			bestDistances[id] = distance;
			bestX[id] = x;
			bestY[id] = y;
		}
	}

	private static void AddLabels(
		List<WorldMapLabel> labels,
		Func<int, string?> getName,
		int[] counts,
		int[] bestX,
		int[] bestY,
		WorldMapLabelKind kind)
	{
		var ids = new List<int>();
		for (var id = 0; id < counts.Length; id++)
		{
			if (counts[id] > 0 && bestX[id] >= 0 && !string.IsNullOrWhiteSpace(getName(id)))
				ids.Add(id);
		}

		ids.Sort((a, b) =>
		{
			var comparison = counts[b].CompareTo(counts[a]);
			return comparison != 0 ? comparison : a.CompareTo(b);
		});

		foreach (var id in ids)
			labels.Add(new WorldMapLabel(getName(id)!, bestX[id], bestY[id], kind, counts[id]));
	}
}
