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
		var patches = _terrain.Patches;
		for (var i = 0; i < patches.Count; i++)
		{
			var part = patches[i].SelectMeshPart(camera);
			_renderer.DrawMeshPart(part, Matrix.Identity, _effect);
		}
	}

	public void Dispose()
	{
		_terrain.Dispose();
		_effect.Dispose();
	}
}
