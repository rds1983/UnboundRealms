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
		var mapTiles = new MapTileClassifier().Classify(
			parameters,
			lakeResult.Heightmap,
			biomes,
			rivers,
			lakeResult.Lakes);

		return new GeneratedWorld(
			parameters,
			lakeResult.Heightmap,
			biomes,
			rivers,
			lakeResult.Lakes,
			mapTiles);
	}
}
