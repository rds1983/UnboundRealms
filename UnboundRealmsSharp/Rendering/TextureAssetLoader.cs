using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StbImageSharp;

namespace UnboundRealmsSharp.Rendering;

public static class TextureAssetLoader
{
	public static Texture2D LoadFromFile(GraphicsDevice graphicsDevice, string relativePath)
	{
		if (graphicsDevice is null)
			throw new ArgumentNullException(nameof(graphicsDevice));
		if (string.IsNullOrWhiteSpace(relativePath))
			throw new ArgumentException("Relative path must be non-empty.", nameof(relativePath));

		var path = Path.Combine(AppContext.BaseDirectory, relativePath);
		if (!File.Exists(path))
			throw new FileNotFoundException($"Texture asset not found at '{path}'.", path);

		using var stream = File.OpenRead(path);
		var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
		if (image is null)
			throw new InvalidOperationException($"Failed to decode texture '{path}'.");

		var pixels = new Color[image.Width * image.Height];
		for (var i = 0; i < pixels.Length; i++)
		{
			var offset = i * 4;
			pixels[i] = new Color(
				image.Data[offset],
				image.Data[offset + 1],
				image.Data[offset + 2],
				image.Data[offset + 3]);
		}

		var texture = new Texture2D(graphicsDevice, image.Width, image.Height, false, SurfaceFormat.Color);
		texture.SetData(pixels);
		return texture;
	}
}
