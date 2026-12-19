using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Landscape;

/// <summary>
/// Terrain geometry model adapted from GPlayEngine's Terrain class: partitions the world
/// heightfield into a uniform grid of square patches, exposes terrain-wide LOD/skirt settings,
/// and provides bilinear world-space height sampling. Patches own their GPU LOD levels; call
/// <see cref="GenerateLods"/> with a graphics device before drawing.
/// </summary>
public sealed class Terrain : IDisposable
{
	public const int DefaultPatchSize = 32;
	public const int DefaultDetailLevels = 3;
	public const float DefaultSkirtScale = 0.1f;

	private readonly TerrainPatch[] _patches;

	public WorldMap Map { get; }
	public IReadOnlyList<TerrainPatch> Patches => _patches;
	public BoundingBox Bounds { get; }
	public int DetailLevels { get; }
	public float SkirtScale { get; }

	public Terrain(
		WorldMap map,
		int patchSize = DefaultPatchSize,
		int detailLevels = DefaultDetailLevels,
		float skirtScale = DefaultSkirtScale)
	{
		Map = map ?? throw new ArgumentNullException(nameof(map));
		if (patchSize < 1)
			throw new ArgumentOutOfRangeException(nameof(patchSize), patchSize, "Patch size must be at least 1.");
		if (detailLevels < 1 || detailLevels > 16)
			throw new ArgumentOutOfRangeException(nameof(detailLevels), detailLevels, "Detail levels must be in the range 1..16.");
		if (!float.IsFinite(skirtScale) || skirtScale < 0f)
			throw new ArgumentOutOfRangeException(nameof(skirtScale), skirtScale, "Skirt scale must be a finite, non-negative number.");

		DetailLevels = detailLevels;
		SkirtScale = skirtScale;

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
				patches.Add(new TerrainPatch(patches.Count, row, column, map, x1, z1, x2, z2, detailLevels, skirtScale));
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

	/// <summary>Generates every patch's LOD mesh parts using <see cref="UR.GraphicsDevice"/>.</summary>
	public void GenerateLods()
	{
		foreach (var patch in _patches)
			patch.GenerateLods(Map);
	}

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

	public void Dispose()
	{
		foreach (var patch in _patches)
			patch.Dispose();
	}
}
