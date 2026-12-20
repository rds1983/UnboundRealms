using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Utility;

namespace UnboundRealmsSharp.Rendering.Depth;

/// <summary>
/// Writes projected (clip-space) depth for the opaque scene into the red channel of the scene
/// depth buffer; <see cref="WaterEffect"/> linearizes it with the camera near/far planes.
/// </summary>
public sealed class DepthEffect : BaseEffect
{
	private readonly EffectParameter _worldParameter;
	private readonly EffectParameter _viewProjectionParameter;

	public DepthEffect()
		: base(CompiledEffectLoader.LoadBytes("Depth"))
	{
		_worldParameter = GetParameter("cWorld");
		_viewProjectionParameter = GetParameter("cViewProjection");
	}

	protected override void UpdateMatrixParameters()
	{
		_worldParameter.SetValue(World);
		_viewProjectionParameter.SetValue(Camera.ViewProjection);
	}
}
