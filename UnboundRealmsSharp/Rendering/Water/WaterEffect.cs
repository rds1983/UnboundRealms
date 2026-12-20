using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Utility;

namespace UnboundRealmsSharp.Rendering.Water;

/// <summary>
/// Water surface effect: animated normal-map ripple normals, Schlick Fresnel, sky reflection, sun
/// specular highlight, Nursia-style depth-based shoreline alpha blending, and screen-map
/// refraction for transparency.
/// </summary>
public sealed class WaterEffect : BaseEffect
{
	private const float DefaultNormalTiling = 0.125f;

	private readonly Texture2D _normalTexture;
	private readonly EffectParameter _worldParameter;
	private readonly EffectParameter _viewProjectionParameter;
	private readonly EffectParameter _cameraPositionParameter;
	private readonly EffectParameter _sunDirectionParameter;
	private readonly EffectParameter _sunColorParameter;
	private readonly EffectParameter _waterTintParameter;
	private readonly EffectParameter _waterColorParameter;
	private readonly EffectParameter _skyHorizonColorParameter;
	private readonly EffectParameter _skyZenithColorParameter;
	private readonly EffectParameter _timeParameter;
	private readonly EffectParameter _waveStrengthParameter;
	private readonly EffectParameter _specularPowerParameter;
	private readonly EffectParameter _nearPlaneParameter;
	private readonly EffectParameter _farPlaneParameter;
	private readonly EffectParameter _edgeFactorParameter;
	private readonly EffectParameter _murkinessStartParameter;
	private readonly EffectParameter _murkinessFactorParameter;
	private readonly EffectParameter _normalTilingParameter;
	private readonly EffectParameter _sceneDepthParameter;
	private readonly EffectParameter _screenMapParameter;
	private readonly EffectParameter _normalMapParameter;

	private Vector3 _sunDirection = Vector3.Normalize(new Vector3(-0.35f, 0.85f, -0.4f));
	private Vector3 _sunColor = new(0.95f, 0.9f, 0.8f);
	private Vector3 _waterTint = new(0.85f, 0.93f, 0.97f);
	private Vector3 _waterColor = new(0.06f, 0.25f, 0.33f);
	private Vector3 _skyHorizonColor = new(0.62f, 0.78f, 0.92f);
	private Vector3 _skyZenithColor = new(0.12f, 0.34f, 0.72f);
	private Texture2D? _sceneDepth;
	private Texture2D? _screenMap;
	private float _time;
	private float _waveStrength = 1f;
	private float _specularPower = 128f;
	private float _edgeFactor = 1f;
	private float _murkinessStart = 1f;
	private float _murkinessFactor = 8f;
	private float _normalTiling = DefaultNormalTiling;
	private bool _parametersDirty = true;
	private bool _texturesDisposed;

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

	// Tint applied to the scene color refracted through the water (multiplicative).
	public Vector3 WaterTint
	{
		get => _waterTint;
		set
		{
			_waterTint = value;
			_parametersDirty = true;
		}
	}

	// Opaque water color that refracted light fades into as depth increases (deep water color).
	public Vector3 WaterColor
	{
		get => _waterColor;
		set
		{
			_waterColor = value;
			_parametersDirty = true;
		}
	}

	// View-space water depth (metres) at which murkiness starts, and its absorption rate
	// (Nursia's MurkinessStart/MurkinessFactor; 0 disables the fade).
	public float MurkinessStart
	{
		get => _murkinessStart;
		set
		{
			_murkinessStart = value;
			_parametersDirty = true;
		}
	}

	public float MurkinessFactor
	{
		get => _murkinessFactor;
		set
		{
			_murkinessFactor = value;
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

	// Normal-map repeats per world metre (0.125 = one tile every 8 metres).
	public float NormalTiling
	{
		get => _normalTiling;
		set
		{
			_normalTiling = value;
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

	// Screen-space copy of the opaque scene (terrain/sky) sampled for water refraction.
	public void SetScreenMap(Texture2D screenMap)
	{
		if (screenMap is null)
			throw new ArgumentNullException(nameof(screenMap));
		if (ReferenceEquals(_screenMap, screenMap))
			return;

		_screenMap = screenMap;
		_parametersDirty = true;
	}

	public WaterEffect()
		: base(CompiledEffectLoader.LoadBytes("Water"))
	{
		_normalTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/water_normal.png");

		// The shader outputs straight (non-premultiplied) alpha; NonPremultiplied blends it as
		// src * alpha + dst * (1 - alpha), which makes the shoreline fade reveal the terrain beneath.
		BlendState = BlendState.NonPremultiplied;
		_worldParameter = GetParameter("cWorld");
		_viewProjectionParameter = GetParameter("cViewProjection");
		_cameraPositionParameter = GetParameter("cCameraPosition");
		_sunDirectionParameter = GetParameter("cSunDirection");
		_sunColorParameter = GetParameter("cSunColor");
		_waterTintParameter = GetParameter("cWaterTint");
		_waterColorParameter = GetParameter("cWaterColor");
		_skyHorizonColorParameter = GetParameter("cSkyHorizonColor");
		_skyZenithColorParameter = GetParameter("cSkyZenithColor");
		_timeParameter = GetParameter("cTime");
		_waveStrengthParameter = GetParameter("cWaveStrength");
		_specularPowerParameter = GetParameter("cSpecularPower");
		_nearPlaneParameter = GetParameter("cNearPlane");
		_farPlaneParameter = GetParameter("cFarPlane");
		_edgeFactorParameter = GetParameter("cEdgeFactor");
		_murkinessStartParameter = GetParameter("cMurkinessStart");
		_murkinessFactorParameter = GetParameter("cMurkinessFactor");
		_normalTilingParameter = GetParameter("cNormalTiling");
		_sceneDepthParameter = GetParameter("SceneDepthMap");
		_screenMapParameter = GetParameter("ScreenMap");
		_normalMapParameter = GetParameter("NormalMap");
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
		_waterTintParameter.SetValue(_waterTint);
		_waterColorParameter.SetValue(_waterColor);
		_skyHorizonColorParameter.SetValue(_skyHorizonColor);
		_skyZenithColorParameter.SetValue(_skyZenithColor);
		_timeParameter.SetValue(_time);
		_waveStrengthParameter.SetValue(_waveStrength);
		_specularPowerParameter.SetValue(_specularPower);
		_edgeFactorParameter.SetValue(_edgeFactor);
		_murkinessStartParameter.SetValue(_murkinessStart);
		_murkinessFactorParameter.SetValue(_murkinessFactor);
		_normalTilingParameter.SetValue(_normalTiling);
		_normalMapParameter.SetValue(_normalTexture);
		if (_sceneDepth is not null)
			_sceneDepthParameter.SetValue(_sceneDepth);
		if (_screenMap is not null)
			_screenMapParameter.SetValue(_screenMap);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && !_texturesDisposed)
		{
			_texturesDisposed = true;
			_normalTexture.Dispose();
		}

		base.Dispose(disposing);
	}
}
