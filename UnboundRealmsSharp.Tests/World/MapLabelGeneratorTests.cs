using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class MapLabelGeneratorTests
{
	private static WorldParameters Parameters => new() { Seed = 1, Size = 1 };

	[Fact]
	public void RegionLabel_AnchorsNearCentroid()
	{
		var map = new WorldMap(Parameters);
		var region = map.AddRegion(map.Tiles.Count);
		region.Name = "Falmarch";
		foreach (var tile in map.Tiles)
			tile.Region = region;

		var labels = new MapLabelGenerator().Generate(map);

		var label = Assert.Single(labels);
		Assert.Equal("Falmarch", label.Text);
		Assert.Equal(WorldMapLabelKind.Region, label.Kind);
		Assert.Equal(map.Tiles.Count, label.TileCount);
		Assert.Equal(8, label.TileX);
		Assert.Equal(8, label.TileY);
		Assert.Same(region, map[label.TileX, label.TileY].Region);
	}

	[Fact]
	public void RegionLabels_AreOrderedBySize()
	{
		var map = new WorldMap(Parameters);
		var splitX = 10;
		var bigSize = splitX * map.Height;
		var smallSize = (map.Width - splitX) * map.Height;
		var big = map.AddRegion(bigSize);
		var small = map.AddRegion(smallSize);
		big.Name = "Big Hold";
		small.Name = "Small Hold";

		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
			map[x, y].Region = x < splitX ? big : small;

		var labels = new MapLabelGenerator().Generate(map);

		Assert.Equal(2, labels.Count);
		Assert.Equal("Big Hold", labels[0].Text);
		Assert.Equal(bigSize, labels[0].TileCount);
		Assert.Equal("Small Hold", labels[1].Text);
		Assert.Equal(smallSize, labels[1].TileCount);
		Assert.Same(big, map[labels[0].TileX, labels[0].TileY].Region);
		Assert.Same(small, map[labels[1].TileX, labels[1].TileY].Region);
	}

	[Fact]
	public void LakeAndRiverLabels_RespectThresholdsAndOrder()
	{
		var map = new WorldMap(Parameters);
		var bigLakeBody = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 24, 0, 0, 7, 2);
		bigLakeBody.Name = "Lake Big";
		var smallLakeBody = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 4, 8, 8, 9, 9);
		smallLakeBody.Name = "Lake Small";
		var bigRiverBody = map.AddWaterBody(WaterBodyKind.River, 0.5f, 16, 0, 5, 7, 6);
		bigRiverBody.Name = "Big River";
		var smallRiverBody = map.AddWaterBody(WaterBodyKind.River, 0.5f, 5, 0, 7, 4, 7);
		smallRiverBody.Name = "Small River";

		for (var y = 0; y <= 2; y++)
		for (var x = 0; x <= 7; x++)
			map[x, y].WaterBody = bigLakeBody;

		for (var y = 8; y <= 9; y++)
		for (var x = 8; x <= 9; x++)
			map[x, y].WaterBody = smallLakeBody;

		for (var x = 0; x <= 7; x++)
		{
			map[x, 5].WaterBody = bigRiverBody;
			map[x, 6].WaterBody = bigRiverBody;
		}

		for (var x = 0; x <= 4; x++)
			map[x, 7].WaterBody = smallRiverBody;

		var labels = new MapLabelGenerator().Generate(map);

		var bigLake = Assert.Single(labels, l => l.Text == "Lake Big");
		Assert.Equal(WorldMapLabelKind.Lake, bigLake.Kind);
		Assert.Equal(24, bigLake.TileCount);
		Assert.Same(bigLakeBody, map[bigLake.TileX, bigLake.TileY].WaterBody);
		Assert.DoesNotContain(labels, l => l.Text == "Lake Small");

		var bigRiver = Assert.Single(labels, l => l.Text == "Big River");
		Assert.Equal(WorldMapLabelKind.River, bigRiver.Kind);
		Assert.Equal(16, bigRiver.TileCount);
		Assert.Same(bigRiverBody, map[bigRiver.TileX, bigRiver.TileY].WaterBody);
		Assert.DoesNotContain(labels, l => l.Text == "Small River");

		Assert.True(labels.ToList().IndexOf(bigLake) < labels.ToList().IndexOf(bigRiver));
	}

	[Fact]
	public void UnnamedEntries_AreSkipped()
	{
		var map = new WorldMap(Parameters);
		var region = map.AddRegion(map.Tiles.Count);
		var lake = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, map.Tiles.Count, 0, 0, map.Width - 1, map.Height - 1);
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
					Assert.Equal(WaterBodyKind.Lake, tile.WaterBodyKind);
					Assert.NotNull(tile.WaterBody);
					Assert.True(tile.WaterBody!.HasName);
					Assert.Equal(label.Text, tile.WaterBody!.Name);
					Assert.True(label.TileCount >= MapLabelGenerator.MinLakeSize);
					break;
				case WorldMapLabelKind.River:
					Assert.Equal(label.Text, map.GetRiverNameAt(label.TileX, label.TileY));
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
