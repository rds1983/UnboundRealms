using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui;

public sealed class WorldMapWidget : Widget
{
	private static readonly Color BackdropColor = new(14, 16, 22);
	private static readonly Color BorderColor = new(60, 66, 78);
	private static readonly Color RegionLabelColor = new(255, 236, 179);
	private static readonly Color LakeLabelColor = new(200, 240, 255);
	private static readonly Color RiverLabelColor = new(225, 240, 250);
	private static readonly Color LabelShadowColor = new(0, 0, 0, 190);
	private const float LabelPadding = 2f;

	private readonly Texture2D _mapTexture;
	private readonly WorldMap _world;
	private readonly IReadOnlyList<WorldMapLabel> _labels;
	private readonly SpriteFontBase _regionFont;
	private readonly SpriteFontBase _lakeFont;
	private readonly SpriteFontBase _riverFont;

	public event Action<int, int>? TileClicked;

	public WorldMapWidget(Texture2D mapTexture, WorldMap world)
	{
		_mapTexture = mapTexture ?? throw new ArgumentNullException(nameof(mapTexture));
		_world = world ?? throw new ArgumentNullException(nameof(world));
		HorizontalAlignment = HorizontalAlignment.Stretch;
		VerticalAlignment = VerticalAlignment.Stretch;
		Background = new SolidBrush(BackdropColor);
		Border = new SolidBrush(BorderColor);
		BorderThickness = new Thickness(2);

		_labels = new MapLabelGenerator().Generate(world);
		var fontSystem = DefaultAssets.DebugFontSystem;
		_regionFont = fontSystem.GetFont(16f);
		_lakeFont = fontSystem.GetFont(11f);
		_riverFont = fontSystem.GetFont(10f);
	}

	public WorldMap World => _world;

	protected override Point InternalMeasure(Point availableSize) => availableSize;

	public override void InternalRender(RenderContext context)
	{
		var bounds = ActualBounds;
		if (bounds.Width <= 0 || bounds.Height <= 0)
			return;

		var destination = WorldMapLayout.GetMapBounds(bounds);
		if (destination.Width <= 0 || destination.Height <= 0)
			return;

		context.Draw(_mapTexture, destination, null, Color.White, 0f, 0f, TextureFiltering.Nearest);
		DrawLabels(context, destination);
	}

	public override void OnTouchDown()
	{
		base.OnTouchDown();

		var local = LocalMousePosition;
		if (local is null)
			return;

		var position = new Point(ActualBounds.X + local.Value.X, ActualBounds.Y + local.Value.Y);
		if (WorldMapLayout.TryGetTile(position, ActualBounds, _world.Width, _world.Height, out var tileX, out var tileY))
			TileClicked?.Invoke(tileX, tileY);
	}

	private void DrawLabels(RenderContext context, Rectangle destination)
	{
		var placed = new List<LabelBounds>();
		var scaleX = destination.Width / (float)_world.Width;
		var scaleY = destination.Height / (float)_world.Height;

		foreach (var label in _labels)
		{
			var font = label.Kind switch
			{
				WorldMapLabelKind.Region => _regionFont,
				WorldMapLabelKind.Lake => _lakeFont,
				_ => _riverFont
			};
			var text = label.Kind == WorldMapLabelKind.Region
				? label.Text.ToUpperInvariant()
				: label.Text;
			var textSize = font.MeasureString(text);
			if (textSize.X <= 0f || textSize.Y <= 0f)
				continue;
			if (textSize.X > destination.Width - 8 || textSize.Y > destination.Height - 8)
				continue;

			var anchorX = destination.X + (label.TileX + 0.5f) * scaleX;
			var anchorY = destination.Y + (label.TileY + 0.5f) * scaleY;
			if (!TryPlace(anchorX, anchorY, textSize.X, textSize.Y, destination, placed, out var position))
				continue;

			var color = label.Kind switch
			{
				WorldMapLabelKind.Region => RegionLabelColor,
				WorldMapLabelKind.Lake => LakeLabelColor,
				_ => RiverLabelColor
			};

			context.DrawString(font, text, new Vector2(position.X + 1f, position.Y + 1f), LabelShadowColor, Vector2.One, 0f);
			context.DrawString(font, text, position, color, Vector2.One, 0f);
		}
	}

	private static bool TryPlace(
		float anchorX,
		float anchorY,
		float width,
		float height,
		Rectangle bounds,
		List<LabelBounds> placed,
		out Vector2 position)
	{
		var minX = bounds.Left + 4f;
		var maxX = bounds.Right - width - 4f;
		var minY = bounds.Top + 4f;
		var maxY = bounds.Bottom - height - 4f;

		var offsets = new[]
		{
			new Vector2(0f, 0f),
			new Vector2(0f, -(height + 4f)),
			new Vector2(0f, height + 4f),
			new Vector2(-(width * 0.5f + 6f), 0f),
			new Vector2(width * 0.5f + 6f, 0f)
		};

		foreach (var offset in offsets)
		{
			var left = Math.Clamp(anchorX - width * 0.5f + offset.X, minX, maxX);
			var top = Math.Clamp(anchorY - height * 0.5f + offset.Y, minY, maxY);
			var candidate = new LabelBounds(left, top, width, height);
			if (Overlaps(placed, candidate))
				continue;

			placed.Add(candidate);
			position = new Vector2(left, top);
			return true;
		}

		position = default;
		return false;
	}

	private static bool Overlaps(List<LabelBounds> placed, LabelBounds candidate)
	{
		foreach (var other in placed)
		{
			if (candidate.X < other.X + other.Width + LabelPadding &&
				candidate.X + candidate.Width + LabelPadding > other.X &&
				candidate.Y < other.Y + other.Height + LabelPadding &&
				candidate.Y + candidate.Height + LabelPadding > other.Y)
			{
				return true;
			}
		}

		return false;
	}

	private readonly record struct LabelBounds(float X, float Y, float Width, float Height);
}
