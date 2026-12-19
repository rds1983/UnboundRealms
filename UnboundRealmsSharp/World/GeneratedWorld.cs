namespace UnboundRealmsSharp.World;

public sealed class GeneratedWorld
{
	public WorldParameters Parameters { get; }
	public Heightmap Heightmap { get; }
	public BiomeMap Biomes { get; }
	public RiverMap Rivers { get; }
	public LakeMap Lakes { get; }
	public WaterfallMap Waterfalls { get; }
	public IceMap Ice { get; }
	public MapTileMap MapTiles { get; }

	public GeneratedWorld(
		WorldParameters parameters,
		Heightmap heightmap,
		BiomeMap biomes,
		RiverMap rivers,
		LakeMap lakes,
		WaterfallMap waterfalls,
		IceMap ice,
		MapTileMap mapTiles)
	{
		Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
		Heightmap = heightmap ?? throw new ArgumentNullException(nameof(heightmap));
		Biomes = biomes ?? throw new ArgumentNullException(nameof(biomes));
		Rivers = rivers ?? throw new ArgumentNullException(nameof(rivers));
		Lakes = lakes ?? throw new ArgumentNullException(nameof(lakes));
		Waterfalls = waterfalls ?? throw new ArgumentNullException(nameof(waterfalls));
		Ice = ice ?? throw new ArgumentNullException(nameof(ice));
		MapTiles = mapTiles ?? throw new ArgumentNullException(nameof(mapTiles));
	}
}
