using Microsoft.Xna.Framework.Graphics;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// Immutable CPU mesh for one terrain patch at one LOD level. The vertex grid already includes
/// the skirt ring (when <see cref="HasSkirt"/> is true), so the triangle list covers both the
/// terrain surface and its vertical skirts.
/// </summary>
public sealed class TerrainMesh
{
	public TerrainPatch Patch { get; }
	public int Level { get; }
	public int Step { get; }

	// Vertex grid dimensions, including the two skirt rows/columns when hasSkirt is true.
	public int Columns { get; }
	public int Rows { get; }
	public bool HasSkirt { get; }
	public int VertexCount => Vertices.Length;
	public int IndexCount => Indices.Length;
	public int TriangleCount => Indices.Length / 3;

	public VertexPositionNormalTexture[] Vertices { get; }
	public int[] Indices { get; }

	public TerrainMesh(
		TerrainPatch patch,
		int level,
		int step,
		int columns,
		int rows,
		bool hasSkirt,
		VertexPositionNormalTexture[] vertices,
		int[] indices)
	{
		if (patch is null)
			throw new ArgumentNullException(nameof(patch));
		if (vertices is null)
			throw new ArgumentNullException(nameof(vertices));
		if (indices is null)
			throw new ArgumentNullException(nameof(indices));
		if (level < 0)
			throw new ArgumentOutOfRangeException(nameof(level), level, "Level must be non-negative.");
		if (step < 1)
			throw new ArgumentOutOfRangeException(nameof(step), step, "Step must be at least 1.");
		if (columns < 2)
			throw new ArgumentOutOfRangeException(nameof(columns), columns, "Columns must be at least 2.");
		if (rows < 2)
			throw new ArgumentOutOfRangeException(nameof(rows), rows, "Rows must be at least 2.");

		var expectedVertexCount = columns * rows;
		if (vertices.Length != expectedVertexCount)
			throw new ArgumentException("Vertex count must equal Columns * Rows.", nameof(vertices));

		// Triangle list: two triangles (six indices) per grid quad.
		var expectedIndexCount = (columns - 1) * (rows - 1) * 6;
		if (indices.Length != expectedIndexCount)
			throw new ArgumentException("Index count does not match the terrain triangle-list topology.", nameof(indices));

		foreach (var index in indices)
		{
			if (index < 0 || index >= vertices.Length)
				throw new ArgumentException("Index refers to a vertex outside the vertex array.", nameof(indices));
		}

		Patch = patch;
		Level = level;
		Step = step;
		Columns = columns;
		Rows = rows;
		HasSkirt = hasSkirt;
		Vertices = vertices;
		Indices = indices;
	}
}
