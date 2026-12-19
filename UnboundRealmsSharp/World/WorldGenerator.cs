namespace UnboundRealmsSharp.World;

public sealed class WorldGenerator
{
	public GeneratedWorld Generate(WorldParameters parameters)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));
		parameters.Validate();

		var heightmap = new HeightmapGenerator().Generate(parameters);
		var biomes = new BiomeClassifier().Classify(parameters, heightmap);
		var rivers = new RiverNetworkGenerator().Generate(parameters, heightmap);
		var lakeResult = new LakeGenerator().Generate(parameters, heightmap);
		var waterfalls = new WaterfallGenerator().Generate(parameters, lakeResult.Heightmap, rivers);
		var ice = new IceMaskGenerator().Generate(parameters, lakeResult.Heightmap, lakeResult.Lakes);
		var mapTiles = new MapTileClassifier().Classify(
			parameters,
			lakeResult.Heightmap,
			biomes,
			rivers,
			lakeResult.Lakes,
			waterfalls,
			ice);

		return new GeneratedWorld(
			parameters,
			lakeResult.Heightmap,
			biomes,
			rivers,
			lakeResult.Lakes,
			waterfalls,
			ice,
			mapTiles);
	}
}
