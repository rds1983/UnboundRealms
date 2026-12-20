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

	/// <summary>Owning ocean, lake, pond, or river body, or null for dry terrain.</summary>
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
	public bool IsRiver => WaterBody is { Kind: WaterBodyKind.River };
	public bool IsInlandWater => WaterBody is { Kind: WaterBodyKind.Lake or WaterBodyKind.Pond };
}
