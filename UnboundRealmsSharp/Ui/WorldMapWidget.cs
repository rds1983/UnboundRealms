using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui;

public sealed class WorldMapWidget : Widget
{
	private static readonly Color BackdropColor = new(14, 16, 22);
	private static readonly Color BorderColor = new(60, 66, 78);

	private readonly Texture2D _mapTexture;
	private readonly WorldMap _world;

	public WorldMapWidget(Texture2D mapTexture, WorldMap world)
	{
		_mapTexture = mapTexture ?? throw new ArgumentNullException(nameof(mapTexture));
		_world = world ?? throw new ArgumentNullException(nameof(world));
		HorizontalAlignment = HorizontalAlignment.Stretch;
		VerticalAlignment = VerticalAlignment.Stretch;
		Background = new SolidBrush(BackdropColor);
		Border = new SolidBrush(BorderColor);
		BorderThickness = new Thickness(2);
	}

	public WorldMap World => _world;

	protected override Point InternalMeasure(Point availableSize) => availableSize;

	public override void InternalRender(RenderContext context)
	{
		var bounds = ActualBounds;
		if (bounds.Width <= 0 || bounds.Height <= 0)
			return;

		const int padding = 16;
		var side = Math.Min(bounds.Width, bounds.Height) - padding * 2;
		if (side <= 0)
			return;

		var destination = new Rectangle(
			bounds.X + (bounds.Width - side) / 2,
			bounds.Y + (bounds.Height - side) / 2,
			side,
			side);

		context.Draw(_mapTexture, destination, null, Color.White, 0f, 0f, TextureFiltering.Nearest);
	}
}
