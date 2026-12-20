namespace UnboundRealmsSharp.World;

internal enum Direction
{
	Left,
	Right,
	Top,
	Bottom
}

internal sealed class River
{
	public int Length;
	public readonly List<Tile> Tiles;
	public readonly int ID;

	public int Intersections;
	public float TurnCount;
	public Direction CurrentDirection;

	public River(int id)
	{
		ID = id;
		Tiles = [];
	}

	public void AddTile(Tile tile)
	{
		tile.SetRiverPath(this);
		Tiles.Add(tile);
	}
}

internal sealed class RiverGroup
{
	public readonly List<River> Rivers = [];
}
