namespace UnboundRealmsSharp.World;

public sealed class MapTileClassifier
{
	public const float DeepWaterDepth = 0.12f;
	public const float MountainAltitude = 0.62f;
	public const float HillAltitude = 0.32f;

	public MapTileMap Classify(
		WorldParameters parameters,
		Heightmap heightmap,
		BiomeMap biomes,
		RiverMap rivers,
		LakeMap lakes,
		WaterfallMap? waterfalls = null,
		IceMap? iceMask = null)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));
		if (heightmap is null)
			throw new ArgumentNullException(nameof(heightmap));
		if (biomes is null)
			throw new ArgumentNullException(nameof(biomes));
		if (rivers is null)
			throw new ArgumentNullException(nameof(rivers));
		if (lakes is null)
			throw new ArgumentNullException(nameof(lakes));

		parameters.Validate();

		var width = heightmap.Width;
		var height = heightmap.Height;

		if (biomes.Width != width || biomes.Height != height)
			throw new ArgumentException("Biome map dimensions must match the heightmap.", nameof(biomes));
		if (rivers.Width != width || rivers.Height != height)
			throw new ArgumentException("River map dimensions must match the heightmap.", nameof(rivers));
		if (lakes.Width != width || lakes.Height != height)
			throw new ArgumentException("Lake map dimensions must match the heightmap.", nameof(lakes));
		if (waterfalls is not null && (waterfalls.Width != width || waterfalls.Height != height))
			throw new ArgumentException("Waterfall map dimensions must match the heightmap.", nameof(waterfalls));
		if (iceMask is not null && (iceMask.Width != width || iceMask.Height != height))
			throw new ArgumentException("Ice mask dimensions must match the heightmap.", nameof(iceMask));

		var waterLevel = parameters.WaterLevel;
		var landRange = MathF.Max(1f - waterLevel, 0.0001f);
		var tiles = new MapTileType[width * height];

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var surfaceHeight = heightmap[x, y];
				var biome = biomes[x, y];
				MapTileType tile;

				if (lakes.HasLake(x, y))
				{
					var isFrozen = iceMask is not null
						? iceMask.HasIce(x, y)
						: biome == BiomeType.Snow;
					tile = isFrozen ? MapTileType.Ice : MapTileType.Lake;
				}
				else if (rivers.HasRiver(x, y))
				{
					tile = waterfalls is not null && waterfalls.HasWaterfall(x, y)
						? MapTileType.Waterfall
						: MapTileType.River;
				}
				else if (surfaceHeight <= waterLevel)
				{
					var isFrozen = iceMask is not null
						? iceMask.HasIce(x, y)
						: biome == BiomeType.Ice;
					if (isFrozen)
						tile = MapTileType.Ice;
					else if (surfaceHeight < waterLevel - DeepWaterDepth)
						tile = MapTileType.DeepWater;
					else
						tile = MapTileType.Water;
				}
				else
				{
					var altitude = Math.Clamp((surfaceHeight - waterLevel) / landRange, 0f, 1f);

					if (biome == BiomeType.Snow)
						tile = MapTileType.Snow;
					else if (altitude >= MountainAltitude)
						tile = MapTileType.Mountain;
					else if (altitude >= HillAltitude)
						tile = MapTileType.Hill;
					else
						tile = biome switch
						{
							BiomeType.Forest => MapTileType.Forest,
							BiomeType.Desert => MapTileType.Desert,
							BiomeType.Tundra => MapTileType.Tundra,
							BiomeType.Snow => MapTileType.Snow,
							_ => MapTileType.Grassland
						};
				}

				tiles[y * width + x] = tile;
			}
		}

		return new MapTileMap(width, height, tiles);
	}
}
