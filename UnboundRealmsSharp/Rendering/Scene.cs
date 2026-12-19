using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering.Landscape;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// High-level scene renderer. Currently renders the terrain: owns the terrain effect and submits
/// each patch's camera-selected LOD mesh part through <see cref="Renderer.DrawMeshPart"/> (which
/// handles frustum culling and device state). Patch LOD arrays are generated here on startup.
/// Additional visual objects will be drawn from this class as the scene grows.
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

	public Terrain Terrain => _terrain;

	public Scene(Renderer renderer, WorldMap map)
		: this(renderer, new Terrain(map))
	{
	}

	public Scene(Renderer renderer, Terrain terrain)
	{
		_renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
		_terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));

		_effect = new TerrainEffect(terrain.Map);
		_terrain.GenerateLods();
	}

	public void Draw(Camera camera)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));

		// Indexed loop over the list-backed patches avoids enumerator allocation each frame.
		var showLods = DebugSettings.ShowTerrainLods;
		var patches = _terrain.Patches;
		for (var i = 0; i < patches.Count; i++)
		{
			var patch = patches[i];
			var level = patch.SelectLod(camera);
			var part = patch.GetMeshPart(level);
			_effect.Tint = showLods ? LodTints[level % LodTints.Length] : Vector4.Zero;
			_renderer.DrawMeshPart(part, Matrix.Identity, _effect);
		}
	}

	public void Dispose()
	{
		_terrain.Dispose();
		_effect.Dispose();
	}
}
