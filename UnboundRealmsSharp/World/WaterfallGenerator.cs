namespace UnboundRealmsSharp.World;

public sealed class WaterfallGenerator
{
	public const float DefaultMinSlope = 0.5f;
	private const float DiagonalDistance = 1.41421356f;

	public float MinSlope { get; }

	public WaterfallGenerator(float minSlope = DefaultMinSlope)
	{
		if (!float.IsFinite(minSlope) || minSlope <= 0f)
			throw new ArgumentOutOfRangeException(nameof(minSlope), minSlope, "Minimum slope must be a finite, positive number.");

		MinSlope = minSlope;
	}

	public WaterfallMap Generate(WorldParameters parameters, Heightmap heightmap, RiverMap riverMap)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));
		if (heightmap is null)
			throw new ArgumentNullException(nameof(heightmap));
		if (riverMap is null)
			throw new ArgumentNullException(nameof(riverMap));
		if (riverMap.Width != heightmap.Width || riverMap.Height != heightmap.Height)
			throw new ArgumentException("River map dimensions must match the heightmap.", nameof(riverMap));
		parameters.Validate();

		var width = heightmap.Width;
		var height = heightmap.Height;
		var count = width * height;
		var spacing = parameters.WorldSizeMeters / (width - 1);
		var isWaterfall = new bool[count];
		var dropMeters = new float[count];

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				if (!riverMap.HasRiver(x, y))
					continue;
				if (!riverMap.TryGetDownhill(x, y, out var nx, out var ny))
					continue;

				var drop = heightmap[x, y] - heightmap[nx, ny];
				if (drop <= 0f)
					continue;

				var horizontalDistance = nx != x && ny != y
					? spacing * DiagonalDistance
					: spacing;
				var dropInMeters = drop * parameters.Elevation;
				var slope = dropInMeters / horizontalDistance;
				if (slope < MinSlope)
					continue;

				var index = y * width + x;
				isWaterfall[index] = true;
				dropMeters[index] = dropInMeters;
			}
		}

		return new WaterfallMap(width, height, isWaterfall, dropMeters, MinSlope);
	}
}
