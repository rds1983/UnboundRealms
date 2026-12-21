namespace UnboundRealms.World;

/// <summary>
/// One heightfield sample/cell of the world. Tiles reference their owning water body and region
/// directly instead of duplicating ids; the remaining fields are generation outputs consumed by
/// map tiles and the 2D map viewer.
/// </summary>
public sealed class Tile
{
	/// <summary>Column of this sample in the owning <see cref="WorldMap"/> grid.</summary>
	public int X { get; internal set; }

	/// <summary>Row of this sample in the owning <see cref="WorldMap"/> grid.</summary>
	public int Y { get; internal set; }

	/// <summary>Normalized 0..1 surface height.</summary>
	public float Height { get; set; }

	/// <summary>Normalized 0..1 temperature (0 = polar cold, 1 = equatorial heat).</summary>
	public float Temperature { get; set; } = 0.5f;

	public BiomeType Biome { get; set; }

	/// <summary>Owning ocean, lake, or pond body, or null for dry terrain.</summary>
	public WaterBody? WaterBody { get; set; }
	public Region? Region { get; set; }
	public MapTileType MapTile { get; set; }

	/// <summary>Scratch data stored by the world generator and cleared after generation.</summary>
	public object? Tag { get; set; }

	public WaterBodyKind? WaterBodyKind => WaterBody?.Kind;
}
