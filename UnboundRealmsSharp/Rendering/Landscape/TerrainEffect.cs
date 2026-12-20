using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Utility;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Landscape;

public sealed class TerrainEffect : BaseEffect
{
	private const float DefaultDetailTiling = 8f;

	private readonly Texture2D _grassTexture;
	private readonly Texture2D _rockTexture;
	private readonly Texture2D _snowTexture;
	private readonly Texture2D _sandTexture;
	private readonly EffectParameter _viewProjectionParameter;
	private readonly EffectParameter _sunDirectionParameter;
	private readonly EffectParameter _sunColorParameter;
	private readonly EffectParameter _ambientColorParameter;
	private readonly EffectParameter _splatParamsParameter;
	private readonly EffectParameter _detailTilingParameter;
	private readonly EffectParameter _tintParameter;
	private readonly EffectParameter _splatMapParameter;
	private readonly EffectParameter _grassMapParameter;
	private readonly EffectParameter _rockMapParameter;
	private readonly EffectParameter _snowMapParameter;
	private readonly EffectParameter _sandMapParameter;

	private Vector3 _sunDirection = Vector3.Normalize(new Vector3(-0.35f, 0.85f, -0.4f));
	private Vector3 _sunColor = new(0.95f, 0.9f, 0.8f);
	private Vector3 _ambientColor = new(0.3f, 0.35f, 0.44f);
	private float _detailTiling = DefaultDetailTiling;
	private Vector4 _tint = Vector4.Zero;
	private Texture2D? _splatTexture;
	private Vector4 _splatParams;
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

	public Vector3 AmbientColor
	{
		get => _ambientColor;
		set
		{
			_ambientColor = value;
			_parametersDirty = true;
		}
	}

	public float DetailTiling
	{
		get => _detailTiling;
		set
		{
			_detailTiling = value;
			_parametersDirty = true;
		}
	}

	// Debug color tint (rgb = tint color, a = blend strength; zero disables tinting).
	public Vector4 Tint
	{
		get => _tint;
		set
		{
			if (_tint == value)
				return;

			_tint = value;
			_parametersDirty = true;
		}
	}

	public TerrainEffect()
		: base(CompiledEffectLoader.LoadBytes("Terrain"))
	{
		_grassTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/terrain_grass.png");
		_rockTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/terrain_rock.png");
		_snowTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/terrain_snow.png");
		_sandTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/terrain_sand.png");

		_viewProjectionParameter = GetParameter("cViewProjection");
		_sunDirectionParameter = GetParameter("cSunDirection");
		_sunColorParameter = GetParameter("cSunColor");
		_ambientColorParameter = GetParameter("cAmbientColor");
		_splatParamsParameter = GetParameter("cSplatParams");
		_detailTilingParameter = GetParameter("cDetailTiling");
		_tintParameter = GetParameter("cTint");
		_splatMapParameter = GetParameter("SplatMap");
		_grassMapParameter = GetParameter("GrassMap");
		_rockMapParameter = GetParameter("RockMap");
		_snowMapParameter = GetParameter("SnowMap");
		_sandMapParameter = GetParameter("SandMap");
	}

	/// <summary>
	/// Binds the splat texture and world-to-local UV transform for the patch about to be drawn.
	/// </summary>
	public void SetSplat(Texture2D splatTexture, Vector4 splatParams)
	{
		if (splatTexture is null)
			throw new ArgumentNullException(nameof(splatTexture));
		if (ReferenceEquals(_splatTexture, splatTexture) && _splatParams == splatParams)
			return;

		_splatTexture = splatTexture;
		_splatParams = splatParams;
		_parametersDirty = true;
	}

	protected override void UpdateMatrixParameters()
	{
		_viewProjectionParameter.SetValue(Camera.ViewProjection);
	}

	protected override void OnApply()
	{
		if (_parametersDirty)
		{
			UpdateTerrainParameters();
			_parametersDirty = false;
		}

		base.OnApply();
	}

	private void UpdateTerrainParameters()
	{
		_sunDirectionParameter.SetValue(_sunDirection);
		_sunColorParameter.SetValue(_sunColor);
		_ambientColorParameter.SetValue(_ambientColor);
		_splatParamsParameter.SetValue(_splatParams);
		_detailTilingParameter.SetValue(new Vector2(_detailTiling, _detailTiling));
		_tintParameter.SetValue(_tint);
		if (_splatTexture is not null)
			_splatMapParameter.SetValue(_splatTexture);
		_grassMapParameter.SetValue(_grassTexture);
		_rockMapParameter.SetValue(_rockTexture);
		_snowMapParameter.SetValue(_snowTexture);
		_sandMapParameter.SetValue(_sandTexture);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && !_texturesDisposed)
		{
			_texturesDisposed = true;
			_grassTexture.Dispose();
			_rockTexture.Dispose();
			_snowTexture.Dispose();
			_sandTexture.Dispose();
		}

		base.Dispose(disposing);
	}
}
