namespace UnboundRealmsSharp.World;

public sealed class WorldMapLabel
{
	public string Text { get; }
	public int TileX { get; }
	public int TileY { get; }
	public WorldMapLabelKind Kind { get; }
	public int TileCount { get; }

	public WorldMapLabel(string text, int tileX, int tileY, WorldMapLabelKind kind, int tileCount)
	{
		if (string.IsNullOrWhiteSpace(text))
			throw new ArgumentException("Label text must be non-empty.", nameof(text));
		if (tileX < 0)
			throw new ArgumentOutOfRangeException(nameof(tileX), tileX, "Tile X must be non-negative.");
		if (tileY < 0)
			throw new ArgumentOutOfRangeException(nameof(tileY), tileY, "Tile Y must be non-negative.");
		if (tileCount < 1)
			throw new ArgumentOutOfRangeException(nameof(tileCount), tileCount, "Tile count must be at least 1.");

		Text = text;
		TileX = tileX;
		TileY = tileY;
		Kind = kind;
		TileCount = tileCount;
	}
}
