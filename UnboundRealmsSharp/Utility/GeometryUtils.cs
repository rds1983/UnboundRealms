using Microsoft.Xna.Framework;

namespace UnboundRealmsSharp.Utility;

/// <summary>
/// Allocation-free geometry helpers.
/// </summary>
public static class GeometryUtils
{
	private static readonly Vector3[] BoundingBoxCorners = new Vector3[8];

	/// <summary>
	/// Transforms the eight corners of <paramref name="bounds"/> by <paramref name="matrix"/>
	/// including the perspective divide (so a view-projection matrix yields normalized device
	/// coordinates) and returns the bounding box enclosing the projected corners. If any corner
	/// is behind the camera (w &lt;= 0), an infinite box is returned. The shared corner buffer
	/// is reused between calls.
	/// </summary>
	public static BoundingBox Transform(this BoundingBox bounds, Matrix matrix)
	{
		bounds.GetCorners(BoundingBoxCorners);
		var min = new Vector3(float.PositiveInfinity);
		var max = new Vector3(float.NegativeInfinity);

		foreach (var corner in BoundingBoxCorners)
		{
			var clip = Vector4.Transform(new Vector4(corner, 1f), matrix);
			if (clip.W <= 0f)
				return new BoundingBox(new Vector3(float.NegativeInfinity), new Vector3(float.PositiveInfinity));

			var projected = new Vector3(clip.X / clip.W, clip.Y / clip.W, clip.Z / clip.W);
			min = Vector3.Min(min, projected);
			max = Vector3.Max(max, projected);
		}

		return new BoundingBox(min, max);
	}
}
