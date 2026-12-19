namespace UnboundRealmsSharp.World;

public sealed class IceMap
{
	private readonly bool[] _isIce;

	public int Width { get; }
	public int Height { get; }

	public IceMap(int width, int height, bool[] isIce)
	{
		if (width < 1)
			throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be at least 1.");
		if (height < 1)
			throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be at least 1.");
		if (isIce is null)
			throw new ArgumentNullException(nameof(isIce));
		if (isIce.Length != width * height)
			throw new ArgumentException("Ice mask length must equal width * height.", nameof(isIce));

		Width = width;
		Height = height;
		_isIce = isIce;
	}

	public bool HasIce(int x, int y) => _isIce[y * Width + x];

	public int CountIceCells()
	{
		var count = 0;
		foreach (var isIce in _isIce)
			if (isIce)
				count++;
		return count;
	}
}
