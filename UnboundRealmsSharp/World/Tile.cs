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

	/// <summary>Normalized surface height in 0..1 (scaled by <see cref="WorldParameters.Elevation"/> in world space).</summary>
	public float Height { get; set; }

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

	public bool IsLake => WaterBody is { Kind: WaterBodyKind.Lake };
	public bool IsPond => WaterBody is { Kind: WaterBodyKind.Pond };
	public bool IsInlandWater => WaterBody is { Kind: WaterBodyKind.Lake or WaterBodyKind.Pond };
}
