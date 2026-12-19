namespace UnboundRealmsSharp.World;

public sealed class WaterfallMap
{
	private readonly bool[] _isWaterfall;
	private readonly float[] _dropMeters;

	public int Width { get; }
	public int Height { get; }
	public float MinDropMeters { get; }

	public WaterfallMap(int width, int height, bool[] isWaterfall, float[] dropMeters, float minDropMeters)
	{
		if (width < 1)
			throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be at least 1.");
		if (height < 1)
			throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be at least 1.");
		if (isWaterfall is null)
			throw new ArgumentNullException(nameof(isWaterfall));
		if (dropMeters is null)
			throw new ArgumentNullException(nameof(dropMeters));
		if (isWaterfall.Length != width * height)
			throw new ArgumentException("Waterfall mask length must equal width * height.", nameof(isWaterfall));
		if (dropMeters.Length != width * height)
			throw new ArgumentException("Drop data length must equal width * height.", nameof(dropMeters));
		if (!float.IsFinite(minDropMeters) || minDropMeters <= 0f)
			throw new ArgumentOutOfRangeException(nameof(minDropMeters), minDropMeters, "Minimum drop must be a finite, positive number.");

		Width = width;
		Height = height;
		_isWaterfall = isWaterfall;
		_dropMeters = dropMeters;
		MinDropMeters = minDropMeters;
	}

	public bool HasWaterfall(int x, int y) => _isWaterfall[y * Width + x];

	public float GetDropMeters(int x, int y) => _dropMeters[y * Width + x];

	public int CountWaterfalls()
	{
		var count = 0;
		foreach (var isWaterfall in _isWaterfall)
			if (isWaterfall)
				count++;
		return count;
	}
}
