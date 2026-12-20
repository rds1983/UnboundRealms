using Microsoft.Xna.Framework.Graphics;

namespace UnboundRealmsSharp;

/// <summary>
/// Holds application-wide singleton services so systems that need them can access them without
/// threading them through every method call. Initialized by <see cref="UnboundRealmsGame"/>.
/// </summary>
public static class UR
{
	private static UnboundRealmsGame? _game;

	/// <summary>The active game instance, set once by <see cref="UnboundRealmsGame"/> on construction.</summary>
	public static UnboundRealmsGame Game
	{
		get => _game ?? throw new InvalidOperationException("UR.Game has not been initialized.");
		set => _game = value ?? throw new ArgumentNullException(nameof(value));
	}

	/// <summary>The active graphics device, proxied from the game instance.</summary>
	public static GraphicsDevice GraphicsDevice => Game.GraphicsDevice;
}
