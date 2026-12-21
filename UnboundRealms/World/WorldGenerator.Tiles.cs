namespace UnboundRealms.World;

public sealed partial class WorldGenerator
{
	private const float Sand = 0.5f;
	private const float Grass = 0.7f;
	private const float Forest = 0.8f;
	private const float Rock = 0.9f;

	// Original Wrapped thresholds use DeepWater = 0.2 and ShallowWater = 0.4 (ratio 0.5).
	private const float DeepWaterRatio = 0.5f;

	private float DeepWater;
	private float ShallowWater;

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
				t.WaterBody = null;
				t.Region = null;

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

	private enum HeightType
	{
		Unknown = 0,
		DeepWater = 1,
		ShallowWater = 2,
		Sand = 3,
		Grass = 4,
		Forest = 5,
		Rock = 6,
		Snow = 7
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

	private sealed class TileInfo
	{
		public readonly Tile Tile;
		public HeightType HeightType = HeightType.Unknown;
		public HeatType HeatType = HeatType.Coldest;
		public MoistureType MoistureType = MoistureType.Dryest;
		public bool Collidable;

		public TileInfo(Tile tile)
		{
			Tile = tile;
		}

		public float Height => Tile.Height;
	}
}
