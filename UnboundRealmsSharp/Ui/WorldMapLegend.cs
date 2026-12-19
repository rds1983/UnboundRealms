using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui;

public static class WorldMapLegend
{
	public static Widget Build(WorldParameters parameters, WorldMap map)
	{
		if (parameters is null)
			throw new ArgumentNullException(nameof(parameters));
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var panel = new VerticalStackPanel
		{
			Spacing = 5,
			Padding = new Thickness(12),
			Margin = new Thickness(0, 16, 16, 0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Background = new SolidBrush(new Color(18, 20, 28, 220))
		};

		panel.Widgets.Add(new Label
		{
			Text = $"Unbound Realms - Seed {parameters.Seed}",
			TextColor = new Color(235, 240, 248),
			Margin = new Thickness(0, 0, 0, 2)
		});

		panel.Widgets.Add(new Label
		{
			Text = $"{parameters.Size}x{parameters.Size} chunks - {map.Width}x{map.Height} tiles",
			TextColor = new Color(190, 200, 214),
			Margin = new Thickness(0, 0, 0, 2)
		});

		panel.Widgets.Add(new Label
		{
			Text = "Click map to travel - M returns to map",
			TextColor = new Color(160, 176, 196),
			Margin = new Thickness(0, 0, 0, 6)
		});

		foreach (var tile in Enum.GetValues<MapTileType>())
		{
			var count = map.Count(tile);
			if (count == 0)
				continue;

			var row = new HorizontalStackPanel { Spacing = 8 };
			row.Widgets.Add(new Panel
			{
				Width = 18,
				Height = 14,
				VerticalAlignment = VerticalAlignment.Center,
				Background = new SolidBrush(MapTilePalette.GetColor(tile))
			});
			row.Widgets.Add(new Label
			{
				Text = $"{FormatName(tile)} ({count})",
				TextColor = new Color(220, 226, 236)
			});
			panel.Widgets.Add(row);
		}

		return panel;
	}

	private static string FormatName(MapTileType tile)
	{
		var name = tile.ToString();
		var result = new System.Text.StringBuilder(name.Length + 2);
		for (var i = 0; i < name.Length; i++)
		{
			if (i > 0 && char.IsUpper(name[i]))
				result.Append(' ');
			result.Append(name[i]);
		}
		return result.ToString();
	}
}
