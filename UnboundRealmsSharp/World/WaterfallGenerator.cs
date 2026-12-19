namespace UnboundRealmsSharp.World;

public sealed class WaterfallGenerator
{
	public const float DefaultMinSlope = 0.5f;

	public float MinSlope { get; }

	public WaterfallGenerator(float minSlope = DefaultMinSlope)
	{
		if (!float.IsFinite(minSlope) || minSlope <= 0f)
			throw new ArgumentOutOfRangeException(nameof(minSlope), minSlope, "Minimum slope must be a finite, positive number.");

		MinSlope = minSlope;
	}

	public void Generate(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var parameters = map.Parameters;

		foreach (var tile in map.Tiles)
		{
			tile.IsWaterfall = false;
			tile.WaterfallDropMeters = 0f;
		}

		for (var y = 0; y < map.Height; y++)
		{
			for (var x = 0; x < map.Width; x++)
			{
				var tile = map[x, y];
				if (!tile.IsRiver || tile.Slope < MinSlope)
					continue;
				if (!map.TryGetDownhill(x, y, out var nx, out var ny))
					continue;

				var drop = tile.Height - map[nx, ny].Height;
				if (drop <= 0f)
					continue;

				tile.IsWaterfall = true;
				tile.WaterfallDropMeters = drop * parameters.Elevation;
			}
		}
	}
}
