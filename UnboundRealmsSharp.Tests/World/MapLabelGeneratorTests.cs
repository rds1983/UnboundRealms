using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class MapLabelGeneratorTests
{
	private static WorldParameters Parameters => new() { Seed = 1, Size = 1 };

	[Fact]
	public void RegionLabel_AnchorsNearCentroid()
	{
		var map = new WorldMap(Parameters, 5, 5);
		var region = map.AddRegion(25);
		region.Name = "Falmarch";
		foreach (var tile in map.Tiles)
			tile.Region = region;

		var labels = new MapLabelGenerator().Generate(map);

		var label = Assert.Single(labels);
		Assert.Equal("Falmarch", label.Text);
		Assert.Equal(WorldMapLabelKind.Region, label.Kind);
		Assert.Equal(25, label.TileCount);
		Assert.Equal(2, label.TileX);
		Assert.Equal(2, label.TileY);
		Assert.Same(region, map[label.TileX, label.TileY].Region);
	}

	[Fact]
	public void RegionLabels_AreOrderedBySize()
	{
		var map = new WorldMap(Parameters, 8, 8);
		var big = map.AddRegion(48);
		var small = map.AddRegion(16);
		big.Name = "Big Hold";
		small.Name = "Small Hold";

		for (var y = 0; y < 8; y++)
		for (var x = 0; x < 8; x++)
			map[x, y].Region = x < 6 ? big : small;

		var labels = new MapLabelGenerator().Generate(map);

		Assert.Equal(2, labels.Count);
		Assert.Equal("Big Hold", labels[0].Text);
		Assert.Equal(48, labels[0].TileCount);
		Assert.Equal("Small Hold", labels[1].Text);
		Assert.Equal(16, labels[1].TileCount);
		Assert.Same(big, map[labels[0].TileX, labels[0].TileY].Region);
		Assert.Same(small, map[labels[1].TileX, labels[1].TileY].Region);
	}

	[Fact]
	public void LakeAndRiverLabels_RespectThresholdsAndOrder()
	{
		var map = new WorldMap(Parameters, 10, 10);
		var bigLakeBody = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 24, 0, 0, 7, 2);
		bigLakeBody.Name = "Lake Big";
		var smallLakeBody = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 4, 8, 8, 9, 9);
		smallLakeBody.Name = "Lake Small";
		map.SetRiverName(0, "Big River");
		map.SetRiverName(1, "Small River");

		for (var y = 0; y <= 2; y++)
		for (var x = 0; x <= 7; x++)
			map[x, y].WaterBody = bigLakeBody;

		for (var y = 8; y <= 9; y++)
		for (var x = 8; x <= 9; x++)
			map[x, y].WaterBody = smallLakeBody;

		for (var x = 0; x <= 7; x++)
		{
			map[x, 5].RiverId = 0;
			map[x, 6].RiverId = 0;
		}

		for (var x = 0; x <= 4; x++)
			map[x, 7].RiverId = 1;

		var labels = new MapLabelGenerator().Generate(map);

		var bigLake = Assert.Single(labels, l => l.Text == "Lake Big");
		Assert.Equal(WorldMapLabelKind.Lake, bigLake.Kind);
		Assert.Equal(24, bigLake.TileCount);
		Assert.Same(bigLakeBody, map[bigLake.TileX, bigLake.TileY].WaterBody);
		Assert.DoesNotContain(labels, l => l.Text == "Lake Small");

		var bigRiver = Assert.Single(labels, l => l.Text == "Big River");
		Assert.Equal(WorldMapLabelKind.River, bigRiver.Kind);
		Assert.Equal(16, bigRiver.TileCount);
		Assert.Equal(0, map[bigRiver.TileX, bigRiver.TileY].RiverId);
		Assert.DoesNotContain(labels, l => l.Text == "Small River");

		Assert.True(labels.ToList().IndexOf(bigLake) < labels.ToList().IndexOf(bigRiver));
	}

	[Fact]
	public void UnnamedEntries_AreSkipped()
	{
		var map = new WorldMap(Parameters, 4, 4);
		var region = map.AddRegion(16);
		var lake = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 16, 0, 0, 3, 3);
		foreach (var tile in map.Tiles)
		{
			tile.Region = region;
			tile.WaterBody = lake;
		}

		var labels = new MapLabelGenerator().Generate(map);

		Assert.Empty(labels);
	}

	[Fact]
	public void GeneratedWorld_ProducesOrderedLabelsForAllCategories()
	{
		var map = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 16 });
		var labels = new MapLabelGenerator().Generate(map);

		Assert.NotEmpty(labels);
		Assert.Equal(map.RegionCount, labels.Count(l => l.Kind == WorldMapLabelKind.Region));
		Assert.Contains(labels, l => l.Kind == WorldMapLabelKind.Lake);
		Assert.Contains(labels, l => l.Kind == WorldMapLabelKind.River);

		var lastOrder = 0;
		foreach (var label in labels)
		{
			var order = label.Kind switch
			{
				WorldMapLabelKind.Region => 0,
				WorldMapLabelKind.Lake => 1,
				_ => 2
			};
			Assert.True(order >= lastOrder, "Labels must be ordered region, lake, river.");
			lastOrder = order;

			Assert.InRange(label.TileX, 0, map.Width - 1);
			Assert.InRange(label.TileY, 0, map.Height - 1);
			Assert.False(string.IsNullOrWhiteSpace(label.Text));
			Assert.True(label.TileCount >= 1);

			var tile = map[label.TileX, label.TileY];
			switch (label.Kind)
			{
				case WorldMapLabelKind.Region:
					Assert.NotNull(tile.Region);
					Assert.Equal(label.Text, tile.Region!.Name);
					Assert.True(tile.Region.HasName);
					break;
				case WorldMapLabelKind.Lake:
					Assert.True(tile.IsLake);
					Assert.NotNull(tile.WaterBody);
					Assert.True(tile.WaterBody!.HasName);
					Assert.Equal(label.Text, tile.WaterBody!.Name);
					Assert.True(label.TileCount >= MapLabelGenerator.MinLakeSize);
					break;
				case WorldMapLabelKind.River:
					Assert.Equal(label.Text, map.GetRiverName(tile.RiverId));
					Assert.True(label.TileCount >= MapLabelGenerator.MinRiverSize);
					break;
			}
		}
	}

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new MapLabelGenerator().Generate(null!));
	}

	[Fact]
	public void WorldMapLabel_ValidatesInput()
	{
		Assert.Throws<ArgumentException>(() => new WorldMapLabel(" ", 0, 0, WorldMapLabelKind.Region, 1));
		Assert.Throws<ArgumentOutOfRangeException>(() => new WorldMapLabel("Low", -1, 0, WorldMapLabelKind.Region, 1));
		Assert.Throws<ArgumentOutOfRangeException>(() => new WorldMapLabel("Low", 0, -1, WorldMapLabelKind.Region, 1));
		Assert.Throws<ArgumentOutOfRangeException>(() => new WorldMapLabel("Low", 0, 0, WorldMapLabelKind.Region, 0));
	}
}
