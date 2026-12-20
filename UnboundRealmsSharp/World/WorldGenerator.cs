namespace UnboundRealmsSharp.World;

public sealed class WorldGenerator
{
	public WorldMap Generate(WorldParameters parameters)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));
		parameters.Validate();

		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		new LakeBasinShaper().Generate(map);
		new BiomeClassifier().Classify(map);
		new RiverNetworkGenerator().Generate(map);
		new LakeGenerator().Generate(map);
		new WaterBodyGenerator().Generate(map);
		new WaterfallGenerator().Generate(map);
		new IceMaskGenerator().Generate(map);
		new MapTileClassifier().Classify(map);
		new RegionPartitioner().Generate(map);
		new WorldNaming().Assign(map);
		return map;
	}
}
