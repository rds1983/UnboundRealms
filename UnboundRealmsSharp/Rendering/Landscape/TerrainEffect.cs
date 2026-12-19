using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Utility;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Landscape;

public sealed class TerrainEffect : BaseEffect
{
	private const float DefaultDetailTiling = 8f;

	private readonly WorldMap _map;
	private readonly Texture2D _splatTexture;
	private readonly Texture2D _grassTexture;
	private readonly Texture2D _rockTexture;
	private readonly Texture2D _snowTexture;
	private readonly Texture2D _sandTexture;

	private Vector3 _sunDirection = Vector3.Normalize(new Vector3(-0.35f, 0.85f, -0.4f));
	private Vector3 _sunColor = new(0.95f, 0.9f, 0.8f);
	private Vector3 _ambientColor = new(0.3f, 0.35f, 0.44f);
	private float _detailTiling = DefaultDetailTiling;
	private Vector4 _tint = Vector4.Zero;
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

	public TerrainEffect(WorldMap map)
		: base(CompiledEffectLoader.LoadBytes("Terrain"))
	{
		_map = map ?? throw new ArgumentNullException(nameof(map));

		var device = UR.GraphicsDevice;
		var splatColors = TerrainSplatMapBuilder.BuildColors(map);
		_splatTexture = new Texture2D(device, map.Width, map.Height, false, SurfaceFormat.Color);
		_splatTexture.SetData(splatColors);

		_grassTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/terrain_grass.png");
		_rockTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/terrain_rock.png");
		_snowTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/terrain_snow.png");
		_sandTexture = TextureAssetLoader.LoadFromFile("Assets/Textures/terrain_sand.png");
	}

	protected override void UpdateMatrixParameters()
	{
		GetParameter("cViewProjection").SetValue(ViewProjection);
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
		GetParameter("cSunDirection").SetValue(_sunDirection);
		GetParameter("cSunColor").SetValue(_sunColor);
		GetParameter("cAmbientColor").SetValue(_ambientColor);
		GetParameter("cSplatParams").SetValue(new Vector4(
			1f / (_map.Width * _map.SpacingMeters),
			1f / (_map.Height * _map.SpacingMeters),
			0.5f / _map.Width,
			0.5f / _map.Height));
		GetParameter("cDetailTiling").SetValue(new Vector2(_detailTiling, _detailTiling));
		GetParameter("cTint").SetValue(_tint);
		GetParameter("SplatMap").SetValue(_splatTexture);
		GetParameter("GrassMap").SetValue(_grassTexture);
		GetParameter("RockMap").SetValue(_rockTexture);
		GetParameter("SnowMap").SetValue(_snowTexture);
		GetParameter("SandMap").SetValue(_sandTexture);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && !_texturesDisposed)
		{
			_texturesDisposed = true;
			_splatTexture.Dispose();
			_grassTexture.Dispose();
			_rockTexture.Dispose();
			_snowTexture.Dispose();
			_sandTexture.Dispose();
		}

		base.Dispose(disposing);
	}
}
