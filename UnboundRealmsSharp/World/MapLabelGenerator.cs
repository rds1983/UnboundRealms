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
		var lakeCount = map.LakeCount;
		var riverCount = map.RiverCount;

		var regionCounts = new int[regionCount];
		var regionSumX = new long[regionCount];
		var regionSumY = new long[regionCount];
		var lakeCounts = new int[lakeCount];
		var lakeSumX = new long[lakeCount];
		var lakeSumY = new long[lakeCount];
		var riverCounts = new int[riverCount];
		var riverSumX = new long[riverCount];
		var riverSumY = new long[riverCount];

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

				if (tile.IsLake && tile.LakeId >= 0 && tile.LakeId < lakeCount)
				{
					lakeCounts[tile.LakeId]++;
					lakeSumX[tile.LakeId] += x;
					lakeSumY[tile.LakeId] += y;
				}

				if (tile.RiverId >= 0 && tile.RiverId < riverCount)
				{
					riverCounts[tile.RiverId]++;
					riverSumX[tile.RiverId] += x;
					riverSumY[tile.RiverId] += y;
				}
			}
		}

		var regionBestX = CreateAnchorArray(regionCount);
		var regionBestY = CreateAnchorArray(regionCount);
		var regionBestDist = CreateDistanceArray(regionCount);
		var lakeBestX = CreateAnchorArray(lakeCount);
		var lakeBestY = CreateAnchorArray(lakeCount);
		var lakeBestDist = CreateDistanceArray(lakeCount);
		var riverBestX = CreateAnchorArray(riverCount);
		var riverBestY = CreateAnchorArray(riverCount);
		var riverBestDist = CreateDistanceArray(riverCount);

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

				if (tile.IsLake && tile.LakeId >= 0 && tile.LakeId < lakeCount)
				{
					UpdateAnchor(
						tile.LakeId, x, y, MinLakeSize,
						lakeCounts, lakeSumX, lakeSumY,
						lakeBestDist, lakeBestX, lakeBestY);
				}

				if (tile.RiverId >= 0 && tile.RiverId < riverCount)
				{
					UpdateAnchor(
						tile.RiverId, x, y, MinRiverSize,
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
			id => map.LakeNames.TryGetValue(id, out var name) ? name : null,
			lakeCounts, lakeBestX, lakeBestY, WorldMapLabelKind.Lake);
		AddLabels(
			labels,
			id => map.RiverNames.TryGetValue(id, out var name) ? name : null,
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
