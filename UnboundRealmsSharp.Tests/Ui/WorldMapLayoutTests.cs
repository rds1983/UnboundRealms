using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Ui;

namespace UnboundRealmsSharp.Tests.Ui;

public class WorldMapLayoutTests
{
	[Fact]
	public void GetMapBounds_ReturnsCenteredSquareWithPadding()
	{
		var bounds = new Rectangle(0, 0, 1900, 1200);

		var map = WorldMapLayout.GetMapBounds(bounds);

		Assert.Equal(1168, map.Width);
		Assert.Equal(1168, map.Height);
		Assert.Equal(366, map.X);
		Assert.Equal(16, map.Y);
	}

	[Fact]
	public void GetMapBounds_ReturnsEmpty_WhenWidgetTooSmall()
	{
		Assert.Equal(Rectangle.Empty, WorldMapLayout.GetMapBounds(new Rectangle(0, 0, 32, 32)));
		Assert.Equal(Rectangle.Empty, WorldMapLayout.GetMapBounds(new Rectangle(0, 0, 0, 0)));
	}

	[Fact]
	public void TryGetTile_MapsPointsInsideMapBounds()
	{
		var bounds = new Rectangle(0, 0, 1900, 1200);

		Assert.True(WorldMapLayout.TryGetTile(new Point(950, 600), bounds, 257, 257, out var centerX, out var centerY));
		Assert.Equal(128, centerX);
		Assert.Equal(128, centerY);

		var map = WorldMapLayout.GetMapBounds(bounds);
		Assert.True(WorldMapLayout.TryGetTile(new Point(map.Left, map.Top), bounds, 257, 257, out var minX, out var minY));
		Assert.Equal(0, minX);
		Assert.Equal(0, minY);

		Assert.True(WorldMapLayout.TryGetTile(new Point(map.Right - 1, map.Bottom - 1), bounds, 257, 257, out var maxX, out var maxY));
		Assert.Equal(256, maxX);
		Assert.Equal(256, maxY);
	}

	[Fact]
	public void TryGetTile_HandlesRectangularMaps()
	{
		var bounds = new Rectangle(100, 50, 900, 700);
		var map = WorldMapLayout.GetMapBounds(bounds);

		Assert.True(WorldMapLayout.TryGetTile(map.Center, bounds, 200, 100, out var tileX, out var tileY));
		Assert.Equal(100, tileX);
		Assert.Equal(50, tileY);
	}

	[Fact]
	public void TryGetTile_ReturnsFalseOutsideMapArea()
	{
		var bounds = new Rectangle(0, 0, 1900, 1200);

		Assert.False(WorldMapLayout.TryGetTile(new Point(10, 10), bounds, 257, 257, out _, out _));
		Assert.False(WorldMapLayout.TryGetTile(new Point(1900, 600), bounds, 257, 257, out _, out _));
		Assert.False(WorldMapLayout.TryGetTile(new Point(950, 600), new Rectangle(0, 0, 32, 32), 257, 257, out _, out _));
	}

	[Fact]
	public void TryGetTile_ValidatesDimensions()
	{
		var bounds = new Rectangle(0, 0, 1900, 1200);

		Assert.Throws<ArgumentOutOfRangeException>(() =>
			WorldMapLayout.TryGetTile(default, bounds, 0, 257, out _, out _));
		Assert.Throws<ArgumentOutOfRangeException>(() =>
			WorldMapLayout.TryGetTile(default, bounds, 257, -1, out _, out _));
	}
}
