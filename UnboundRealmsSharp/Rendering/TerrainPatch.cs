using Microsoft.Xna.Framework;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// One square patch of the terrain. Patches tile the heightfield on shared sample indices,
/// so neighbouring patches of different LOD always meet at identical X/Z coordinates and
/// only need skirts to cover the vertical gaps between their different edge tessellations.
/// </summary>
public sealed class TerrainPatch
{
	// GPlayEngine's LOD metric: a patch should be coarse enough that its projected screen
	// area stays around 10% of the viewport (error = targetArea / projectedArea).
	private const float ScreenAreaFractionThreshold = 0.1f;

	public int Index { get; }
	public int Row { get; }
	public int Column { get; }

	// Inclusive heightfield sample bounds owned by this patch.
	public int SampleX1 { get; }
	public int SampleZ1 { get; }
	public int SampleX2 { get; }
	public int SampleZ2 { get; }

	// World-space bounds of the base-LOD surface, excluding skirt vertices.
	public BoundingBox Bounds { get; }

	internal TerrainPatch(int index, int row, int column, WorldMap map, int x1, int z1, int x2, int z2)
	{
		Index = index;
		Row = row;
		Column = column;
		SampleX1 = x1;
		SampleZ1 = z1;
		SampleX2 = x2;
		SampleZ2 = z2;

		// Compute the patch AABB from the height samples so culling/LOD use the real surface
		// extent and never include the vertical skirt.
		var spacing = map.SpacingMeters;
		var elevation = map.Parameters.Elevation;
		var minY = float.PositiveInfinity;
		var maxY = float.NegativeInfinity;
		for (var z = z1; z <= z2; z++)
		{
			for (var x = x1; x <= x2; x++)
			{
				var height = map[x, z].Height * elevation;
				minY = MathF.Min(minY, height);
				maxY = MathF.Max(maxY, height);
			}
		}

		Bounds = new BoundingBox(
			new Vector3(x1 * spacing, minY, z1 * spacing),
			new Vector3(x2 * spacing, maxY, z2 * spacing));
	}

	/// <summary>Selects the LOD level for this patch from a camera's view-projection matrix.</summary>
	public int SelectLod(Camera camera, int detailLevels)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));

		return SelectLod(Bounds, camera.ViewProjection, detailLevels);
	}

	/// <summary>
	/// Projects the eight corners of the patch bounds into normalized device coordinates and
	/// picks an LOD from the projected screen area (adapted from GPlayEngine's TerrainPatch::computeLOD).
	/// </summary>
	public static int SelectLod(BoundingBox bounds, Matrix viewProjection, int detailLevels)
	{
		if (detailLevels < 1)
			throw new ArgumentOutOfRangeException(nameof(detailLevels), detailLevels, "Detail levels must be at least 1.");
		if (detailLevels == 1)
			return 0;

		var minX = float.PositiveInfinity;
		var minY = float.PositiveInfinity;
		var maxX = float.NegativeInfinity;
		var maxY = float.NegativeInfinity;

		foreach (var corner in bounds.GetCorners())
		{
			var clip = Vector4.Transform(new Vector4(corner, 1f), viewProjection);

			// A corner behind the camera makes the projected area meaningless; the patch is
			// either right next to or behind the viewer, so use full detail.
			if (clip.W <= 0f)
				return 0;

			var x = clip.X / clip.W;
			var y = clip.Y / clip.W;
			minX = MathF.Min(minX, x);
			minY = MathF.Min(minY, y);
			maxX = MathF.Max(maxX, x);
			maxY = MathF.Max(maxY, y);
		}

		// NDC spans [-1, 1] on each axis, so dx * dy / 4 is the fraction of the viewport covered.
		var areaFraction = (maxX - minX) * (maxY - minY) * 0.25f;
		if (float.IsNaN(areaFraction) || areaFraction <= 0f)
			return detailLevels - 1;

		// error = targetScreenArea / projectedArea = 0.1 / areaFraction; truncate like GPlayEngine.
		var error = ScreenAreaFractionThreshold / areaFraction;
		if (error >= detailLevels - 1)
			return detailLevels - 1;

		return Math.Max(0, (int)error);
	}
}
