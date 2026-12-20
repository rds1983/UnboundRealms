using TinkerWorX.AccidentalNoiseLibrary;

namespace UnboundRealmsSharp.World;

/// <summary>
/// Wrapped world generator ported from WorldGeneratorFinal
/// (https://github.com/jongallant/WorldGeneratorFinal, MIT; see Licenses/libraries.md).
/// It samples 4D toroidal noise to generate height, heat, and moisture maps, loads the terrain
/// tiles, grows and digs rivers, adjusts moisture around rivers, and assigns climate biomes.
/// The tile grid wraps on both axes for noise and neighbor traversal; regions and names are
/// generated afterwards by the retained <see cref="RegionPartitioner"/> and <see cref="WorldNaming"/>.
/// </summary>
public sealed class WorldGenerator
{
	/// <summary>Number of generation passes reported by the wrapped <see cref="Generate(WorldMap, Action{string})"/> pipeline.</summary>
	private const int StageCount = 6;

	private const int TotalSteps = StageCount + 2;

	// Generator values.
	private const int TerrainOctaves = 6;
	private const double TerrainFrequency = 1.25;
	private const float Sand = 0.5f;
	private const float Grass = 0.7f;
	private const float Forest = 0.8f;
	private const float Rock = 0.9f;

	// Original Wrapped thresholds use DeepWater = 0.2 and ShallowWater = 0.4 (ratio 0.5).
	private const float DeepWaterRatio = 0.5f;

	// Heat Map.
	private const int HeatOctaves = 4;
	private const double HeatFrequency = 3.0;
	private const float ColdestValue = 0.05f;
	private const float ColderValue = 0.18f;
	private const float ColdValue = 0.4f;
	private const float WarmValue = 0.6f;
	private const float WarmerValue = 0.8f;

	// Moisture Map.
	private const int MoistureOctaves = 4;
	private const double MoistureFrequency = 3.0;
	private const float DryerValue = 0.27f;
	private const float DryValue = 0.4f;
	private const float WetValue = 0.6f;
	private const float WetterValue = 0.8f;
	private const float WettestValue = 0.9f;

	// Rivers.
	private const int RiverCount = 40;
	private const float MinRiverHeight = 0.6f;
	private const int MaxRiverAttempts = 1000;
	private const int MinRiverTurns = 18;
	private const int MinRiverLength = 20;
	private const int MaxRiverIntersections = 2;

	private static readonly BiomeType[,] BiomeTable =
	{
		// COLDEST      COLDER         COLD             WARM             WARMER                 WARMEST
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.Grassland, BiomeType.Desert, BiomeType.Desert, BiomeType.Desert }, // DRYEST
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.Grassland, BiomeType.Desert, BiomeType.Desert, BiomeType.Desert }, // DRYER
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.Woodland, BiomeType.Woodland, BiomeType.Savanna, BiomeType.Savanna }, // DRY
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.BorealForest, BiomeType.Woodland, BiomeType.Savanna, BiomeType.Savanna }, // WET
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.BorealForest, BiomeType.SeasonalForest, BiomeType.TropicalRainforest, BiomeType.TropicalRainforest }, // WETTER
		{ BiomeType.Ice, BiomeType.Tundra, BiomeType.BorealForest, BiomeType.TemperateRainforest, BiomeType.TropicalRainforest, BiomeType.TropicalRainforest } // WETTEST
	};

	private WorldMap _map = null!;
	private Tile[,] Tiles = null!;
	private WorldRandom _random = null!;

	private int Width => _map.Width;
	private int Height => _map.Height;
	private int Seed => _map.Parameters.Seed;

	private ImplicitFractal HeightMap = null!;
	private ImplicitCombiner HeatMap = null!;
	private ImplicitFractal MoistureMap = null!;

	private MapData HeightData = null!;
	private MapData HeatData = null!;
	private MapData MoistureData = null!;

	private float DeepWater;
	private float ShallowWater;

	private readonly List<River> Rivers = [];
	private readonly List<RiverGroup> RiverGroups = [];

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
		foreach (var tile in map.Tiles)
			tile.Tag = null;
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
	private void Generate(WorldMap map, Action<string>? reportStage = null)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		_map = map;
		_map.Parameters.Validate();
		_random = new WorldRandom(_map.Parameters.Seed);

		Tiles = new Tile[Width, Height];
		for (var x = 0; x < Width; x++)
			for (var y = 0; y < Height; y++)
			{
				var tile = _map[x, y];
				Tiles[x, y] = tile;
				tile.Tag = new TileInfo(tile);
			}

		reportStage?.Invoke("Climate maps");
		Initialize();
		GetData();

		reportStage?.Invoke("Tiles");
		LoadTiles();
		UpdateNeighbors();

		reportStage?.Invoke("Rivers");
		GenerateRivers();
		BuildRiverGroups();
		DigRiverGroups();
		AdjustMoistureMap();
		SyncWrappedMoistureEdges();
		UpdateRiverTiles();

		reportStage?.Invoke("Biomes");
		GenerateBiomeMap();

		reportStage?.Invoke("Water bodies");
		GenerateWaterBody();

		reportStage?.Invoke("Map tiles");
		new MapTileClassifier().Classify(_map);
	}

	private void Initialize()
	{
		// HeightMap
		HeightMap = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = TerrainOctaves,
			Frequency = TerrainFrequency,
			Seed = Seed
		};

		// Heat Map
		var gradient = new ImplicitGradient(1, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1);
		var heatFractal = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = HeatOctaves,
			Frequency = HeatFrequency,
			Seed = Seed
		};

		HeatMap = new ImplicitCombiner(CombinerType.Multiply);
		HeatMap.AddSource(gradient);
		HeatMap.AddSource(heatFractal);

		// Moisture Map
		MoistureMap = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = MoistureOctaves,
			Frequency = MoistureFrequency,
			Seed = Seed
		};
	}

	private void GetData()
	{
		HeightData = new MapData(Width, Height);
		HeatData = new MapData(Width, Height);
		MoistureData = new MapData(Width, Height);

		// loop through each x,y point - get height value
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				// WRAP ON BOTH AXIS
				// Noise range
				float x1 = 0, x2 = 2;
				float y1 = 0, y2 = 2;
				var dx = x2 - x1;
				var dy = y2 - y1;

				// Sample noise at smaller intervals.
				// Width - 1 / Height - 1 closes the torus on the shared border sample.
				var s = x / (float)(Width - 1);
				var t = y / (float)(Height - 1);

				// Calculate our 4D coordinates
				var nx = x1 + MathF.Cos(s * 2 * MathF.PI) * dx / (2 * MathF.PI);
				var ny = y1 + MathF.Cos(t * 2 * MathF.PI) * dy / (2 * MathF.PI);
				var nz = x1 + MathF.Sin(s * 2 * MathF.PI) * dx / (2 * MathF.PI);
				var nw = y1 + MathF.Sin(t * 2 * MathF.PI) * dy / (2 * MathF.PI);

				var heightValue = (float)HeightMap.Get(nx, ny, nz, nw);
				var heatValue = (float)HeatMap.Get(nx, ny, nz, nw);
				var moistureValue = (float)MoistureMap.Get(nx, ny, nz, nw);

				// keep track of the max and min values found
				if (heightValue > HeightData.Max) HeightData.Max = heightValue;
				if (heightValue < HeightData.Min) HeightData.Min = heightValue;

				if (heatValue > HeatData.Max) HeatData.Max = heatValue;
				if (heatValue < HeatData.Min) HeatData.Min = heatValue;

				if (moistureValue > MoistureData.Max) MoistureData.Max = moistureValue;
				if (moistureValue < MoistureData.Min) MoistureData.Min = moistureValue;

				HeightData.Data[x, y] = heightValue;
				HeatData.Data[x, y] = heatValue;
				MoistureData.Data[x, y] = moistureValue;
			}
		}
	}

	private void LoadTiles()
	{
		ShallowWater = _map.Parameters.WaterLevel;
		DeepWater = ShallowWater * DeepWaterRatio;

		_map.ResetWaterBodies();

		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile t = Tiles[x, y];
				TileInfo info = Info(t);

				info.HeightType = HeightType.Unknown;
				info.HeatType = HeatType.Coldest;
				info.MoistureType = MoistureType.Dryest;
				t.Biome = default;
				info.HeatValue = 0f;
				t.IsRiver = false;
				info.RiverSize = 0;
				t.RiverFlow = 0f;
				t.RiverDirection = -1;
				t.IsWaterfall = false;
				t.WaterfallDropMeters = 0f;
				t.IsIce = false;
				t.WaterBody = null;
				t.Region = null;
				t.Slope = 0f;
				info.Rivers.Clear();

				// set heightmap value
				var heightValue = HeightData.Data[x, y];
				heightValue = (heightValue - HeightData.Min) / (HeightData.Max - HeightData.Min);
				t.Height = heightValue;

				if (heightValue < DeepWater)
				{
					info.HeightType = HeightType.DeepWater;
					info.Collidable = false;
				}
				else if (heightValue < ShallowWater)
				{
					info.HeightType = HeightType.ShallowWater;
					info.Collidable = false;
				}
				else if (heightValue < Sand)
				{
					info.HeightType = HeightType.Sand;
					info.Collidable = true;
				}
				else if (heightValue < Grass)
				{
					info.HeightType = HeightType.Grass;
					info.Collidable = true;
				}
				else if (heightValue < Forest)
				{
					info.HeightType = HeightType.Forest;
					info.Collidable = true;
				}
				else if (heightValue < Rock)
				{
					info.HeightType = HeightType.Rock;
					info.Collidable = true;
				}
				else
				{
					info.HeightType = HeightType.Snow;
					info.Collidable = true;
				}

				// adjust moisture based on height
				if (info.HeightType == HeightType.DeepWater)
					MoistureData.Data[t.X, t.Y] += 8f * t.Height;
				else if (info.HeightType == HeightType.ShallowWater)
					MoistureData.Data[t.X, t.Y] += 3f * t.Height;
				else if (info.HeightType == HeightType.Sand)
					MoistureData.Data[t.X, t.Y] += 0.2f * t.Height;

				// Moisture Map Analyze
				var moistureValue = MoistureData.Data[x, y];
				moistureValue = (moistureValue - MoistureData.Min) / (MoistureData.Max - MoistureData.Min);
				info.MoistureValue = moistureValue;

				// set moisture type
				if (moistureValue < DryerValue) info.MoistureType = MoistureType.Dryest;
				else if (moistureValue < DryValue) info.MoistureType = MoistureType.Dryer;
				else if (moistureValue < WetValue) info.MoistureType = MoistureType.Dry;
				else if (moistureValue < WetterValue) info.MoistureType = MoistureType.Wet;
				else if (moistureValue < WettestValue) info.MoistureType = MoistureType.Wetter;
				else info.MoistureType = MoistureType.Wettest;

				// Adjust Heat Map based on Height - Higher == colder
				if (info.HeightType == HeightType.Forest)
					HeatData.Data[t.X, t.Y] -= 0.1f * t.Height;
				else if (info.HeightType == HeightType.Rock)
					HeatData.Data[t.X, t.Y] -= 0.25f * t.Height;
				else if (info.HeightType == HeightType.Snow)
					HeatData.Data[t.X, t.Y] -= 0.4f * t.Height;
				else
					HeatData.Data[t.X, t.Y] += 0.01f * t.Height;

				// Set heat value
				var heatValue = HeatData.Data[x, y];
				heatValue = (heatValue - HeatData.Min) / (HeatData.Max - HeatData.Min);
				info.HeatValue = heatValue;

				// set heat type
				if (heatValue < ColdestValue) info.HeatType = HeatType.Coldest;
				else if (heatValue < ColderValue) info.HeatType = HeatType.Colder;
				else if (heatValue < ColdValue) info.HeatType = HeatType.Cold;
				else if (heatValue < WarmValue) info.HeatType = HeatType.Warm;
				else if (heatValue < WarmerValue) info.HeatType = HeatType.Warmer;
				else info.HeatType = HeatType.Warmest;
			}
		}
	}

	private void UpdateNeighbors()
	{
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile t = Tiles[x, y];
				TileInfo info = Info(t);

				info.Top = Info(GetTop(t));
				info.Bottom = Info(GetBottom(t));
				info.Left = Info(GetLeft(t));
				info.Right = Info(GetRight(t));
			}
		}
	}

	private float GetHeightValue(Tile? tile)
	{
		if (tile == null)
			return int.MaxValue;

		return tile.Height;
	}

	private void GenerateRivers()
	{
		var attempts = 0;
		var riverCount = RiverCount;
		Rivers.Clear();
		RiverGroups.Clear();

		// Generate some rivers
		while (riverCount > 0 && attempts < MaxRiverAttempts)
		{
			// Get a random tile
			var x = _random.NextInt(0, Width);
			var y = _random.NextInt(0, Height);
			Tile tile = Tiles[x, y];
			TileInfo info = Info(tile);

			// validate the tile
			if (!info.Collidable) continue;
			if (info.Rivers.Count > 0) continue;

			if (tile.Height > MinRiverHeight)
			{
				// Tile is good to start river from
				var river = new River(riverCount);

				// Figure out the direction this river will try to flow
				river.CurrentDirection = info.GetLowestNeighbor(this);

				// Recursively find a path to water
				FindPathToWater(info, river.CurrentDirection, ref river);

				// Validate the generated river
				if (river.TurnCount < MinRiverTurns || river.Tiles.Count < MinRiverLength || river.Intersections > MaxRiverIntersections)
				{
					// Validation failed - remove this river
					for (var i = 0; i < river.Tiles.Count; i++)
					{
						TileInfo t = river.Tiles[i];
						t.Rivers.Remove(river);
					}
				}
				else if (river.Tiles.Count >= MinRiverLength)
				{
					// Validation passed - Add river to list
					Rivers.Add(river);
					info.Rivers.Add(river);
					riverCount--;
				}
			}
			attempts++;
		}
	}

	private void FindPathToWater(TileInfo tile, Direction direction, ref River river)
	{
		if (tile.Rivers.Contains(river))
			return;

		// check if there is already a river on this tile
		if (tile.Rivers.Count > 0)
			river.Intersections++;

		river.AddTile(tile);

		// get neighbors
		TileInfo? left = tile.Left;
		TileInfo? right = tile.Right;
		TileInfo? top = tile.Top;
		TileInfo? bottom = tile.Bottom;

		var leftValue = (float)int.MaxValue;
		var rightValue = (float)int.MaxValue;
		var topValue = (float)int.MaxValue;
		var bottomValue = (float)int.MaxValue;

		// query height values of neighbors
		if (left != null && left.GetRiverNeighborCount(river) < 2 && !river.Tiles.Contains(left))
			leftValue = left.Height;
		if (right != null && right.GetRiverNeighborCount(river) < 2 && !river.Tiles.Contains(right))
			rightValue = right.Height;
		if (top != null && top.GetRiverNeighborCount(river) < 2 && !river.Tiles.Contains(top))
			topValue = top.Height;
		if (bottom != null && bottom.GetRiverNeighborCount(river) < 2 && !river.Tiles.Contains(bottom))
			bottomValue = bottom.Height;

		// if neighbor is existing river that is not this one, flow into it
		if (bottom != null && bottom.Rivers.Count == 0 && !bottom.Collidable)
			bottomValue = 0;
		if (top != null && top.Rivers.Count == 0 && !top.Collidable)
			topValue = 0;
		if (left != null && left.Rivers.Count == 0 && !left.Collidable)
			leftValue = 0;
		if (right != null && right.Rivers.Count == 0 && !right.Collidable)
			rightValue = 0;

		// override flow direction if a tile is significantly lower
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

		// find minimum
		var min = MathF.Min(MathF.Min(MathF.Min(leftValue, rightValue), topValue), bottomValue);

		// if no minimum found - exit
		if (min == int.MaxValue)
			return;

		// Move to next neighbor
		if (min == leftValue)
		{
			if (left != null && left.Collidable)
			{
				if (river.CurrentDirection != Direction.Left)
				{
					river.TurnCount++;
					river.CurrentDirection = Direction.Left;
				}
				FindPathToWater(left, direction, ref river);
			}
		}
		else if (min == rightValue)
		{
			if (right != null && right.Collidable)
			{
				if (river.CurrentDirection != Direction.Right)
				{
					river.TurnCount++;
					river.CurrentDirection = Direction.Right;
				}
				FindPathToWater(right, direction, ref river);
			}
		}
		else if (min == bottomValue)
		{
			if (bottom != null && bottom.Collidable)
			{
				if (river.CurrentDirection != Direction.Bottom)
				{
					river.TurnCount++;
					river.CurrentDirection = Direction.Bottom;
				}
				FindPathToWater(bottom, direction, ref river);
			}
		}
		else if (min == topValue)
		{
			if (top != null && top.Collidable)
			{
				if (river.CurrentDirection != Direction.Top)
				{
					river.TurnCount++;
					river.CurrentDirection = Direction.Top;
				}
				FindPathToWater(top, direction, ref river);
			}
		}
	}

	private void BuildRiverGroups()
	{
		// loop each tile, checking if it belongs to multiple rivers
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				TileInfo t = Info(Tiles[x, y]);

				if (t.Rivers.Count > 1)
				{
					// multiple rivers == intersection
					RiverGroup? group = null;

					// Does a rivergroup already exist for this group?
					for (var n = 0; n < t.Rivers.Count; n++)
					{
						River tileriver = t.Rivers[n];
						for (var i = 0; i < RiverGroups.Count; i++)
						{
							for (var j = 0; j < RiverGroups[i].Rivers.Count; j++)
							{
								River river = RiverGroups[i].Rivers[j];
								if (river.ID == tileriver.ID)
								{
									group = RiverGroups[i];
								}
								if (group != null) break;
							}
							if (group != null) break;
						}
						if (group != null) break;
					}

					// existing group found -- add to it
					if (group != null)
					{
						for (var n = 0; n < t.Rivers.Count; n++)
						{
							if (!group.Rivers.Contains(t.Rivers[n]))
								group.Rivers.Add(t.Rivers[n]);
						}
					}
					else   // No existing group found - create a new one
					{
						group = new RiverGroup();
						for (var n = 0; n < t.Rivers.Count; n++)
							group.Rivers.Add(t.Rivers[n]);
						RiverGroups.Add(group);
					}
				}
			}
		}
	}

	private void DigRiverGroups()
	{
		for (var i = 0; i < RiverGroups.Count; i++)
		{
			RiverGroup group = RiverGroups[i];
			River? longest = null;

			// Find longest river in this group
			for (var j = 0; j < group.Rivers.Count; j++)
			{
				River river = group.Rivers[j];
				if (longest == null)
					longest = river;
				else if (longest.Tiles.Count < river.Tiles.Count)
					longest = river;
			}

			if (longest != null)
			{
				// Dig out longest path first
				DigRiver(longest);

				for (var j = 0; j < group.Rivers.Count; j++)
				{
					River river = group.Rivers[j];
					if (river != longest)
						DigRiver(river, longest);
				}
			}
		}
	}

	// Dig river based on a parent river vein
	private void DigRiver(River river, River parent)
	{
		var intersectionID = 0;
		var intersectionSize = 0;

		// determine point of intersection
		for (var i = 0; i < river.Tiles.Count; i++)
		{
			TileInfo t1 = river.Tiles[i];
			for (var j = 0; j < parent.Tiles.Count; j++)
			{
				TileInfo t2 = parent.Tiles[j];
				if (t1 == t2)
				{
					intersectionID = i;
					intersectionSize = t2.RiverSize;
				}
			}
		}

		var counter = 0;
		var intersectionCount = river.Tiles.Count - intersectionID;
		var size = _random.NextInt(intersectionSize, 5);
		river.Length = river.Tiles.Count;

		// randomize size change
		var two = river.Length / 2;
		var three = two / 2;
		var four = three / 2;
		var five = four / 2;

		var twomin = two / 3;
		var threemin = three / 3;
		var fourmin = four / 3;
		var fivemin = five / 3;

		// randomize length of each size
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

		// Make sure we are not digging past the river path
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

		// adjust size of river at intersection point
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

		// dig out the river
		for (var i = river.Tiles.Count - 1; i >= 0; i--)
		{
			TileInfo t = river.Tiles[i];

			if (counter < count1)
				t.DigRiver(river, 4);
			else if (counter < count2)
				t.DigRiver(river, 3);
			else if (counter < count3)
				t.DigRiver(river, 2);
			else if (counter < count4)
				t.DigRiver(river, 1);
			else
				t.DigRiver(river, 0);

			counter++;
		}
	}

	// Dig river
	private void DigRiver(River river)
	{
		var counter = 0;

		// How wide are we digging this river?
		var size = _random.NextInt(1, 5);
		river.Length = river.Tiles.Count;

		// randomize size change
		var two = river.Length / 2;
		var three = two / 2;
		var four = three / 2;
		var five = four / 2;

		var twomin = two / 3;
		var threemin = three / 3;
		var fourmin = four / 3;
		var fivemin = five / 3;

		// randomize length of each size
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

		// Make sure we are not digging past the river path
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

		// Dig it out
		for (var i = river.Tiles.Count - 1; i >= 0; i--)
		{
			TileInfo t = river.Tiles[i];

			if (counter < count1)
				t.DigRiver(river, 4);
			else if (counter < count2)
				t.DigRiver(river, 3);
			else if (counter < count3)
				t.DigRiver(river, 2);
			else if (counter < count4)
				t.DigRiver(river, 1);
			else
				t.DigRiver(river, 0);

			counter++;
		}
	}

	private void AdjustMoistureMap()
	{
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile t = Tiles[x, y];
				if (Info(t).HeightType == HeightType.River)
					AddMoisture(t, 60);
			}
		}
	}

	private void AddMoisture(Tile t, int radius)
	{
		var centerX = t.X;
		var centerY = t.Y;
		var curr = radius;

		while (curr > 0)
		{
			var x1 = Mod(t.X - curr, Width);
			var x2 = Mod(t.X + curr, Width);
			var y = t.Y;

			AddMoisture(Tiles[x1, y], 0.025f / Distance(centerX, centerY, x1, y));

			for (var i = 0; i < curr; i++)
			{
				var up = Mod(y + i + 1, Height);
				var down = Mod(y - (i + 1), Height);

				AddMoisture(Tiles[x1, up], 0.025f / Distance(centerX, centerY, x1, up));
				AddMoisture(Tiles[x1, down], 0.025f / Distance(centerX, centerY, x1, down));

				AddMoisture(Tiles[x2, up], 0.025f / Distance(centerX, centerY, x2, up));
				AddMoisture(Tiles[x2, down], 0.025f / Distance(centerX, centerY, x2, down));
			}
			curr--;
		}
	}

	private float Distance(int x, int y, int otherX, int otherY)
	{
		var dx = Math.Abs(x - otherX);
		dx = Math.Min(dx, (Width - 1) - dx);
		var dy = Math.Abs(y - otherY);
		dy = Math.Min(dy, (Height - 1) - dy);
		return MathF.Sqrt(dx * dx + dy * dy);
	}

	private void AddMoisture(Tile t, float amount)
	{
		TileInfo info = Info(t);
		MoistureData.Data[t.X, t.Y] += amount;
		info.MoistureValue += amount;
		if (info.MoistureValue > 1)
			info.MoistureValue = 1;

		// set moisture type
		if (info.MoistureValue < DryerValue) info.MoistureType = MoistureType.Dryest;
		else if (info.MoistureValue < DryValue) info.MoistureType = MoistureType.Dryer;
		else if (info.MoistureValue < WetValue) info.MoistureType = MoistureType.Dry;
		else if (info.MoistureValue < WetterValue) info.MoistureType = MoistureType.Wet;
		else if (info.MoistureValue < WettestValue) info.MoistureType = MoistureType.Wetter;
		else info.MoistureType = MoistureType.Wettest;
	}

	private void SyncWrappedMoistureEdges()
	{
		for (var y = 0; y < Height; y++)
		{
			var edge = Info(Tiles[Width - 1, y]);
			var origin = Info(Tiles[0, y]);
			edge.MoistureValue = origin.MoistureValue;
			edge.MoistureType = origin.MoistureType;
		}

		for (var x = 0; x < Width; x++)
		{
			var edge = Info(Tiles[x, Height - 1]);
			var origin = Info(Tiles[x, 0]);
			edge.MoistureValue = origin.MoistureValue;
			edge.MoistureType = origin.MoistureType;
		}
	}

	private void UpdateRiverTiles()
	{
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile tile = Tiles[x, y];
				TileInfo info = Info(tile);
				if (info.HeightType == HeightType.River)
				{
					tile.IsRiver = true;
					tile.RiverFlow = Math.Max(1, info.RiverSize);
				}
				else
				{
					tile.IsRiver = false;
					tile.RiverFlow = 0f;
				}
			}
		}
	}

	private BiomeType GetBiomeType(Tile tile)
	{
		TileInfo info = Info(tile);
		return BiomeTable[(int)info.MoistureType, (int)info.HeatType];
	}

	private void GenerateBiomeMap()
	{
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile t = Tiles[x, y];
				TileInfo info = Info(t);
				if (!info.Collidable)
				{
					if (info.HeightType is HeightType.DeepWater or HeightType.ShallowWater)
					{
						t.Biome = BiomeType.Ocean;
						t.IsIce = info.HeatType is HeatType.Coldest or HeatType.Colder;
					}
					continue;
				}

				t.Biome = GetBiomeType(t);
				t.IsIce = false;
			}
		}
	}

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

		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile tile = Tiles[x, y];
				if (Info(tile).HeightType is not (HeightType.DeepWater or HeightType.ShallowWater))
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
			ShallowWater,
			count,
			minX,
			minY,
			maxX,
			maxY);

		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				Tile tile = Tiles[x, y];
				if (Info(tile).HeightType is HeightType.DeepWater or HeightType.ShallowWater)
					tile.WaterBody = ocean;
			}
		}
	}

	private static TileInfo Info(Tile tile) => (TileInfo)tile.Tag!;

	private Tile GetTop(Tile t) => Tiles[t.X, Mod(t.Y - 1, Height)];

	private Tile GetBottom(Tile t) => Tiles[t.X, Mod(t.Y + 1, Height)];

	private Tile GetLeft(Tile t) => Tiles[Mod(t.X - 1, Width), t.Y];

	private Tile GetRight(Tile t) => Tiles[Mod(t.X + 1, Width), t.Y];

	private static int Mod(int value, int modulus)
	{
		var result = value % modulus;
		return result < 0 ? result + modulus : result;
	}

	private enum Direction
	{
		Left,
		Right,
		Top,
		Bottom
	}

	private enum HeightType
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

	private enum HeatType
	{
		Coldest = 0,
		Colder = 1,
		Cold = 2,
		Warm = 3,
		Warmer = 4,
		Warmest = 5
	}

	private enum MoistureType
	{
		Dryest = 0,
		Dryer = 1,
		Dry = 2,
		Wet = 3,
		Wetter = 4,
		Wettest = 5
	}

	private sealed class MapData
	{
		public float[,] Data;
		public float Min { get; set; }
		public float Max { get; set; }

		public MapData(int width, int height)
		{
			Data = new float[width, height];
			Min = float.MaxValue;
			Max = float.MinValue;
		}
	}

	private sealed class River
	{
		public int Length;
		public readonly List<TileInfo> Tiles;
		public readonly int ID;

		public int Intersections;
		public float TurnCount;
		public Direction CurrentDirection;

		public River(int id)
		{
			ID = id;
			Tiles = [];
		}

		public void AddTile(TileInfo tile)
		{
			tile.SetRiverPath(this);
			Tiles.Add(tile);
		}
	}

	private sealed class RiverGroup
	{
		public readonly List<River> Rivers = [];
	}

	private sealed class TileInfo
	{
		public readonly Tile Tile;
		public HeightType HeightType = HeightType.Unknown;
		public HeatType HeatType = HeatType.Coldest;
		public MoistureType MoistureType = MoistureType.Dryest;
		public float HeatValue;
		public float MoistureValue;
		public bool Collidable;
		public TileInfo? Top;
		public TileInfo? Bottom;
		public TileInfo? Left;
		public TileInfo? Right;
		public readonly List<River> Rivers = [];
		public int RiverSize;

		public TileInfo(Tile tile)
		{
			Tile = tile;
		}

		public float Height => Tile.Height;

		public void SetRiverPath(River river)
		{
			if (!Collidable)
				return;

			if (!Rivers.Contains(river))
				Rivers.Add(river);
		}

		private void SetRiverTile(River river)
		{
			SetRiverPath(river);
			HeightType = HeightType.River;
			Collidable = false;
		}

		public void DigRiver(River river, int size)
		{
			SetRiverTile(river);
			RiverSize = size;

			if (size == 1)
			{
				if (Bottom != null)
				{
					Bottom.SetRiverTile(river);
					if (Bottom.Right != null) Bottom.Right.SetRiverTile(river);
				}
				if (Right != null) Right.SetRiverTile(river);
			}

			if (size == 2)
			{
				if (Bottom != null)
				{
					Bottom.SetRiverTile(river);
					if (Bottom.Right != null) Bottom.Right.SetRiverTile(river);
				}
				if (Right != null)
					Right.SetRiverTile(river);
				if (Top != null)
				{
					Top.SetRiverTile(river);
					if (Top.Left != null) Top.Left.SetRiverTile(river);
					if (Top.Right != null) Top.Right.SetRiverTile(river);
				}
				if (Left != null)
				{
					Left.SetRiverTile(river);
					if (Left.Bottom != null) Left.Bottom.SetRiverTile(river);
				}
			}

			if (size == 3)
			{
				if (Bottom != null)
				{
					Bottom.SetRiverTile(river);
					if (Bottom.Right != null) Bottom.Right.SetRiverTile(river);
					if (Bottom.Bottom != null)
					{
						Bottom.Bottom.SetRiverTile(river);
						if (Bottom.Bottom.Right != null) Bottom.Bottom.Right.SetRiverTile(river);
					}
				}
				if (Right != null)
				{
					Right.SetRiverTile(river);
					if (Right.Right != null)
					{
						Right.Right.SetRiverTile(river);
						if (Right.Right.Bottom != null) Right.Right.Bottom.SetRiverTile(river);
					}
				}
				if (Top != null)
				{
					Top.SetRiverTile(river);
					if (Top.Left != null) Top.Left.SetRiverTile(river);
					if (Top.Right != null) Top.Right.SetRiverTile(river);
				}
				if (Left != null)
				{
					Left.SetRiverTile(river);
					if (Left.Bottom != null) Left.Bottom.SetRiverTile(river);
				}
			}

			if (size == 4)
			{
				if (Bottom != null)
				{
					Bottom.SetRiverTile(river);
					if (Bottom.Right != null) Bottom.Right.SetRiverTile(river);
					if (Bottom.Bottom != null)
					{
						Bottom.Bottom.SetRiverTile(river);
						if (Bottom.Bottom.Right != null) Bottom.Bottom.Right.SetRiverTile(river);
					}
				}
				if (Right != null)
				{
					Right.SetRiverTile(river);
					if (Right.Right != null)
					{
						Right.Right.SetRiverTile(river);
						if (Right.Right.Bottom != null) Right.Right.Bottom.SetRiverTile(river);
					}
				}
				if (Top != null)
				{
					Top.SetRiverTile(river);
					if (Top.Right != null)
					{
						Top.Right.SetRiverTile(river);
						if (Top.Right.Right != null) Top.Right.Right.SetRiverTile(river);
					}
					if (Top.Top != null)
					{
						Top.Top.SetRiverTile(river);
						if (Top.Top.Right != null) Top.Top.Right.SetRiverTile(river);
					}
				}
				if (Left != null)
				{
					Left.SetRiverTile(river);
					if (Left.Bottom != null)
					{
						Left.Bottom.SetRiverTile(river);
						if (Left.Bottom.Bottom != null) Left.Bottom.Bottom.SetRiverTile(river);
					}

					if (Left.Left != null)
					{
						Left.Left.SetRiverTile(river);
						if (Left.Left.Bottom != null) Left.Left.Bottom.SetRiverTile(river);
						if (Left.Left.Top != null) Left.Left.Top.SetRiverTile(river);
					}

					if (Left.Top != null)
					{
						Left.Top.SetRiverTile(river);
						if (Left.Top.Top != null) Left.Top.Top.SetRiverTile(river);
					}
				}
			}
		}

		public int GetRiverNeighborCount(River river)
		{
			var count = 0;
			if (Left != null && Left.Rivers.Count > 0 && Left.Rivers.Contains(river))
				count++;
			if (Right != null && Right.Rivers.Count > 0 && Right.Rivers.Contains(river))
				count++;
			if (Top != null && Top.Rivers.Count > 0 && Top.Rivers.Contains(river))
				count++;
			if (Bottom != null && Bottom.Rivers.Count > 0 && Bottom.Rivers.Contains(river))
				count++;
			return count;
		}

		public Direction GetLowestNeighbor(WorldGenerator generator)
		{
			var left = generator.GetHeightValue(Left?.Tile);
			var right = generator.GetHeightValue(Right?.Tile);
			var bottom = generator.GetHeightValue(Bottom?.Tile);
			var top = generator.GetHeightValue(Top?.Tile);

			if (left < right && left < top && left < bottom)
				return Direction.Left;
			else if (right < left && right < top && right < bottom)
				return Direction.Right;
			else if (top < left && top < right && top < bottom)
				return Direction.Top;
			else if (bottom < top && bottom < right && bottom < left)
				return Direction.Bottom;
			else
				return Direction.Bottom;
		}
	}
}
