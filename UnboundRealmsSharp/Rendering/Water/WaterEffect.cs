using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Utility;

namespace UnboundRealmsSharp.Rendering.Water;

/// <summary>
/// Water surface effect: animated analytic ripple normals, Schlick Fresnel, sky reflection,
/// sun specular highlight, sun/ambient-lit water body color, and Nursia-style depth-based
/// shoreline alpha blending.
/// </summary>
public sealed class WaterEffect : BaseEffect
{
	private readonly EffectParameter _worldParameter;
	private readonly EffectParameter _viewProjectionParameter;
	private readonly EffectParameter _cameraPositionParameter;
	private readonly EffectParameter _sunDirectionParameter;
	private readonly EffectParameter _sunColorParameter;
	private readonly EffectParameter _ambientColorParameter;
	private readonly EffectParameter _waterColorParameter;
	private readonly EffectParameter _skyHorizonColorParameter;
	private readonly EffectParameter _skyZenithColorParameter;
	private readonly EffectParameter _timeParameter;
	private readonly EffectParameter _waveStrengthParameter;
	private readonly EffectParameter _specularPowerParameter;
	private readonly EffectParameter _nearPlaneParameter;
	private readonly EffectParameter _farPlaneParameter;
	private readonly EffectParameter _edgeFactorParameter;
	private readonly EffectParameter _sceneDepthParameter;

	private Vector3 _sunDirection = Vector3.Normalize(new Vector3(-0.35f, 0.85f, -0.4f));
	private Vector3 _sunColor = new(0.95f, 0.9f, 0.8f);
	private Vector3 _ambientColor = new(0.3f, 0.35f, 0.44f);
	private Vector3 _waterColor = new(0.05f, 0.24f, 0.32f);
	private Vector3 _skyHorizonColor = new(0.62f, 0.78f, 0.92f);
	private Vector3 _skyZenithColor = new(0.12f, 0.34f, 0.72f);
	private Texture2D? _sceneDepth;
	private float _time;
	private float _waveStrength = 1f;
	private float _specularPower = 128f;
	private float _edgeFactor = 1f;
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

	public Vector3 AmbientColor
	{
		get => _ambientColor;
		set
		{
			_ambientColor = value;
			_parametersDirty = true;
		}
	}

	public Vector3 WaterColor
	{
		get => _waterColor;
		set
		{
			_waterColor = value;
			_parametersDirty = true;
		}
	}

	public Vector3 SkyHorizonColor
	{
		get => _skyHorizonColor;
		set
		{
			_skyHorizonColor = value;
			_parametersDirty = true;
		}
	}

	public Vector3 SkyZenithColor
	{
		get => _skyZenithColor;
		set
		{
			_skyZenithColor = value;
			_parametersDirty = true;
		}
	}

	public float Time
	{
		get => _time;
		set
		{
			_time = value;
			_parametersDirty = true;
		}
	}

	public float WaveStrength
	{
		get => _waveStrength;
		set
		{
			_waveStrength = value;
			_parametersDirty = true;
		}
	}

	public float SpecularPower
	{
		get => _specularPower;
		set
		{
			_specularPower = value;
			_parametersDirty = true;
		}
	}

	// Water depth (in view-space metres) over which the shoreline fades from transparent to opaque.
	public float EdgeFactor
	{
		get => _edgeFactor;
		set
		{
			_edgeFactor = value;
			_parametersDirty = true;
		}
	}

	public void SetSceneDepth(Texture2D sceneDepth)
	{
		if (sceneDepth is null)
			throw new ArgumentNullException(nameof(sceneDepth));
		if (ReferenceEquals(_sceneDepth, sceneDepth))
			return;

		_sceneDepth = sceneDepth;
		_parametersDirty = true;
	}

	public WaterEffect()
		: base(CompiledEffectLoader.LoadBytes("Water"))
	{
		// The shader outputs straight (non-premultiplied) alpha; NonPremultiplied blends it as
		// src * alpha + dst * (1 - alpha), which makes the shoreline fade reveal the terrain beneath.
		BlendState = BlendState.NonPremultiplied;
		_worldParameter = GetParameter("cWorld");
		_viewProjectionParameter = GetParameter("cViewProjection");
		_cameraPositionParameter = GetParameter("cCameraPosition");
		_sunDirectionParameter = GetParameter("cSunDirection");
		_sunColorParameter = GetParameter("cSunColor");
		_ambientColorParameter = GetParameter("cAmbientColor");
		_waterColorParameter = GetParameter("cWaterColor");
		_skyHorizonColorParameter = GetParameter("cSkyHorizonColor");
		_skyZenithColorParameter = GetParameter("cSkyZenithColor");
		_timeParameter = GetParameter("cTime");
		_waveStrengthParameter = GetParameter("cWaveStrength");
		_specularPowerParameter = GetParameter("cSpecularPower");
		_nearPlaneParameter = GetParameter("cNearPlane");
		_farPlaneParameter = GetParameter("cFarPlane");
		_edgeFactorParameter = GetParameter("cEdgeFactor");
		_sceneDepthParameter = GetParameter("SceneDepthMap");
	}

	protected override void UpdateMatrixParameters()
	{
		_worldParameter.SetValue(World);
		_viewProjectionParameter.SetValue(Camera.ViewProjection);
		_cameraPositionParameter.SetValue(Camera.ViewPosition);
		// The depth buffer stores projected depth; the shader linearizes it with the camera planes.
		_nearPlaneParameter.SetValue(Camera.NearPlane);
		_farPlaneParameter.SetValue(Camera.FarPlane);
	}

	protected override void OnApply()
	{
		if (_parametersDirty)
		{
			UpdateWaterParameters();
			_parametersDirty = false;
		}

		base.OnApply();
	}

	private void UpdateWaterParameters()
	{
		_sunDirectionParameter.SetValue(_sunDirection);
		_sunColorParameter.SetValue(_sunColor);
		_ambientColorParameter.SetValue(_ambientColor);
		_waterColorParameter.SetValue(_waterColor);
		_skyHorizonColorParameter.SetValue(_skyHorizonColor);
		_skyZenithColorParameter.SetValue(_skyZenithColor);
		_timeParameter.SetValue(_time);
		_waveStrengthParameter.SetValue(_waveStrength);
		_specularPowerParameter.SetValue(_specularPower);
		_edgeFactorParameter.SetValue(_edgeFactor);
		if (_sceneDepth is not null)
			_sceneDepthParameter.SetValue(_sceneDepth);
	}
}
