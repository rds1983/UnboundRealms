using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// Builds terrain patch meshes. The layout and LOD/skirt scheme are adapted from GPlayEngine's
/// Terrain/TerrainPatch implementation, with one deliberate change: meshes are emitted as
/// indexed triangle lists instead of degenerate-stitched triangle strips.
/// </summary>
public sealed class TerrainMeshGenerator
{
	public const int DefaultPatchSize = 32;
	public const int DefaultDetailLevels = 3;
	public const float DefaultSkirtScale = 0.1f;

	public int PatchSize { get; }
	public int DetailLevels { get; }

	// Skirt depth as a fraction of the terrain's elevation range (GPlayEngine's skirtScale).
	public float SkirtScale { get; }
	public int MaxStep => 1 << (DetailLevels - 1);

	public TerrainMeshGenerator(
		int patchSize = DefaultPatchSize,
		int detailLevels = DefaultDetailLevels,
		float skirtScale = DefaultSkirtScale)
	{
		if (patchSize < 1)
			throw new ArgumentOutOfRangeException(nameof(patchSize), patchSize, "Patch size must be at least 1.");
		if (detailLevels < 1 || detailLevels > 16)
			throw new ArgumentOutOfRangeException(nameof(detailLevels), detailLevels, "Detail levels must be in the range 1..16.");
		if (!float.IsFinite(skirtScale) || skirtScale < 0f)
			throw new ArgumentOutOfRangeException(nameof(skirtScale), skirtScale, "Skirt scale must be a finite, non-negative number.");

		PatchSize = patchSize;
		DetailLevels = detailLevels;
		SkirtScale = skirtScale;
	}

	public TerrainMesh Generate(WorldMap map, TerrainPatch patch, int level)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));
		if (patch is null)
			throw new ArgumentNullException(nameof(patch));
		if (level < 0 || level >= DetailLevels)
			throw new ArgumentOutOfRangeException(nameof(level), level, "Invalid terrain LOD level.");

		var step = 1 << level;
		var x1 = patch.SampleX1;
		var z1 = patch.SampleZ1;
		var x2 = patch.SampleX2;
		var z2 = patch.SampleZ2;
		var hasSkirt = SkirtScale > 0f;

		// Base vertex grid walks the patch in 'step'-sized samples but always ends on x2/z2.
		var baseColumns = CeilDivide(x2 - x1, step) + 1;
		var baseRows = CeilDivide(z2 - z1, step) + 1;

		// Skirt ring adds one duplicated row/column on each side, giving corners for free.
		var columns = baseColumns + (hasSkirt ? 2 : 0);
		var rows = baseRows + (hasSkirt ? 2 : 0);

		var spacing = map.SpacingMeters;
		var elevation = map.Parameters.Elevation;
		var skirtDepth = SkirtScale * elevation;
		var chunkSizeMeters = WorldParameters.ChunkSizeMeters;

		// Emit row-major vertices. For every z the loop walks x1 -> x2 emitting a lowered
		// skirt copy before x1 and after x2 when skirts are enabled; the same duplicated
		// first/last iteration happens along z. Vertices flagged xSkirt or zSkirt sit at the
		// same X/Z and UV as their surface neighbour but drop Y by skirtDepth, forming the
		// vertical curtain that fills cracks between patches of different LOD.
		var vertices = new VertexPositionNormalTexture[columns * rows];
		var vertexIndex = 0;
		var z = z1;
		var zSkirt = hasSkirt;
		while (true)
		{
			var x = x1;
			var xSkirt = hasSkirt;
			while (true)
			{
				var worldX = x * spacing;
				var worldZ = z * spacing;
				var worldY = map[x, z].Height * elevation;
				if (xSkirt || zSkirt)
					worldY -= skirtDepth;

				vertices[vertexIndex++] = new VertexPositionNormalTexture(
					new Vector3(worldX, worldY, worldZ),
					ComputeNormal(map, x, z, elevation, spacing),
					new Vector2(worldX / chunkSizeMeters, worldZ / chunkSizeMeters));

				// Advance along X: emit the trailing skirt duplicate at x2, then stop;
				// otherwise emit the leading skirt duplicate at x1 before stepping.
				if (x == x2)
				{
					if (!hasSkirt || xSkirt)
						break;
					xSkirt = true;
				}
				else if (xSkirt)
				{
					xSkirt = false;
				}
				else
				{
					x = Math.Min(x + step, x2);
				}
			}

			// Advance along Z the same way (leading skirt row, stepped rows, trailing skirt row).
			if (z == z2)
			{
				if (!hasSkirt || zSkirt)
					break;
				zSkirt = true;
			}
			else if (zSkirt)
			{
				zSkirt = false;
			}
			else
			{
				z = Math.Min(z + step, z2);
			}
		}

		var indices = BuildTriangleListIndices(columns, rows);
		return new TerrainMesh(patch, level, step, columns, rows, hasSkirt, vertices, indices);
	}

	/// <summary>
	/// Heightfield gradient normal from the full-resolution map (clamped at map borders).
	/// Computing it from fixed neighbours instead of the LOD step keeps lighting continuous
	/// across patch and LOD boundaries.
	/// </summary>
	private static Vector3 ComputeNormal(WorldMap map, int sampleX, int sampleZ, float elevation, float spacing)
	{
		var leftX = Math.Max(0, sampleX - 1);
		var rightX = Math.Min(map.Width - 1, sampleX + 1);
		var upZ = Math.Max(0, sampleZ - 1);
		var downZ = Math.Min(map.Height - 1, sampleZ + 1);

		var dx = (map[rightX, sampleZ].Height - map[leftX, sampleZ].Height) * elevation /
			((rightX - leftX) * spacing);
		var dz = (map[sampleX, downZ].Height - map[sampleX, upZ].Height) * elevation /
			((downZ - upZ) * spacing);
		return Vector3.Normalize(new Vector3(-dx, 1f, -dz));
	}

	/// <summary>
	/// Emits two triangles per grid quad in the winding order expected by MonoGame's
	/// CullCounterClockwise rasterizer (cross product points down/away for front faces).
	/// The vertex grid includes the skirt ring, so the same loop also covers all skirt quads.
	/// </summary>
	private static int[] BuildTriangleListIndices(int columns, int rows)
	{
		var indices = new int[(columns - 1) * (rows - 1) * 6];
		var index = 0;

		for (var row = 0; row < rows - 1; row++)
		{
			for (var column = 0; column < columns - 1; column++)
			{
				var topLeft = row * columns + column;
				var topRight = topLeft + 1;
				var bottomLeft = (row + 1) * columns + column;
				var bottomRight = bottomLeft + 1;

				indices[index++] = topLeft;
				indices[index++] = topRight;
				indices[index++] = bottomRight;

				indices[index++] = topLeft;
				indices[index++] = bottomRight;
				indices[index++] = bottomLeft;
			}
		}

		return indices;
	}

	private static int CeilDivide(int value, int divisor) =>
		value / divisor + (value % divisor == 0 ? 0 : 1);
}
