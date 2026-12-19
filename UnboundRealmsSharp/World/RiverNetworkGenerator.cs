namespace UnboundRealmsSharp.World;

public sealed class RiverNetworkGenerator
{
	public const float DefaultRiverThreshold = 96f;

	public float RiverThreshold { get; }

	public RiverNetworkGenerator(float riverThreshold = DefaultRiverThreshold)
	{
		if (!float.IsFinite(riverThreshold) || riverThreshold <= 0f)
			throw new ArgumentOutOfRangeException(nameof(riverThreshold), riverThreshold, "River threshold must be a finite, positive number.");

		RiverThreshold = riverThreshold;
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
		map.RiverThreshold = RiverThreshold;

		foreach (var tile in map.Tiles)
		{
			tile.RiverFlow = 0f;
			tile.IsRiver = false;
			tile.RiverDirection = -1;
			tile.RiverId = -1;
			tile.Slope = 0f;
		}

		var downstream = new int[count];
		Array.Fill(downstream, -1);

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var tile = map[x, y];
				if (tile.Height <= waterLevel)
					continue;

				var bestSlope = 0f;
				var bestDirection = -1;

				for (var d = 0; d < WorldMap.Directions.Length; d++)
				{
					var (dx, dy) = WorldMap.Directions[d];
					var nx = x + dx;
					var ny = y + dy;
					if (nx < 0 || nx >= width || ny < 0 || ny >= height)
						continue;

					var drop = tile.Height - map[nx, ny].Height;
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

				if (bestDirection >= 0)
				{
					var (dx, dy) = WorldMap.Directions[bestDirection];
					tile.RiverDirection = (sbyte)bestDirection;
					tile.Slope = bestSlope * slopeScale;
					downstream[y * width + x] = (y + dy) * width + (x + dx);
				}
			}
		}

		var flow = new float[count];
		Array.Fill(flow, 1f);

		var keys = new float[count];
		var order = new int[count];
		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var index = y * width + x;
				keys[index] = map[x, y].Height;
				order[index] = index;
			}
		}

		Array.Sort(keys, order);

		for (var i = count - 1; i >= 0; i--)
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
				tile.IsRiver = tile.Height > waterLevel && flow[index] >= RiverThreshold;
			}
		}
	}
}
