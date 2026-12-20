using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Utility;

namespace UnboundRealmsSharp.Rendering.Sky;

/// <summary>
/// Procedural sky and sun atmosphere effect. Drawn as a full-screen pass before the terrain;
/// the pixel shader reconstructs view rays from the inverse view-projection and shades a
/// zenith-to-horizon gradient, horizon haze, sun halo, and sun disc.
/// </summary>
public sealed class SkyEffect : BaseEffect
{
	private readonly EffectParameter _inverseViewProjectionParameter;
	private readonly EffectParameter _cameraPositionParameter;
	private readonly EffectParameter _sunDirectionParameter;
	private readonly EffectParameter _sunColorParameter;
	private readonly EffectParameter _zenithColorParameter;
	private readonly EffectParameter _horizonColorParameter;
	private readonly EffectParameter _groundColorParameter;
	private readonly EffectParameter _sunSizeParameter;
	private readonly EffectParameter _atmosphereStrengthParameter;

	private Vector3 _sunDirection = Vector3.Normalize(new Vector3(-0.35f, 0.85f, -0.4f));
	private Vector3 _sunColor = new(0.95f, 0.9f, 0.8f);
	private Vector3 _zenithColor = new(0.12f, 0.34f, 0.72f);
	private Vector3 _horizonColor = new(0.62f, 0.78f, 0.92f);
	private Vector3 _groundColor = new(0.22f, 0.26f, 0.30f);
	private float _sunSize = 0.012f;
	private float _atmosphereStrength = 1f;
	private bool _parametersDirty = true;

	public Vector3 SunDirection
	{
		get => _sunDirection;
		set
		{
			_sunDirection = value;
			_parametersDirty = true;
		}
	}

	public Vector3 SunColor
	{
		get => _sunColor;
		set
		{
			_sunColor = value;
			_parametersDirty = true;
		}
	}

	public Vector3 ZenithColor
	{
		get => _zenithColor;
		set
		{
			_zenithColor = value;
			_parametersDirty = true;
		}
	}

	public Vector3 HorizonColor
	{
		get => _horizonColor;
		set
		{
			_horizonColor = value;
			_parametersDirty = true;
		}
	}

	public Vector3 GroundColor
	{
		get => _groundColor;
		set
		{
			_groundColor = value;
			_parametersDirty = true;
		}
	}

	// Angular radius of the sun disc in radians.
	public float SunSize
	{
		get => _sunSize;
		set
		{
			_sunSize = value;
			_parametersDirty = true;
		}
	}

	public float AtmosphereStrength
	{
		get => _atmosphereStrength;
		set
		{
			_atmosphereStrength = value;
			_parametersDirty = true;
		}
	}

	public SkyEffect()
		: base(CompiledEffectLoader.LoadBytes("Sky"))
	{
		_inverseViewProjectionParameter = GetParameter("cInverseViewProjection");
		_cameraPositionParameter = GetParameter("cCameraPosition");
		_sunDirectionParameter = GetParameter("cSunDirection");
		_sunColorParameter = GetParameter("cSunColor");
		_zenithColorParameter = GetParameter("cZenithColor");
		_horizonColorParameter = GetParameter("cHorizonColor");
		_groundColorParameter = GetParameter("cGroundColor");
		_sunSizeParameter = GetParameter("cSunSize");
		_atmosphereStrengthParameter = GetParameter("cAtmosphereStrength");
	}

	protected override void UpdateMatrixParameters()
	{
		// Derived from the current camera matrices so the sky reconstructs world rays correctly
		// for any camera mode.
		_inverseViewProjectionParameter.SetValue(Matrix.Invert(ViewProjection));
		_cameraPositionParameter.SetValue(Matrix.Invert(View).Translation);
	}

	protected override void OnApply()
	{
		if (_parametersDirty)
		{
			UpdateSkyParameters();
			_parametersDirty = false;
		}

		base.OnApply();
	}

	private void UpdateSkyParameters()
	{
		_sunDirectionParameter.SetValue(_sunDirection);
		_sunColorParameter.SetValue(_sunColor);
		_zenithColorParameter.SetValue(_zenithColor);
		_horizonColorParameter.SetValue(_horizonColor);
		_groundColorParameter.SetValue(_groundColor);
		_sunSizeParameter.SetValue(_sunSize);
		_atmosphereStrengthParameter.SetValue(_atmosphereStrength);
	}
}
