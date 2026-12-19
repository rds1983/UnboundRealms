using Microsoft.Xna.Framework.Graphics;

namespace UnboundRealmsSharp;

/// <summary>
/// Holds application-wide singleton services so systems that need them can access them without
/// threading them through every method call. Initialized by <see cref="UnboundRealmsGame"/>.
/// </summary>
public static class UR
{
	private static GraphicsDevice? _graphicsDevice;

	public static GraphicsDevice GraphicsDevice
	{
		get => _graphicsDevice ?? throw new InvalidOperationException("UR.GraphicsDevice has not been initialized.");
		set => _graphicsDevice = value ?? throw new ArgumentNullException(nameof(value));
	}
}
