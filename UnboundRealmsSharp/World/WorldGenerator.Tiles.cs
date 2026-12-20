namespace UnboundRealmsSharp.World;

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
