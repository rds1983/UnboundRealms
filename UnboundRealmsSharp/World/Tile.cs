namespace UnboundRealmsSharp.World;

public sealed class Tile
{
	public float Height { get; set; }
	public float Slope { get; set; }
	public BiomeType Biome { get; set; }
	public float RiverFlow { get; set; }
	public bool IsRiver { get; set; }
	public sbyte RiverDirection { get; set; } = -1;
	public int RiverId { get; set; } = -1;
	public int LakeId { get; set; } = -1;
	public float LakeSurfaceLevel { get; set; }
	public bool IsWaterfall { get; set; }
	public float WaterfallDropMeters { get; set; }
	public bool IsIce { get; set; }
	public int RegionId { get; set; } = -1;
	public MapTileType MapTile { get; set; }

	public bool IsLake => LakeId >= 0;
}
