using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace UnboundRealmsSharp.Rendering.Depth;

/// <summary>
/// Reusable screen-sized depth buffer. Rendering opaque geometry with <see cref="DepthEffect"/>
/// into <see cref="Target"/> stores projected (clip-space) depth in the red channel; later passes
/// (such as water shoreline blending) linearize it with the camera near/far planes. The render
/// target is recreated when the viewport size changes.
/// </summary>
public sealed class SceneDepthBuffer : IDisposable
{
	private RenderTarget2D? _target;

	public DepthEffect Effect { get; }
	public RenderTarget2D Target =>
		_target ?? throw new InvalidOperationException("Scene depth buffer has not been sized yet.");

	public SceneDepthBuffer()
	{
		Effect = new DepthEffect();
	}

	public void EnsureSize(int width, int height)
	{
		if (width <= 0 || height <= 0)
			throw new ArgumentOutOfRangeException(nameof(width), width, "Target size must be positive.");
		if (_target is not null && _target.Width == width && _target.Height == height)
			return;

		_target?.Dispose();
		_target = new RenderTarget2D(
			UR.GraphicsDevice,
			width,
			height,
			false,
			SurfaceFormat.Single,
			DepthFormat.Depth24);
	}

	public void Dispose()
	{
		_target?.Dispose();
		_target = null;
		Effect.Dispose();
	}
}
