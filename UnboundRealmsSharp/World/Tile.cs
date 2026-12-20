namespace UnboundRealmsSharp.World;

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

	/// <summary>Steepest downhill slope in meters per meter.</summary>
	public float Slope { get; set; }

	public BiomeType Biome { get; set; }

	/// <summary>Accumulated D8 river flow in tile units.</summary>
	public float RiverFlow { get; set; }

	public bool IsRiver { get; set; }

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

	/// <summary>Scratch data stored by the world generator and cleared after generation.</summary>
	public object? Tag { get; set; }

	public bool IsLake => WaterBody is { Kind: WaterBodyKind.Lake };
	public bool IsPond => WaterBody is { Kind: WaterBodyKind.Pond };
	public bool IsInlandWater => WaterBody is { Kind: WaterBodyKind.Lake or WaterBodyKind.Pond };
}
