namespace UnboundRealmsSharp.World;

public sealed class WorldChunk
{
	private readonly WorldMap _world;

	public int ChunkX { get; }
	public int ChunkY { get; }
	public int OriginX { get; }
	public int OriginY { get; }
	public int Width { get; }
	public int Height { get; }

	public float OriginWorldX => OriginX * _world.SpacingMeters;
	public float OriginWorldY => OriginY * _world.SpacingMeters;
	public float WorldWidthMeters => (Width - 1) * _world.SpacingMeters;
	public float WorldHeightMeters => (Height - 1) * _world.SpacingMeters;
	public int SampleCount => Width * Height;

	public WorldMap World => _world;

	public Tile this[int localX, int localY]
	{
		get
		{
			if (localX < 0 || localX >= Width)
				throw new ArgumentOutOfRangeException(nameof(localX), localX, "Local X is out of range.");
			if (localY < 0 || localY >= Height)
				throw new ArgumentOutOfRangeException(nameof(localY), localY, "Local Y is out of range.");

			return _world[OriginX + localX, OriginY + localY];
		}
	}

	public IEnumerable<Tile> Tiles
	{
		get
		{
			for (var y = 0; y < Height; y++)
			for (var x = 0; x < Width; x++)
				yield return _world[OriginX + x, OriginY + y];
		}
	}

	internal WorldChunk(WorldMap world, int chunkX, int chunkY, int originX, int originY, int width, int height)
	{
		_world = world;
		ChunkX = chunkX;
		ChunkY = chunkY;
		OriginX = originX;
		OriginY = originY;
		Width = width;
		Height = height;
	}

	public bool ContainsSample(int sampleX, int sampleY) =>
		sampleX >= OriginX && sampleX < OriginX + Width &&
		sampleY >= OriginY && sampleY < OriginY + Height;
}
