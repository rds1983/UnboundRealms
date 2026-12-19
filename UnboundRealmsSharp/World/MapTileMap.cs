namespace UnboundRealmsSharp.World;

public sealed class MapTileMap
{
	private readonly MapTileType[] _tiles;

	public int Width { get; }
	public int Height { get; }

	public MapTileMap(int width, int height, MapTileType[] tiles)
	{
		if (width < 1)
			throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be at least 1.");
		if (height < 1)
			throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be at least 1.");
		if (tiles is null)
			throw new ArgumentNullException(nameof(tiles));
		if (tiles.Length != width * height)
			throw new ArgumentException("Tile data length must equal width * height.", nameof(tiles));

		Width = width;
		Height = height;
		_tiles = tiles;
	}

	public MapTileType this[int x, int y] => _tiles[y * Width + x];

	public int Count(MapTileType type)
	{
		var count = 0;
		foreach (var tile in _tiles)
			if (tile == type)
				count++;
		return count;
	}
}
