namespace UnboundRealmsSharp.World;

public sealed partial class WorldGenerator
{
	// Rivers.
	private const int RiverCount = 40;
	private const float MinRiverHeight = 0.6f;
	private const int MaxRiverAttempts = 1000;
	private const int MinRiverTurns = 18;
	private const int MinRiverLength = 20;
	private const int MaxRiverIntersections = 2;

	private readonly List<River> Rivers = [];
	private readonly List<RiverGroup> RiverGroups = [];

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
}
