using TinkerWorX.AccidentalNoiseLibrary;

namespace UnboundRealmsSharp.World;

/// <summary>
/// World generator ported from WorldGeneratorFinal's Wrapped variant
/// (https://github.com/jongallant/WorldGeneratorFinal, MIT; see Licenses/libraries.md).
/// It samples 4D toroidal noise to generate height, heat, and moisture maps, loads the terrain
/// tiles, grows and digs rivers, adjusts moisture around rivers, and assigns climate biomes.
/// The tile grid wraps on both axes for noise and neighbor traversal; regions and names are
/// generated afterwards by the retained <see cref="RegionPartitioner"/> and <see cref="WorldNaming"/>.
/// </summary>
public sealed class WorldGenerator
{
	/// <summary>Number of generation passes reported by the map-level <see cref="Generate(WorldMap, Action{string})"/> overload.</summary>
	public const int StageCount = 6;

	private const int TotalSteps = StageCount + 2;

	// Height map parameters from WorldGeneratorFinal's Generator.cs.
	private const int TerrainOctaves = 6;
	private const double TerrainFrequency = 1.25;
	private const float Sand = 0.5f;
	private const float Grass = 0.7f;
	private const float Forest = 0.8f;
	private const float Rock = 0.9f;

	// Original Wrapped thresholds use DeepWater = 0.2 and ShallowWater = 0.4 (ratio 0.5).
	private const float DeepWaterRatio = 0.5f;

	// Heat map parameters.
	private const int HeatOctaves = 4;
	private const double HeatFrequency = 3.0;
	private const float ColdestValue = 0.05f;
	private const float ColderValue = 0.18f;
	private const float ColdValue = 0.4f;
	private const float WarmValue = 0.6f;
	private const float WarmerValue = 0.8f;

	// Moisture map parameters.
	private const int MoistureOctaves = 4;
	private const double MoistureFrequency = 3.0;
	private const float DryerValue = 0.27f;
	private const float DryValue = 0.4f;
	private const float WetValue = 0.6f;
	private const float WetterValue = 0.8f;
	private const float WettestValue = 0.9f;

	// River parameters.
	private const int RiverCount = 40;
	private const float MinRiverHeight = 0.6f;
	private const int MaxRiverAttempts = 1000;
	private const int MinRiverTurns = 18;
	private const int MinRiverLength = 20;
	private const int MaxRiverIntersections = 2;

	private static readonly WrappedBiome[,] BiomeTable =
	{
		// COLDEST     COLDER       COLD            WARM            WARMER            WARMEST
		{ WrappedBiome.Ice, WrappedBiome.Tundra, WrappedBiome.Grassland, WrappedBiome.Desert, WrappedBiome.Desert, WrappedBiome.Desert }, // DRYEST
		{ WrappedBiome.Ice, WrappedBiome.Tundra, WrappedBiome.Grassland, WrappedBiome.Desert, WrappedBiome.Desert, WrappedBiome.Desert }, // DRYER
		{ WrappedBiome.Ice, WrappedBiome.Tundra, WrappedBiome.Woodland, WrappedBiome.Woodland, WrappedBiome.Savanna, WrappedBiome.Savanna }, // DRY
		{ WrappedBiome.Ice, WrappedBiome.Tundra, WrappedBiome.BorealForest, WrappedBiome.Woodland, WrappedBiome.Savanna, WrappedBiome.Savanna }, // WET
		{ WrappedBiome.Ice, WrappedBiome.Tundra, WrappedBiome.BorealForest, WrappedBiome.SeasonalForest, WrappedBiome.TropicalRainforest, WrappedBiome.TropicalRainforest }, // WETTER
		{ WrappedBiome.Ice, WrappedBiome.Tundra, WrappedBiome.BorealForest, WrappedBiome.TemperateRainforest, WrappedBiome.TropicalRainforest, WrappedBiome.TropicalRainforest } // WETTEST
	};

	private WorldMap _map = null!;
	private WorldRandom _random = null!;

	private ImplicitFractal _heightMap = null!;
	private ImplicitCombiner _heatMap = null!;
	private ImplicitFractal _moistureMap = null!;

	private float[] _heightData = [];
	private float[] _heatData = [];
	private float[] _moistureData = [];
	private float _heightMin;
	private float _heightMax;
	private float _heatMin;
	private float _heatMax;
	private float _moistureMin;
	private float _moistureMax;

	private float _deepWater;
	private float _shallowWater;

	private readonly List<RiverGroup> _riverGroups = [];
	private List<River>?[] _tileRivers = [];

	private enum WrappedBiome
	{
		Desert,
		Savanna,
		TropicalRainforest,
		Grassland,
		Woodland,
		SeasonalForest,
		TemperateRainforest,
		BorealForest,
		Tundra,
		Ice
	}

	private enum Direction
	{
		Left,
		Right,
		Top,
		Bottom
	}

	private sealed class River
	{
		public int Length;
		public readonly List<Tile> Tiles = [];
		public readonly int ID;
		public int Intersections;
		public float TurnCount;
		public Direction CurrentDirection;

		public River(int id)
		{
			ID = id;
		}
	}

	private sealed class RiverGroup
	{
		public readonly List<River> Rivers = [];
	}

	/// <summary>
	/// Generates a complete deterministic world from <paramref name="parameters"/> using the
	/// wrapped world generator, then partitions land into regions and assigns names.
	/// </summary>
	/// <param name="parameters">World shape, climate, and water settings.</param>
	/// <param name="progress">
	/// Optional callback invoked once before each generation pass. It runs on the caller's thread
	/// and is useful for reporting stage progress when generation is performed off the UI thread.
	/// </param>
	public WorldMap Generate(WorldParameters parameters, Action<WorldGenerationProgress>? progress = null)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));
		parameters.Validate();

		var map = new WorldMap(parameters);
		var step = 0;
		Generate(map, stage => Report(progress, stage, ++step));
		Report(progress, "Regions", ++step);
		new RegionPartitioner().Generate(map);
		Report(progress, "Naming", ++step);
		new WorldNaming().Assign(map);
		return map;
	}

	private static void Report(Action<WorldGenerationProgress>? progress, string stage, int step) =>
		progress?.Invoke(new WorldGenerationProgress(stage, step, TotalSteps));

	/// <summary>
	/// Runs the wrapped world generation passes on <paramref name="map"/>: climate maps, tile
	/// loading, rivers and river moisture, biomes, ocean water body, and map-tile classification.
	/// Regions and names are not generated; use the <see cref="Generate(WorldParameters, Action{WorldGenerationProgress})"/>
	/// overload for the complete pipeline.
	/// </summary>
	/// <param name="map">World map to populate.</param>
	/// <param name="reportStage">
	/// Optional callback invoked with the name of each pass before it runs (exactly
	/// <see cref="StageCount"/> calls).
	/// </param>
	public void Generate(WorldMap map, Action<string>? reportStage = null)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		_map = map;
		_map.Parameters.Validate();
		_random = new WorldRandom(_map.Parameters.Seed);

		reportStage?.Invoke("Climate maps");
		GenerateClimateMaps();

		reportStage?.Invoke("Tiles");
		LoadTiles();

		reportStage?.Invoke("Rivers");
		GenerateRiversAndMoisture();

		reportStage?.Invoke("Biomes");
		GenerateBiomes();

		reportStage?.Invoke("Water bodies");
		GenerateWaterBody();

		reportStage?.Invoke("Map tiles");
		new MapTileClassifier().Classify(_map);
	}

	/// <summary>
	/// Samples the wrapped height, heat, and moisture maps. The 4D noise coordinates trace a torus
	/// (X/Z from the cosine pair, Y/W from the sine pair), so the terrain wraps seamlessly on both axes.
	/// </summary>
	private void GenerateClimateMaps()
	{
		var seed = _map.Parameters.Seed;
		var width = _map.Width;
		var height = _map.Height;
		var count = width * height;

		_heightMap = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = TerrainOctaves,
			Frequency = TerrainFrequency,
			Seed = seed
		};

		var gradient = new ImplicitGradient(1, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1);
		var heatFractal = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = HeatOctaves,
			Frequency = HeatFrequency,
			Seed = seed
		};

		_heatMap = new ImplicitCombiner(CombinerType.Multiply);
		_heatMap.AddSource(gradient);
		_heatMap.AddSource(heatFractal);

		_moistureMap = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = MoistureOctaves,
			Frequency = MoistureFrequency,
			Seed = seed
		};

		_heightData = new float[count];
		_heatData = new float[count];
		_moistureData = new float[count];
		_heightMin = float.PositiveInfinity;
		_heightMax = float.NegativeInfinity;
		_heatMin = float.PositiveInfinity;
		_heatMax = float.NegativeInfinity;
		_moistureMin = float.PositiveInfinity;
		_moistureMax = float.NegativeInfinity;

		const float x1 = 0f;
		const float x2 = 2f;
		const float y1 = 0f;
		const float y2 = 2f;
		const float dx = x2 - x1;
		const float dy = y2 - y1;
		var twoPi = MathF.PI * 2f;

		// Use Width - 1 / Height - 1 so the first and last samples close the torus exactly.
		for (var y = 0; y < height; y++)
		{
			var t = y / (float)(height - 1);
			var ny = y1 + MathF.Cos(t * twoPi) * dy / twoPi;
			var nw = y1 + MathF.Sin(t * twoPi) * dy / twoPi;

			for (var x = 0; x < width; x++)
			{
				var s = x / (float)(width - 1);
				var nx = x1 + MathF.Cos(s * twoPi) * dx / twoPi;
				var nz = x1 + MathF.Sin(s * twoPi) * dx / twoPi;

				var heightValue = (float)_heightMap.Get(nx, ny, nz, nw);
				var heatValue = (float)_heatMap.Get(nx, ny, nz, nw);
				var moistureValue = (float)_moistureMap.Get(nx, ny, nz, nw);

				var index = y * width + x;
				_heightData[index] = heightValue;
				_heatData[index] = heatValue;
				_moistureData[index] = moistureValue;

				if (heightValue < _heightMin) _heightMin = heightValue;
				if (heightValue > _heightMax) _heightMax = heightValue;
				if (heatValue < _heatMin) _heatMin = heatValue;
				if (heatValue > _heatMax) _heatMax = heatValue;
				if (moistureValue < _moistureMin) _moistureMin = moistureValue;
				if (moistureValue > _moistureMax) _moistureMax = moistureValue;
			}
		}
	}

	/// <summary>
	/// Converts the raw climate maps into normalized tile heights, height/moisture/heat types, and
	/// initial biome climate values, applying the height-based moisture and heat adjustments from
	/// WorldGeneratorFinal's LoadTiles pass.
	/// </summary>
	private void LoadTiles()
	{
		var parameters = _map.Parameters;
		_shallowWater = parameters.WaterLevel;
		_deepWater = _shallowWater * DeepWaterRatio;

		_map.ResetWaterBodies();
		var width = _map.Width;
		var height = _map.Height;

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var index = y * width + x;
				var tile = _map[x, y];

				tile.HeightType = HeightType.Unknown;
				tile.HeatType = HeatType.Coldest;
				tile.MoistureType = MoistureType.Dryest;
				tile.IsRiver = false;
				tile.RiverSize = 0;
				tile.RiverFlow = 0f;
				tile.RiverDirection = -1;
				tile.IsWaterfall = false;
				tile.WaterfallDropMeters = 0f;
				tile.IsIce = false;
				tile.WaterBody = null;
				tile.Region = null;
				tile.Slope = 0f;

				var heightValue = Normalize(_heightData[index], _heightMin, _heightMax);
				tile.Height = heightValue;

				HeightType heightType;
				if (heightValue < _deepWater)
					heightType = HeightType.DeepWater;
				else if (heightValue < _shallowWater)
					heightType = HeightType.ShallowWater;
				else if (heightValue < Sand)
					heightType = HeightType.Sand;
				else if (heightValue < Grass)
					heightType = HeightType.Grass;
				else if (heightValue < Forest)
					heightType = HeightType.Forest;
				else if (heightValue < Rock)
					heightType = HeightType.Rock;
				else
					heightType = HeightType.Snow;
				tile.HeightType = heightType;

				if (heightType == HeightType.DeepWater)
					_moistureData[index] += 8f * heightValue;
				else if (heightType == HeightType.ShallowWater)
					_moistureData[index] += 3f * heightValue;
				else if (heightType == HeightType.Sand)
					_moistureData[index] += 0.2f * heightValue;

				var moistureValue = Normalize(_moistureData[index], _moistureMin, _moistureMax);
				tile.MoistureValue = moistureValue;
				tile.MoistureType = ClassifyMoisture(moistureValue);

				if (heightType == HeightType.Forest)
					_heatData[index] -= 0.1f * heightValue;
				else if (heightType == HeightType.Rock)
					_heatData[index] -= 0.25f * heightValue;
				else if (heightType == HeightType.Snow)
					_heatData[index] -= 0.4f * heightValue;
				else
					_heatData[index] += 0.01f * heightValue;

				var heatValue = Normalize(_heatData[index], _heatMin, _heatMax);
				tile.HeatType = ClassifyHeat(heatValue);
			}
		}
	}

	private static float Normalize(float value, float min, float max)
	{
		var range = max - min;
		return range > 0f ? Math.Clamp((value - min) / range, 0f, 1f) : 0.5f;
	}

	private static MoistureType ClassifyMoisture(float value)
	{
		if (value < DryerValue) return MoistureType.Dryest;
		if (value < DryValue) return MoistureType.Dryer;
		if (value < WetValue) return MoistureType.Dry;
		if (value < WetterValue) return MoistureType.Wet;
		if (value < WettestValue) return MoistureType.Wetter;
		return MoistureType.Wettest;
	}

	private static HeatType ClassifyHeat(float value)
	{
		if (value < ColdestValue) return HeatType.Coldest;
		if (value < ColderValue) return HeatType.Colder;
		if (value < ColdValue) return HeatType.Cold;
		if (value < WarmValue) return HeatType.Warm;
		if (value < WarmerValue) return HeatType.Warmer;
		return HeatType.Warmest;
	}

	/// <summary>
	/// Runs the WorldGeneratorFinal river pipeline: traces rivers downhill to water, merges
	/// intersecting rivers into groups, digs the longest river of each group first, then adjusts
	/// tile moisture around every river tile.
	/// </summary>
	private void GenerateRiversAndMoisture()
	{
		_riverGroups.Clear();
		_tileRivers = new List<River>?[_map.Tiles.Count];

		GenerateRivers();
		BuildRiverGroups();
		DigRiverGroups();
		AdjustMoistureMap();

		foreach (var tile in _map.Tiles)
		{
			if (tile.HeightType == HeightType.River)
			{
				tile.IsRiver = true;
				tile.RiverFlow = Math.Max(1, tile.RiverSize);
			}
			else
			{
				tile.IsRiver = false;
				tile.RiverFlow = 0f;
			}
		}
	}

	private void GenerateRivers()
	{
		var attempts = 0;
		var riverCount = RiverCount;

		while (riverCount > 0 && attempts < MaxRiverAttempts)
		{
			attempts++;

			var x = _random.NextInt(0, _map.Width);
			var y = _random.NextInt(0, _map.Height);
			var tile = _map[x, y];

			if (!IsCollidable(tile))
				continue;
			if (GetTileRiverCount(tile) > 0)
				continue;

			if (tile.Height <= MinRiverHeight)
				continue;

			var river = new River(riverCount);
			river.CurrentDirection = GetLowestNeighbor(tile);
			FindPathToWater(tile, river.CurrentDirection, river);

			if (river.TurnCount < MinRiverTurns || river.Tiles.Count < MinRiverLength || river.Intersections > MaxRiverIntersections)
			{
				for (var i = 0; i < river.Tiles.Count; i++)
					RemoveRiverFromTile(river.Tiles[i], river);
			}
			else
			{
				riverCount--;
			}
		}
	}

	private void FindPathToWater(Tile tile, Direction direction, River river)
	{
		if (TileHasRiver(tile, river))
			return;

		if (GetTileRiverCount(tile) > 0)
			river.Intersections++;

		river.Tiles.Add(tile);
		AddRiverToTile(tile, river);

		var left = GetLeft(tile);
		var right = GetRight(tile);
		var top = GetTop(tile);
		var bottom = GetBottom(tile);

		var leftValue = (float)int.MaxValue;
		var rightValue = (float)int.MaxValue;
		var topValue = (float)int.MaxValue;
		var bottomValue = (float)int.MaxValue;

		if (left != null && GetRiverNeighborCount(left, river) < 2 && !river.Tiles.Contains(left))
			leftValue = left.Height;
		if (right != null && GetRiverNeighborCount(right, river) < 2 && !river.Tiles.Contains(right))
			rightValue = right.Height;
		if (top != null && GetRiverNeighborCount(top, river) < 2 && !river.Tiles.Contains(top))
			topValue = top.Height;
		if (bottom != null && GetRiverNeighborCount(bottom, river) < 2 && !river.Tiles.Contains(bottom))
			bottomValue = bottom.Height;

		// Flow into non-river water neighbors.
		if (bottom != null && GetTileRiverCount(bottom) == 0 && !IsCollidable(bottom))
			bottomValue = 0f;
		if (top != null && GetTileRiverCount(top) == 0 && !IsCollidable(top))
			topValue = 0f;
		if (left != null && GetTileRiverCount(left) == 0 && !IsCollidable(left))
			leftValue = 0f;
		if (right != null && GetTileRiverCount(right) == 0 && !IsCollidable(right))
			rightValue = 0f;

		// Override flow direction if a tile is significantly lower.
		if (direction == Direction.Left)
			if (MathF.Abs(rightValue - leftValue) < 0.1f)
				rightValue = int.MaxValue;
		if (direction == Direction.Right)
			if (MathF.Abs(rightValue - leftValue) < 0.1f)
				leftValue = int.MaxValue;
		if (direction == Direction.Top)
			if (MathF.Abs(topValue - bottomValue) < 0.1f)
				bottomValue = int.MaxValue;
		if (direction == Direction.Bottom)
			if (MathF.Abs(topValue - bottomValue) < 0.1f)
				topValue = int.MaxValue;

		var min = MathF.Min(MathF.Min(MathF.Min(leftValue, rightValue), topValue), bottomValue);
		if (min == int.MaxValue)
			return;

		if (min == leftValue)
		{
			if (left != null && IsCollidable(left))
			{
				if (river.CurrentDirection != Direction.Left)
				{
					river.TurnCount++;
					river.CurrentDirection = Direction.Left;
				}
				FindPathToWater(left, direction, river);
			}
		}
		else if (min == rightValue)
		{
			if (right != null && IsCollidable(right))
			{
				if (river.CurrentDirection != Direction.Right)
				{
					river.TurnCount++;
					river.CurrentDirection = Direction.Right;
				}
				FindPathToWater(right, direction, river);
			}
		}
		else if (min == bottomValue)
		{
			if (bottom != null && IsCollidable(bottom))
			{
				if (river.CurrentDirection != Direction.Bottom)
				{
					river.TurnCount++;
					river.CurrentDirection = Direction.Bottom;
				}
				FindPathToWater(bottom, direction, river);
			}
		}
		else if (min == topValue)
		{
			if (top != null && IsCollidable(top))
			{
				if (river.CurrentDirection != Direction.Top)
				{
					river.TurnCount++;
					river.CurrentDirection = Direction.Top;
				}
				FindPathToWater(top, direction, river);
			}
		}
	}

	private Direction GetLowestNeighbor(Tile tile)
	{
		var left = GetHeightValue(GetLeft(tile));
		var right = GetHeightValue(GetRight(tile));
		var bottom = GetHeightValue(GetBottom(tile));
		var top = GetHeightValue(GetTop(tile));

		if (left < right && left < top && left < bottom)
			return Direction.Left;
		if (right < left && right < top && right < bottom)
			return Direction.Right;
		if (top < left && top < right && top < bottom)
			return Direction.Top;
		if (bottom < top && bottom < right && bottom < left)
			return Direction.Bottom;
		return Direction.Bottom;
	}

	private static float GetHeightValue(Tile? tile) => tile?.Height ?? int.MaxValue;

	private void BuildRiverGroups()
	{
		for (var y = 0; y < _map.Height; y++)
		{
			for (var x = 0; x < _map.Width; x++)
			{
				var tile = _map[x, y];
				if (GetTileRiverCount(tile) <= 1)
					continue;

				var tileRiverList = _tileRivers[tile.Y * _map.Width + tile.X]!;
				RiverGroup? group = null;

				for (var n = 0; n < tileRiverList.Count && group is null; n++)
				{
					var tileRiver = tileRiverList[n];
					for (var i = 0; i < _riverGroups.Count && group is null; i++)
					{
						var rivers = _riverGroups[i].Rivers;
						for (var j = 0; j < rivers.Count; j++)
						{
							if (rivers[j].ID == tileRiver.ID)
							{
								group = _riverGroups[i];
								break;
							}
						}
					}
				}

				if (group is not null)
				{
					for (var n = 0; n < tileRiverList.Count; n++)
					{
						if (!group.Rivers.Contains(tileRiverList[n]))
							group.Rivers.Add(tileRiverList[n]);
					}
				}
				else
				{
					group = new RiverGroup();
					for (var n = 0; n < tileRiverList.Count; n++)
						group.Rivers.Add(tileRiverList[n]);
					_riverGroups.Add(group);
				}
			}
		}
	}

	private void DigRiverGroups()
	{
		for (var i = 0; i < _riverGroups.Count; i++)
		{
			var group = _riverGroups[i];
			River? longest = null;

			for (var j = 0; j < group.Rivers.Count; j++)
			{
				var river = group.Rivers[j];
				if (longest is null || longest.Tiles.Count < river.Tiles.Count)
					longest = river;
			}

			if (longest is null)
				continue;

			DigRiver(longest);
			for (var j = 0; j < group.Rivers.Count; j++)
			{
				var river = group.Rivers[j];
				if (!ReferenceEquals(river, longest))
					DigRiver(river, longest);
			}
		}
	}

	private void DigRiver(River river, River parent)
	{
		var intersectionId = 0;
		var intersectionSize = 0;

		for (var i = 0; i < river.Tiles.Count; i++)
		{
			var t1 = river.Tiles[i];
			for (var j = 0; j < parent.Tiles.Count; j++)
			{
				var t2 = parent.Tiles[j];
				if (ReferenceEquals(t1, t2))
				{
					intersectionId = i;
					intersectionSize = t2.RiverSize;
				}
			}
		}

		var counter = 0;
		var intersectionCount = river.Tiles.Count - intersectionId;
		var size = _random.NextInt(intersectionSize, 5);
		river.Length = river.Tiles.Count;

		var two = river.Length / 2;
		var three = two / 2;
		var four = three / 2;
		var five = four / 2;

		var twomin = two / 3;
		var threemin = three / 3;
		var fourmin = four / 3;
		var fivemin = five / 3;

		var count1 = _random.NextInt(fivemin, five);
		if (size < 4)
			count1 = 0;
		var count2 = count1 + _random.NextInt(fourmin, four);
		if (size < 3)
		{
			count2 = 0;
			count1 = 0;
		}
		var count3 = count2 + _random.NextInt(threemin, three);
		if (size < 2)
		{
			count3 = 0;
			count2 = 0;
			count1 = 0;
		}
		var count4 = count3 + _random.NextInt(twomin, two);

		if (count4 > river.Length)
		{
			var extra = count4 - river.Length;
			while (extra > 0)
			{
				if (count1 > 0) { count1--; count2--; count3--; count4--; extra--; }
				else if (count2 > 0) { count2--; count3--; count4--; extra--; }
				else if (count3 > 0) { count3--; count4--; extra--; }
				else if (count4 > 0) { count4--; extra--; }
			}
		}

		if (intersectionSize == 1)
		{
			count4 = intersectionCount;
			count1 = 0;
			count2 = 0;
			count3 = 0;
		}
		else if (intersectionSize == 2)
		{
			count3 = intersectionCount;
			count1 = 0;
			count2 = 0;
		}
		else if (intersectionSize == 3)
		{
			count2 = intersectionCount;
			count1 = 0;
		}
		else if (intersectionSize == 4)
		{
			count1 = intersectionCount;
		}
		else
		{
			count1 = 0;
			count2 = 0;
			count3 = 0;
			count4 = 0;
		}

		for (var i = river.Tiles.Count - 1; i >= 0; i--)
		{
			var tile = river.Tiles[i];
			if (counter < count1)
				DigRiverTile(tile, river, 4);
			else if (counter < count2)
				DigRiverTile(tile, river, 3);
			else if (counter < count3)
				DigRiverTile(tile, river, 2);
			else if (counter < count4)
				DigRiverTile(tile, river, 1);
			else
				DigRiverTile(tile, river, 0);
			counter++;
		}
	}

	private void DigRiver(River river)
	{
		var counter = 0;
		var size = _random.NextInt(1, 5);
		river.Length = river.Tiles.Count;

		var two = river.Length / 2;
		var three = two / 2;
		var four = three / 2;
		var five = four / 2;

		var twomin = two / 3;
		var threemin = three / 3;
		var fourmin = four / 3;
		var fivemin = five / 3;

		var count1 = _random.NextInt(fivemin, five);
		if (size < 4)
			count1 = 0;
		var count2 = count1 + _random.NextInt(fourmin, four);
		if (size < 3)
		{
			count2 = 0;
			count1 = 0;
		}
		var count3 = count2 + _random.NextInt(threemin, three);
		if (size < 2)
		{
			count3 = 0;
			count2 = 0;
			count1 = 0;
		}
		var count4 = count3 + _random.NextInt(twomin, two);

		if (count4 > river.Length)
		{
			var extra = count4 - river.Length;
			while (extra > 0)
			{
				if (count1 > 0) { count1--; count2--; count3--; count4--; extra--; }
				else if (count2 > 0) { count2--; count3--; count4--; extra--; }
				else if (count3 > 0) { count3--; count4--; extra--; }
				else if (count4 > 0) { count4--; extra--; }
			}
		}

		for (var i = river.Tiles.Count - 1; i >= 0; i--)
		{
			var tile = river.Tiles[i];
			if (counter < count1)
				DigRiverTile(tile, river, 4);
			else if (counter < count2)
				DigRiverTile(tile, river, 3);
			else if (counter < count3)
				DigRiverTile(tile, river, 2);
			else if (counter < count4)
				DigRiverTile(tile, river, 1);
			else
				DigRiverTile(tile, river, 0);
			counter++;
		}
	}

	/// <summary>
	/// Widens a river tile by size class 0..4, painting the river into the tile and its surrounding
	/// wrapped neighbors exactly like WorldGeneratorFinal's Tile.DigRiver. Tile terrain heights are
	/// kept so the retained terrain renderer still has the original relief under rivers.
	/// </summary>
	private void DigRiverTile(Tile tile, River river, int size)
	{
		SetRiverTile(tile, river);
		tile.RiverSize = size;

		if (size == 1)
		{
			SetRiverTile(TileOffset(tile, 0, 1), river);
			SetRiverTile(TileOffset(tile, 1, 1), river);
			SetRiverTile(TileOffset(tile, 1, 0), river);
		}

		if (size == 2)
		{
			SetRiverTile(TileOffset(tile, 0, 1), river);
			SetRiverTile(TileOffset(tile, 1, 1), river);
			SetRiverTile(TileOffset(tile, 1, 0), river);
			SetRiverTile(TileOffset(tile, 0, -1), river);
			SetRiverTile(TileOffset(tile, -1, -1), river);
			SetRiverTile(TileOffset(tile, 1, -1), river);
			SetRiverTile(TileOffset(tile, -1, 0), river);
			SetRiverTile(TileOffset(tile, -1, 1), river);
		}

		if (size == 3)
		{
			SetRiverTile(TileOffset(tile, 0, 1), river);
			SetRiverTile(TileOffset(tile, 1, 1), river);
			SetRiverTile(TileOffset(tile, 0, 2), river);
			SetRiverTile(TileOffset(tile, 1, 2), river);
			SetRiverTile(TileOffset(tile, 1, 0), river);
			SetRiverTile(TileOffset(tile, 2, 0), river);
			SetRiverTile(TileOffset(tile, 2, 1), river);
			SetRiverTile(TileOffset(tile, 0, -1), river);
			SetRiverTile(TileOffset(tile, -1, -1), river);
			SetRiverTile(TileOffset(tile, 1, -1), river);
			SetRiverTile(TileOffset(tile, -1, 0), river);
			SetRiverTile(TileOffset(tile, -1, 1), river);
		}

		if (size == 4)
		{
			SetRiverTile(TileOffset(tile, 0, 1), river);
			SetRiverTile(TileOffset(tile, 1, 1), river);
			SetRiverTile(TileOffset(tile, 0, 2), river);
			SetRiverTile(TileOffset(tile, 1, 2), river);
			SetRiverTile(TileOffset(tile, 1, 0), river);
			SetRiverTile(TileOffset(tile, 2, 0), river);
			SetRiverTile(TileOffset(tile, 2, 1), river);

			SetRiverTile(TileOffset(tile, 0, -1), river);
			SetRiverTile(TileOffset(tile, 1, -1), river);
			SetRiverTile(TileOffset(tile, 2, -1), river);
			SetRiverTile(TileOffset(tile, 0, -2), river);
			SetRiverTile(TileOffset(tile, 1, -2), river);

			SetRiverTile(TileOffset(tile, -1, 0), river);
			SetRiverTile(TileOffset(tile, -1, 1), river);
			SetRiverTile(TileOffset(tile, -1, 2), river);
			SetRiverTile(TileOffset(tile, -2, 0), river);
			SetRiverTile(TileOffset(tile, -2, 1), river);
			SetRiverTile(TileOffset(tile, -2, -1), river);
			SetRiverTile(TileOffset(tile, -1, -1), river);
			SetRiverTile(TileOffset(tile, -1, -2), river);
		}
	}

	private void SetRiverTile(Tile tile, River river)
	{
		AddRiverToTile(tile, river);
		tile.HeightType = HeightType.River;
	}

	private void AdjustMoistureMap()
	{
		for (var y = 0; y < _map.Height; y++)
		{
			for (var x = 0; x < _map.Width; x++)
			{
				var tile = _map[x, y];
				if (tile.HeightType == HeightType.River)
					AddMoisture(tile, 60);
			}
		}
	}

	private void AddMoisture(Tile tile, int radius)
	{
		var width = _map.Width;
		var height = _map.Height;
		var centerX = tile.X;
		var centerY = tile.Y;
		var current = radius;

		while (current > 0)
		{
			var x1 = Mod(centerX - current, width);
			var x2 = Mod(centerX + current, width);
			var y = centerY;

			AddMoisture(_map[x1, y], 0.025f / Distance(centerX, centerY, x1, y));

			for (var i = 0; i < current; i++)
			{
				var up = Mod(y + i + 1, height);
				var down = Mod(y - (i + 1), height);

				AddMoisture(_map[x1, up], 0.025f / Distance(centerX, centerY, x1, up));
				AddMoisture(_map[x1, down], 0.025f / Distance(centerX, centerY, x1, down));
				AddMoisture(_map[x2, up], 0.025f / Distance(centerX, centerY, x2, up));
				AddMoisture(_map[x2, down], 0.025f / Distance(centerX, centerY, x2, down));
			}

			current--;
		}
	}

	private static float Distance(int x, int y, int otherX, int otherY)
	{
		var dx = x - otherX;
		var dy = y - otherY;
		return MathF.Sqrt(dx * dx + dy * dy);
	}

	private void AddMoisture(Tile tile, float amount)
	{
		tile.MoistureValue += amount;
		if (tile.MoistureValue > 1f)
			tile.MoistureValue = 1f;

		tile.MoistureType = ClassifyMoisture(tile.MoistureValue);
	}

	/// <summary>Assigns each tile's biome from the moisture/heat biome table.</summary>
	private void GenerateBiomes()
	{
		for (var y = 0; y < _map.Height; y++)
		{
			for (var x = 0; x < _map.Width; x++)
			{
				var tile = _map[x, y];
				if (tile.HeightType is HeightType.DeepWater or HeightType.ShallowWater)
				{
					tile.Biome = BiomeType.Ocean;
					tile.IsIce = tile.HeatType is HeatType.Coldest or HeatType.Colder;
					continue;
				}

				tile.Biome = ToBiomeType(GetWrappedBiome(tile));
				tile.IsIce = false;
			}
		}
	}

	private static WrappedBiome GetWrappedBiome(Tile tile) =>
		BiomeTable[(int)tile.MoistureType, (int)tile.HeatType];

	private static BiomeType ToBiomeType(WrappedBiome biome) => biome switch
	{
		WrappedBiome.Ice => BiomeType.Ice,
		WrappedBiome.Tundra => BiomeType.Tundra,
		WrappedBiome.Desert => BiomeType.Desert,
		WrappedBiome.Grassland or WrappedBiome.Savanna => BiomeType.Grassland,
		WrappedBiome.Woodland or WrappedBiome.BorealForest or WrappedBiome.SeasonalForest or
			WrappedBiome.TemperateRainforest or WrappedBiome.TropicalRainforest => BiomeType.Forest,
		_ => BiomeType.Grassland
	};

	/// <summary>
	/// Creates the single Ocean water body at the wrapped waterline and assigns it to all
	/// DeepWater/ShallowWater tiles so the retained water renderer has a surface to draw.
	/// </summary>
	private void GenerateWaterBody()
	{
		var count = 0;
		var minX = int.MaxValue;
		var minY = int.MaxValue;
		var maxX = int.MinValue;
		var maxY = int.MinValue;

		for (var y = 0; y < _map.Height; y++)
		{
			for (var x = 0; x < _map.Width; x++)
			{
				var tile = _map[x, y];
				if (tile.HeightType is not (HeightType.DeepWater or HeightType.ShallowWater))
					continue;

				count++;
				if (x < minX) minX = x;
				if (y < minY) minY = y;
				if (x > maxX) maxX = x;
				if (y > maxY) maxY = y;
			}
		}

		if (count == 0)
			return;

		var ocean = _map.AddWaterBody(
			WaterBodyKind.Ocean,
			_shallowWater,
			count,
			minX,
			minY,
			maxX,
			maxY);

		for (var y = 0; y < _map.Height; y++)
		{
			for (var x = 0; x < _map.Width; x++)
			{
				var tile = _map[x, y];
				if (tile.HeightType is HeightType.DeepWater or HeightType.ShallowWater)
					tile.WaterBody = ocean;
			}
		}
	}

	private bool IsCollidable(Tile tile) =>
		tile.HeightType is not (HeightType.DeepWater or HeightType.ShallowWater or HeightType.River);

	private Tile GetLeft(Tile tile) => _map[Mod(tile.X - 1, _map.Width), tile.Y];

	private Tile GetRight(Tile tile) => _map[Mod(tile.X + 1, _map.Width), tile.Y];

	private Tile GetTop(Tile tile) => _map[tile.X, Mod(tile.Y - 1, _map.Height)];

	private Tile GetBottom(Tile tile) => _map[tile.X, Mod(tile.Y + 1, _map.Height)];

	private Tile TileOffset(Tile tile, int dx, int dy) =>
		_map[Mod(tile.X + dx, _map.Width), Mod(tile.Y + dy, _map.Height)];

	private static int Mod(int value, int modulus)
	{
		var result = value % modulus;
		return result < 0 ? result + modulus : result;
	}

	private void AddRiverToTile(Tile tile, River river)
	{
		var index = tile.Y * _map.Width + tile.X;
		var list = _tileRivers[index];
		if (list is null)
		{
			list = [];
			_tileRivers[index] = list;
		}

		if (!list.Contains(river))
			list.Add(river);
	}

	private void RemoveRiverFromTile(Tile tile, River river)
	{
		var list = _tileRivers[tile.Y * _map.Width + tile.X];
		list?.Remove(river);
	}

	private int GetTileRiverCount(Tile? tile)
	{
		if (tile is null)
			return 0;

		var list = _tileRivers[tile.Y * _map.Width + tile.X];
		return list?.Count ?? 0;
	}

	private bool TileHasRiver(Tile tile, River river)
	{
		var list = _tileRivers[tile.Y * _map.Width + tile.X];
		return list is not null && list.Contains(river);
	}

	private int GetRiverNeighborCount(Tile tile, River river)
	{
		var count = 0;
		if (TileHasRiver(GetLeft(tile), river))
			count++;
		if (TileHasRiver(GetRight(tile), river))
			count++;
		if (TileHasRiver(GetTop(tile), river))
			count++;
		if (TileHasRiver(GetBottom(tile), river))
			count++;
		return count;
	}
}
