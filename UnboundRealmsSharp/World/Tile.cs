namespace UnboundRealmsSharp.World;

/// <summary>Classification of a tile's terrain height, populated by the Wrapped world generator.</summary>
public enum HeightType
{
	Unknown = 0,
	DeepWater = 1,
	ShallowWater = 2,
	Sand = 3,
	Grass = 4,
	Forest = 5,
	Rock = 6,
	Snow = 7,
	River = 8
}

/// <summary>Temperature band derived from the wrapped heat map.</summary>
public enum HeatType
{
	Coldest = 0,
	Colder = 1,
	Cold = 2,
	Warm = 3,
	Warmer = 4,
	Warmest = 5
}

/// <summary>Humidity band derived from the wrapped moisture map.</summary>
public enum MoistureType
{
	Dryest = 0,
	Dryer = 1,
	Dry = 2,
	Wet = 3,
	Wetter = 4,
	Wettest = 5
}

/// <summary>
/// One heightfield sample/cell of the world. Tiles reference their owning water body and region
/// directly instead of duplicating ids; the remaining fields are generation outputs consumed by
/// map tiles, ice rendering, rivers, waterfalls, and the 2D map viewer.
/// </summary>
public sealed class Tile
{
	/// <summary>Column of this sample in the owning <see cref="WorldMap"/> grid.</summary>
	public int X { get; internal set; }

	/// <summary>Row of this sample in the owning <see cref="WorldMap"/> grid.</summary>
	public int Y { get; internal set; }

	/// <summary>Normalized 0..1 surface height.</summary>
	public float Height { get; set; }

	/// <summary>Temperature value from the wrapped heat map; generation-only.</summary>
	public float HeatValue { get; set; }

	/// <summary>Terrain height band from the wrapped generator; not persisted in saved worlds.</summary>
	public HeightType HeightType { get; set; }

	/// <summary>Temperature band from the wrapped heat map; not persisted in saved worlds.</summary>
	public HeatType HeatType { get; set; }

	/// <summary>Humidity band from the wrapped moisture map; not persisted in saved worlds.</summary>
	public MoistureType MoistureType { get; set; }

	/// <summary>Normalized 0..1 moisture value used to derive <see cref="MoistureType"/>; generation-only.</summary>
	public float MoistureValue { get; set; }

	/// <summary>Steepest downhill slope in meters per meter.</summary>
	public float Slope { get; set; }

	public BiomeType Biome { get; set; }

	/// <summary>False for water and river tiles; generation-only.</summary>
	public bool Collidable { get; set; }

	/// <summary>Wrapped neighbor references assigned by the wrapped generator; generation-only.</summary>
	public Tile? Top { get; set; }
	public Tile? Bottom { get; set; }
	public Tile? Left { get; set; }
	public Tile? Right { get; set; }

	/// <summary>Rivers passing through this tile; generation-only.</summary>
	internal List<River> Rivers { get; } = [];

	/// <summary>Accumulated D8 river flow in tile units.</summary>
	public float RiverFlow { get; set; }

	public bool IsRiver { get; set; }

	/// <summary>Width class (0..4) assigned by the wrapped river digger; generation-only.</summary>
	public int RiverSize { get; set; }

	/// <summary>Index into <see cref="WorldMap.Directions"/> or -1 when there is no downhill neighbor.</summary>
	public sbyte RiverDirection { get; set; } = -1;

	/// <summary>River system id, or -1 when the tile is not part of a river.</summary>
	public int RiverId { get; set; } = -1;

	/// <summary>Owning lake/pond/ocean body, or null for dry terrain and rivers.</summary>
	public WaterBody? WaterBody { get; set; }
	public bool IsWaterfall { get; set; }
	public float WaterfallDropMeters { get; set; }
	public bool IsIce { get; set; }
	public Region? Region { get; set; }
	public MapTileType MapTile { get; set; }

	internal void SetRiverPath(River river)
	{
		if (!Collidable)
			return;

		if (!Rivers.Contains(river))
			Rivers.Add(river);
	}

	private void SetRiverTile(River river)
	{
		SetRiverPath(river);
		HeightType = HeightType.River;
		Collidable = false;
	}

	internal void DigRiver(River river, int size)
	{
		SetRiverTile(river);
		RiverSize = size;

		if (size == 1)
		{
			if (Bottom != null)
			{
				Bottom.SetRiverTile(river);
				if (Bottom.Right != null) Bottom.Right.SetRiverTile(river);
			}
			if (Right != null) Right.SetRiverTile(river);
		}

		if (size == 2)
		{
			if (Bottom != null)
			{
				Bottom.SetRiverTile(river);
				if (Bottom.Right != null) Bottom.Right.SetRiverTile(river);
			}
			if (Right != null)
				Right.SetRiverTile(river);
			if (Top != null)
			{
				Top.SetRiverTile(river);
				if (Top.Left != null) Top.Left.SetRiverTile(river);
				if (Top.Right != null) Top.Right.SetRiverTile(river);
			}
			if (Left != null)
			{
				Left.SetRiverTile(river);
				if (Left.Bottom != null) Left.Bottom.SetRiverTile(river);
			}
		}

		if (size == 3)
		{
			if (Bottom != null)
			{
				Bottom.SetRiverTile(river);
				if (Bottom.Right != null) Bottom.Right.SetRiverTile(river);
				if (Bottom.Bottom != null)
				{
					Bottom.Bottom.SetRiverTile(river);
					if (Bottom.Bottom.Right != null) Bottom.Bottom.Right.SetRiverTile(river);
				}
			}
			if (Right != null)
			{
				Right.SetRiverTile(river);
				if (Right.Right != null)
				{
					Right.Right.SetRiverTile(river);
					if (Right.Right.Bottom != null) Right.Right.Bottom.SetRiverTile(river);
				}
			}
			if (Top != null)
			{
				Top.SetRiverTile(river);
				if (Top.Left != null) Top.Left.SetRiverTile(river);
				if (Top.Right != null) Top.Right.SetRiverTile(river);
			}
			if (Left != null)
			{
				Left.SetRiverTile(river);
				if (Left.Bottom != null) Left.Bottom.SetRiverTile(river);
			}
		}

		if (size == 4)
		{
			if (Bottom != null)
			{
				Bottom.SetRiverTile(river);
				if (Bottom.Right != null) Bottom.Right.SetRiverTile(river);
				if (Bottom.Bottom != null)
				{
					Bottom.Bottom.SetRiverTile(river);
					if (Bottom.Bottom.Right != null) Bottom.Bottom.Right.SetRiverTile(river);
				}
			}
			if (Right != null)
			{
				Right.SetRiverTile(river);
				if (Right.Right != null)
				{
					Right.Right.SetRiverTile(river);
					if (Right.Right.Bottom != null) Right.Right.Bottom.SetRiverTile(river);
				}
			}
			if (Top != null)
			{
				Top.SetRiverTile(river);
				if (Top.Right != null)
				{
					Top.Right.SetRiverTile(river);
					if (Top.Right.Right != null) Top.Right.Right.SetRiverTile(river);
				}
				if (Top.Top != null)
				{
					Top.Top.SetRiverTile(river);
					if (Top.Top.Right != null) Top.Top.Right.SetRiverTile(river);
				}
			}
			if (Left != null)
			{
				Left.SetRiverTile(river);
				if (Left.Bottom != null)
				{
					Left.Bottom.SetRiverTile(river);
					if (Left.Bottom.Bottom != null) Left.Bottom.Bottom.SetRiverTile(river);
				}

				if (Left.Left != null)
				{
					Left.Left.SetRiverTile(river);
					if (Left.Left.Bottom != null) Left.Left.Bottom.SetRiverTile(river);
					if (Left.Left.Top != null) Left.Left.Top.SetRiverTile(river);
				}

				if (Left.Top != null)
				{
					Left.Top.SetRiverTile(river);
					if (Left.Top.Top != null) Left.Top.Top.SetRiverTile(river);
				}
			}
		}
	}

	internal int GetRiverNeighborCount(River river)
	{
		var count = 0;
		if (Left != null && Left.Rivers.Count > 0 && Left.Rivers.Contains(river))
			count++;
		if (Right != null && Right.Rivers.Count > 0 && Right.Rivers.Contains(river))
			count++;
		if (Top != null && Top.Rivers.Count > 0 && Top.Rivers.Contains(river))
			count++;
		if (Bottom != null && Bottom.Rivers.Count > 0 && Bottom.Rivers.Contains(river))
			count++;
		return count;
	}

	internal Direction GetLowestNeighbor(WorldGenerator generator)
	{
		var left = generator.GetHeightValue(Left);
		var right = generator.GetHeightValue(Right);
		var bottom = generator.GetHeightValue(Bottom);
		var top = generator.GetHeightValue(Top);

		if (left < right && left < top && left < bottom)
			return Direction.Left;
		else if (right < left && right < top && right < bottom)
			return Direction.Right;
		else if (top < left && top < right && top < bottom)
			return Direction.Top;
		else if (bottom < top && bottom < right && bottom < left)
			return Direction.Bottom;
		else
			return Direction.Bottom;
	}

	public bool IsLake => WaterBody is { Kind: WaterBodyKind.Lake };
	public bool IsPond => WaterBody is { Kind: WaterBodyKind.Pond };
	public bool IsInlandWater => WaterBody is { Kind: WaterBodyKind.Lake or WaterBodyKind.Pond };
}
