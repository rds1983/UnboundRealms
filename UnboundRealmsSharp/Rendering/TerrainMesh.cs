using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

public sealed class TerrainMesh
{
	public WorldChunk Chunk { get; }
	public TerrainLod Lod { get; }
	public int Step { get; }
	public int[] SampleOffsetsX { get; }
	public int[] SampleOffsetsY { get; }
	public int Columns => SampleOffsetsX.Length;
	public int Rows => SampleOffsetsY.Length;
	public int VertexCount => Vertices.Length;
	public int IndexCount => Indices.Length;
	public int TriangleCount => Indices.Length / 3;

	public VertexPositionNormalTexture[] Vertices { get; }
	public ushort[] Indices { get; }

	public TerrainMesh(
		WorldChunk chunk,
		TerrainLod lod,
		int step,
		int[] sampleOffsetsX,
		int[] sampleOffsetsY,
		VertexPositionNormalTexture[] vertices,
		ushort[] indices)
	{
		if (chunk is null)
			throw new ArgumentNullException(nameof(chunk));
		if (sampleOffsetsX is null)
			throw new ArgumentNullException(nameof(sampleOffsetsX));
		if (sampleOffsetsY is null)
			throw new ArgumentNullException(nameof(sampleOffsetsY));
		if (vertices is null)
			throw new ArgumentNullException(nameof(vertices));
		if (indices is null)
			throw new ArgumentNullException(nameof(indices));
		if (step < 1)
			throw new ArgumentOutOfRangeException(nameof(step), step, "Step must be at least 1.");
		if (sampleOffsetsX.Length < 2)
			throw new ArgumentException("At least two sample offsets are required on the X axis.", nameof(sampleOffsetsX));
		if (sampleOffsetsY.Length < 2)
			throw new ArgumentException("At least two sample offsets are required on the Y axis.", nameof(sampleOffsetsY));

		var expectedVertexCount = sampleOffsetsX.Length * sampleOffsetsY.Length;
		if (vertices.Length != expectedVertexCount)
			throw new ArgumentException("Vertex count must equal Columns * Rows.", nameof(vertices));

		var expectedIndexCount = (sampleOffsetsX.Length - 1) * (sampleOffsetsY.Length - 1) * 6;
		if (indices.Length != expectedIndexCount)
			throw new ArgumentException("Index count must equal (Columns - 1) * (Rows - 1) * 6.", nameof(indices));

		foreach (var index in indices)
		{
			if (index >= vertices.Length)
				throw new ArgumentException("Index refers to a vertex outside the vertex array.", nameof(indices));
		}

		Chunk = chunk;
		Lod = lod;
		Step = step;
		SampleOffsetsX = sampleOffsetsX;
		SampleOffsetsY = sampleOffsetsY;
		Vertices = vertices;
		Indices = indices;
	}
}
