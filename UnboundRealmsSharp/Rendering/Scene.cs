using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Rendering.Depth;
using UnboundRealmsSharp.Rendering.Landscape;
using UnboundRealmsSharp.Rendering.Sky;
using UnboundRealmsSharp.Rendering.Water;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// High-level scene renderer. Draws the procedural sky first, then each terrain patch's
/// camera-selected LOD mesh part, then each water body surface through
/// <see cref="Renderer.DrawMeshPart"/> (which handles frustum culling and device state). Sky,
/// terrain, and water share one sun direction/color. Patch LOD arrays and the per-body water
/// meshes are generated here on startup. Additional visual objects will be drawn from this class
/// as the scene grows.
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
	private readonly WaterSurface[] _waterSurfaces;
	private readonly WaterEffect _waterEffect;
	private readonly SceneDepthBuffer _sceneDepth;
	private readonly DepthViewEffect _depthViewEffect;
	private readonly BlitEffect _blitEffect;
	private RenderTarget2D? _screenTarget;
	private RenderTarget2D? _screenMap;

	public Terrain Terrain => _terrain;
	public SkyEffect Sky => _skyEffect;
	public IReadOnlyList<WaterSurface> WaterSurfaces => _waterSurfaces;
	public SceneDepthBuffer SceneDepth => _sceneDepth;

	// Shared sun properties: setting them keeps sky, terrain, and water lighting in sync.
	public Vector3 SunDirection
	{
		get => _skyEffect.SunDirection;
		set
		{
			_skyEffect.SunDirection = value;
			_effect.SunDirection = value;
			_waterEffect.SunDirection = value;
		}
	}

	public Vector3 SunColor
	{
		get => _skyEffect.SunColor;
		set
		{
			_skyEffect.SunColor = value;
			_effect.SunColor = value;
			_waterEffect.SunColor = value;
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
		_waterEffect = new WaterEffect
		{
			SunDirection = _skyEffect.SunDirection,
			SunColor = _skyEffect.SunColor,
			SkyHorizonColor = _skyEffect.HorizonColor,
			SkyZenithColor = _skyEffect.ZenithColor
		};

		var map = terrain.Map;
		var bodies = map.WaterBodies;
		var surfaces = new List<WaterSurface>(bodies.Count);
		for (var i = 0; i < bodies.Count; i++)
		{
			var body = bodies[i];
			if (body.Kind is WaterBodyKind.River or WaterBodyKind.Waterfall or WaterBodyKind.Ice)
				continue;

			surfaces.Add(new WaterSurface(
				map,
				body,
				WaterBodySettings.CreateDefault(map, body)));
		}
		_waterSurfaces = surfaces.ToArray();

		_sceneDepth = new SceneDepthBuffer();
		_depthViewEffect = new DepthViewEffect();
		_blitEffect = new BlitEffect();
		_terrain.GenerateLods();
		for (var i = 0; i < _waterSurfaces.Length; i++)
			_waterSurfaces[i].GenerateMesh();
	}

	public void Draw(Camera camera, float elapsedSeconds = 0f)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));

		// Capturing the terrain depth into a screen-sized buffer lets the water shader compute
		// along-view water depth for smooth shoreline transitions (and can serve other passes later).
		var device = UR.GraphicsDevice;
		var width = device.Viewport.Width;
		var height = device.Viewport.Height;
		_sceneDepth.EnsureSize(width, height);
		_renderer.BeginRenderTargetPass(_sceneDepth.Target);
		var patches = _terrain.Patches;
		for (var i = 0; i < patches.Count; i++)
		{
			var patch = patches[i];
			var part = patch.GetMeshPart(patch.SelectLod(camera));
			_renderer.DrawMeshPart(part, Matrix.Identity, _sceneDepth.Effect);
		}
		_renderer.EndRenderTargetPass();

		if (DebugSettings.RenderType == DebugRenderType.DepthBuffer)
		{
			_depthViewEffect.SetDepth(_sceneDepth.Target);
			_renderer.DrawFullScreen(_depthViewEffect);
			return;
		}

		EnsureScreenTargets(width, height);

		// Opaque pass into an off-screen color target so the water shader can sample the scene
		// beneath it for refraction. The target preserves its color and depth for the water pass.
		_renderer.BeginRenderTargetPass(_screenTarget!, clear: true, auxiliary: false);

		// Sky fills the whole viewport behind everything else.
		_renderer.DrawFullScreen(_skyEffect);

		// Indexed loop over the list-backed patches avoids enumerator allocation each frame.
		var showLods = DebugSettings.ShowTerrainLods;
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
		_renderer.EndRenderTargetPass();

		if (DebugSettings.RenderType == DebugRenderType.ScreenBuffer)
		{
			// Show the off-screen opaque scene buffer (sky + terrain, before the water pass).
			_blitEffect.SetSource(_screenTarget!);
			_renderer.DrawFullScreen(_blitEffect);
			return;
		}

		// Copy the opaque color buffer into a separate screen map: water samples it for refraction
		// while drawing into the preserved screen target, avoiding a render-target feedback loop.
		_blitEffect.SetSource(_screenTarget!);
		_renderer.BeginRenderTargetPass(_screenMap!);
		_renderer.DrawFullScreen(_blitEffect);
		_renderer.EndRenderTargetPass();

		// Water pass over the preserved opaque color + depth buffer.
		_waterEffect.SetSceneDepth(_sceneDepth.Target);
		_waterEffect.SetScreenMap(_screenMap!);
		_waterEffect.Time = elapsedSeconds;
		_renderer.BeginRenderTargetPass(_screenTarget!, clear: false, auxiliary: false);
		for (var i = 0; i < _waterSurfaces.Length; i++)
		{
			var surface = _waterSurfaces[i];
			_waterEffect.ApplySettings(surface.Settings);
			_renderer.DrawMeshPart(surface.MeshPart, Matrix.Identity, _waterEffect);
		}
		_renderer.EndRenderTargetPass();

		// Present the composed screen buffer to the backbuffer.
		_blitEffect.SetSource(_screenTarget!);
		_renderer.DrawFullScreen(_blitEffect);
	}

	private void EnsureScreenTargets(int width, int height)
	{
		if (width <= 0 || height <= 0)
			throw new ArgumentOutOfRangeException(nameof(width), width, "Target size must be positive.");
		if (_screenTarget is not null && _screenTarget.Width == width && _screenTarget.Height == height)
			return;

		_screenTarget?.Dispose();
		_screenMap?.Dispose();

		var device = UR.GraphicsDevice;
		// PreserveContents keeps the opaque color and depth available when the water pass binds
		// the screen target again after the refraction copy.
		_screenTarget = new RenderTarget2D(
			device,
			width,
			height,
			false,
			SurfaceFormat.Color,
			DepthFormat.Depth24,
			0,
			RenderTargetUsage.PreserveContents);
		_screenMap = new RenderTarget2D(
			device,
			width,
			height,
			false,
			SurfaceFormat.Color,
			DepthFormat.None);
	}

	public void Dispose()
	{
		_terrain.Dispose();
		_effect.Dispose();
		_skyEffect.Dispose();
		for (var i = 0; i < _waterSurfaces.Length; i++)
			_waterSurfaces[i].Dispose();
		_waterEffect.Dispose();
		_sceneDepth.Dispose();
		_depthViewEffect.Dispose();
		_blitEffect.Dispose();
		_screenTarget?.Dispose();
		_screenMap?.Dispose();
	}
}
