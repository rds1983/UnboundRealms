using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering.Landscape;
using UnboundRealmsSharp.Rendering.Sky;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// High-level scene renderer. Draws the procedural sky first, then submits each terrain patch's
/// camera-selected LOD mesh part through <see cref="Renderer.DrawMeshPart"/> (which handles
/// frustum culling and device state). The sky and terrain share one sun direction/color so
/// lighting matches the visible sun. Patch LOD arrays are generated here on startup. Additional
/// visual objects will be drawn from this class as the scene grows.
/// </summary>
public sealed class Scene : IDisposable
{
	// Debug tints cycled by terrain LOD level (rgb = color, a = blend strength).
	private static readonly Vector4[] LodTints =
	[
		new(0.25f, 1.0f, 0.35f, 0.55f), // LOD 0: green
		new(1.0f, 0.9f, 0.2f, 0.55f),   // LOD 1: yellow
		new(1.0f, 0.4f, 0.15f, 0.55f),  // LOD 2: orange
		new(0.9f, 0.25f, 1.0f, 0.55f),  // LOD 3: magenta
		new(0.25f, 0.8f, 1.0f, 0.55f)   // LOD 4+: cyan
	];

	private readonly Renderer _renderer;
	private readonly Terrain _terrain;
	private readonly TerrainEffect _effect;
	private readonly SkyEffect _skyEffect;

	public Terrain Terrain => _terrain;
	public SkyEffect Sky => _skyEffect;

	// Shared sun properties: setting them keeps the sky and terrain lighting in sync.
	public Vector3 SunDirection
	{
		get => _skyEffect.SunDirection;
		set
		{
			_skyEffect.SunDirection = value;
			_effect.SunDirection = value;
		}
	}

	public Vector3 SunColor
	{
		get => _skyEffect.SunColor;
		set
		{
			_skyEffect.SunColor = value;
			_effect.SunColor = value;
		}
	}

	public Vector3 AmbientColor
	{
		get => _effect.AmbientColor;
		set => _effect.AmbientColor = value;
	}

	public Scene(Renderer renderer, WorldMap map)
		: this(renderer, new Terrain(map))
	{
	}

	public Scene(Renderer renderer, Terrain terrain)
	{
		_renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
		_terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));

		_skyEffect = new SkyEffect();
		_effect = new TerrainEffect
		{
			SunDirection = _skyEffect.SunDirection,
			SunColor = _skyEffect.SunColor
		};
		_terrain.GenerateLods();
	}

	public void Draw(Camera camera)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));

		// Sky fills the whole viewport behind everything else.
		_renderer.DrawFullScreen(_skyEffect);

		// Indexed loop over the list-backed patches avoids enumerator allocation each frame.
		var showLods = DebugSettings.ShowTerrainLods;
		var patches = _terrain.Patches;
		for (var i = 0; i < patches.Count; i++)
		{
			var patch = patches[i];
			var level = patch.SelectLod(camera);
			var part = patch.GetMeshPart(level);
			var splatTexture = patch.SplatTexture;
			if (splatTexture is not null)
				_effect.SetSplat(splatTexture, patch.SplatParams);
			_effect.Tint = showLods ? LodTints[level % LodTints.Length] : Vector4.Zero;
			_renderer.DrawMeshPart(part, Matrix.Identity, _effect);
		}
	}

	public void Dispose()
	{
		_terrain.Dispose();
		_effect.Dispose();
		_skyEffect.Dispose();
	}
}
