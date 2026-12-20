using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Utility;

namespace UnboundRealmsSharp.Rendering.Depth;

/// <summary>
/// Full-screen debug visualisation of the scene depth buffer: near surfaces are bright, far
/// surfaces fade to black, and background pixels are black.
/// </summary>
public sealed class DepthViewEffect : BaseEffect
{
	private readonly EffectParameter _maxDepthParameter;
	private readonly EffectParameter _nearPlaneParameter;
	private readonly EffectParameter _farPlaneParameter;
	private readonly EffectParameter _sceneDepthParameter;

	private float _maxDepth = 1024f;
	private Texture2D? _sceneDepth;
	private bool _parametersDirty = true;

	public float MaxDepth
	{
		get => _maxDepth;
		set
		{
			_maxDepth = value;
			_parametersDirty = true;
		}
	}

	public DepthViewEffect()
		: base(CompiledEffectLoader.LoadBytes("DepthView"))
	{
		_maxDepthParameter = GetParameter("cMaxDepth");
		_nearPlaneParameter = GetParameter("cNearPlane");
		_farPlaneParameter = GetParameter("cFarPlane");
		_sceneDepthParameter = GetParameter("SceneDepthMap");
	}

	public void SetDepth(Texture2D sceneDepth)
	{
		if (sceneDepth is null)
			throw new ArgumentNullException(nameof(sceneDepth));
		if (ReferenceEquals(_sceneDepth, sceneDepth))
			return;

		_sceneDepth = sceneDepth;
		_parametersDirty = true;
	}

	protected override void UpdateMatrixParameters()
	{
		// The depth buffer stores projected depth; the shader needs the camera planes to linearize it.
		_nearPlaneParameter.SetValue(Camera.NearPlane);
		_farPlaneParameter.SetValue(Camera.FarPlane);
	}

	protected override void OnApply()
	{
		if (_parametersDirty)
		{
			_maxDepthParameter.SetValue(_maxDepth);
			if (_sceneDepth is not null)
				_sceneDepthParameter.SetValue(_sceneDepth);
			_parametersDirty = false;
		}

		base.OnApply();
	}
}
