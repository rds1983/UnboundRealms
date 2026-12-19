using Microsoft.Xna.Framework;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// Terrain geometry model adapted from GPlayEngine's Terrain class: partitions the world
/// heightfield into a uniform grid of square patches, exposes per-patch settings, and provides
/// bilinear world-space height sampling.
/// </summary>
public sealed class Terrain
{
	private readonly TerrainPatch[] _patches;

	public WorldMap Map { get; }
	public TerrainMeshGenerator MeshGenerator { get; }
	public IReadOnlyList<TerrainPatch> Patches => _patches;
	public BoundingBox Bounds { get; }
	public int DetailLevels => MeshGenerator.DetailLevels;

	public Terrain(
		WorldMap map,
		int patchSize = TerrainMeshGenerator.DefaultPatchSize,
		int detailLevels = TerrainMeshGenerator.DefaultDetailLevels,
		float skirtScale = TerrainMeshGenerator.DefaultSkirtScale)
	{
		Map = map ?? throw new ArgumentNullException(nameof(map));
		MeshGenerator = new TerrainMeshGenerator(patchSize, detailLevels, skirtScale);

		// Cut the heightfield into square patches on shared sample indices. Neighbours share
		// the same edge samples (x2/z2 of one patch equals x1/z1 of the next), which is what
		// keeps the different LOD meshes laterally aligned.
		var patches = new List<TerrainPatch>();
		var row = 0;
		for (var z = 0; z < map.Height - 1; z += patchSize, row++)
		{
			var z1 = z;
			var z2 = Math.Min(z1 + patchSize, map.Height - 1);
			var column = 0;
			for (var x = 0; x < map.Width - 1; x += patchSize, column++)
			{
				var x1 = x;
				var x2 = Math.Min(x1 + patchSize, map.Width - 1);
				patches.Add(new TerrainPatch(patches.Count, row, column, map, x1, z1, x2, z2));
			}
		}

		_patches = patches.ToArray();

		// Merge patch AABBs into the whole-terrain bounds.
		var min = new Vector3(float.PositiveInfinity);
		var max = new Vector3(float.NegativeInfinity);
		foreach (var patch in _patches)
		{
			min = Vector3.Min(min, patch.Bounds.Min);
			max = Vector3.Max(max, patch.Bounds.Max);
		}

		Bounds = new BoundingBox(min, max);
	}

	public TerrainMesh GenerateMesh(TerrainPatch patch, int level) => MeshGenerator.Generate(Map, patch, level);

	/// <summary>
	/// Bilinearly samples the terrain surface at a world-space X/Z position, clamped to the
	/// map bounds (adapted from GPlayEngine's Terrain::getHeight / HeightField::getHeight).
	/// </summary>
	public float GetHeight(float x, float z)
	{
		var spacing = Map.SpacingMeters;
		var column = Math.Clamp(x / spacing, 0f, Map.Width - 1);
		var row = Math.Clamp(z / spacing, 0f, Map.Height - 1);

		var x1 = (int)column;
		var z1 = (int)row;
		var x2 = Math.Min(x1 + 1, Map.Width - 1);
		var z2 = Math.Min(z1 + 1, Map.Height - 1);
		var fx = column - x1;
		var fz = row - z1;

		var h00 = Map[x1, z1].Height;
		var h10 = Map[x2, z1].Height;
		var h01 = Map[x1, z2].Height;
		var h11 = Map[x2, z2].Height;
		var top = h00 + (h10 - h00) * fx;
		var bottom = h01 + (h11 - h01) * fx;
		return (top + (bottom - top) * fz) * Map.Parameters.Elevation;
	}
}
