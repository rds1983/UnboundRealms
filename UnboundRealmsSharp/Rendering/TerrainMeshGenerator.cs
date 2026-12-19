using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

public sealed class TerrainMeshGenerator
{
	public const int MaxLod = 3;
	public const float Lod1DistanceMeters = 96f;
	public const float Lod2DistanceMeters = 192f;
	public const float Lod3DistanceMeters = 384f;
	public const float SkirtDepthMeters = 16f;

	public static readonly int[] LodSteps = [1, 2, 4, 8];

	public TerrainMesh Generate(WorldMap map, WorldChunk chunk, TerrainLod lod = TerrainLod.L0)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));
		if (chunk is null)
			throw new ArgumentNullException(nameof(chunk));
		if (!ReferenceEquals(chunk.World, map))
			throw new ArgumentException("Chunk must belong to the specified map.", nameof(chunk));

		var lodIndex = (int)lod;
		if (lodIndex < 0 || lodIndex >= LodSteps.Length)
			throw new ArgumentOutOfRangeException(nameof(lod), lod, "Invalid terrain LOD.");

		var step = LodSteps[lodIndex];
		var offsetsX = BuildOffsets(chunk.Width - 1, step);
		var offsetsY = BuildOffsets(chunk.Height - 1, step);
		var columns = offsetsX.Length;
		var rows = offsetsY.Length;
		var baseVertexCount = columns * rows;
		var skirtVertexCount = 2 * (columns + rows);
		var vertices = new VertexPositionNormalTexture[baseVertexCount + skirtVertexCount];

		var spacing = map.SpacingMeters;
		var elevation = map.Parameters.Elevation;
		var chunkSizeMeters = WorldParameters.ChunkSizeMeters;

		for (var row = 0; row < rows; row++)
		{
			var sampleY = chunk.OriginY + offsetsY[row];
			var worldZ = sampleY * spacing;

			for (var col = 0; col < columns; col++)
			{
				var sampleX = chunk.OriginX + offsetsX[col];
				var worldX = sampleX * spacing;
				var worldY = map[sampleX, sampleY].Height * elevation;

				var leftX = Math.Max(0, sampleX - 1);
				var rightX = Math.Min(map.Width - 1, sampleX + 1);
				var upY = Math.Max(0, sampleY - 1);
				var downY = Math.Min(map.Height - 1, sampleY + 1);

				var dx = (map[rightX, sampleY].Height - map[leftX, sampleY].Height) * elevation /
					((rightX - leftX) * spacing);
				var dz = (map[sampleX, downY].Height - map[sampleX, upY].Height) * elevation /
					((downY - upY) * spacing);
				var normal = Vector3.Normalize(new Vector3(-dx, 1f, -dz));
				var uv = new Vector2(worldX / chunkSizeMeters, worldZ / chunkSizeMeters);

				vertices[row * columns + col] = new VertexPositionNormalTexture(
					new Vector3(worldX, worldY, worldZ),
					normal,
					uv);
			}
		}

		var baseIndexCount = (columns - 1) * (rows - 1) * 6;
		var skirtQuadCount = 2 * (columns - 1) + 2 * (rows - 1);
		var indices = new int[baseIndexCount + skirtQuadCount * 6];
		var index = 0;

		for (var row = 0; row < rows - 1; row++)
		{
			for (var col = 0; col < columns - 1; col++)
			{
				var topLeft = row * columns + col;
				var topRight = topLeft + 1;
				var bottomLeft = (row + 1) * columns + col;
				var bottomRight = bottomLeft + 1;

				indices[index++] = topLeft;
				indices[index++] = topRight;
				indices[index++] = bottomRight;
				indices[index++] = topLeft;
				indices[index++] = bottomRight;
				indices[index++] = bottomLeft;
			}
		}

		var vertexCursor = baseVertexCount;
		var indexCursor = baseIndexCount;

		var topEdge = new int[columns];
		var bottomEdge = new int[columns];
		for (var col = 0; col < columns; col++)
		{
			topEdge[col] = col;
			bottomEdge[col] = (rows - 1) * columns + col;
		}

		var leftEdge = new int[rows];
		var rightEdge = new int[rows];
		for (var row = 0; row < rows; row++)
		{
			leftEdge[row] = row * columns;
			rightEdge[row] = row * columns + columns - 1;
		}

		AddSkirtEdge(vertices, ref vertexCursor, indices, ref indexCursor, topEdge, reverseWinding: true);
		AddSkirtEdge(vertices, ref vertexCursor, indices, ref indexCursor, bottomEdge, reverseWinding: false);
		AddSkirtEdge(vertices, ref vertexCursor, indices, ref indexCursor, leftEdge, reverseWinding: false);
		AddSkirtEdge(vertices, ref vertexCursor, indices, ref indexCursor, rightEdge, reverseWinding: true);

		return new TerrainMesh(chunk, lod, step, offsetsX, offsetsY, vertices, indices);
	}

	private static void AddSkirtEdge(
		VertexPositionNormalTexture[] vertices,
		ref int vertexCursor,
		int[] indices,
		ref int indexCursor,
		int[] edge,
		bool reverseWinding)
	{
		var lowerStart = vertexCursor;
		for (var i = 0; i < edge.Length; i++)
		{
			var lowered = vertices[edge[i]];
			lowered.Position.Y -= SkirtDepthMeters;
			vertices[vertexCursor++] = lowered;
		}

		for (var i = 0; i < edge.Length - 1; i++)
		{
			var a = edge[i];
			var b = edge[i + 1];
			var lowerA = lowerStart + i;
			var lowerB = lowerA + 1;

			if (reverseWinding)
			{
				indices[indexCursor++] = a;
				indices[indexCursor++] = lowerB;
				indices[indexCursor++] = b;
				indices[indexCursor++] = a;
				indices[indexCursor++] = lowerA;
				indices[indexCursor++] = lowerB;
			}
			else
			{
				indices[indexCursor++] = a;
				indices[indexCursor++] = b;
				indices[indexCursor++] = lowerB;
				indices[indexCursor++] = a;
				indices[indexCursor++] = lowerB;
				indices[indexCursor++] = lowerA;
			}
		}
	}

	public static TerrainLod SelectLod(float distanceMeters)
	{
		if (!float.IsFinite(distanceMeters) || distanceMeters < 0f)
			throw new ArgumentOutOfRangeException(nameof(distanceMeters), distanceMeters, "Distance must be finite and non-negative.");

		if (distanceMeters < Lod1DistanceMeters)
			return TerrainLod.L0;
		if (distanceMeters < Lod2DistanceMeters)
			return TerrainLod.L1;
		if (distanceMeters < Lod3DistanceMeters)
			return TerrainLod.L2;
		return TerrainLod.L3;
	}

	public static TerrainLod SelectLod(WorldChunk chunk, Vector3 cameraPosition)
	{
		if (chunk is null)
			throw new ArgumentNullException(nameof(chunk));

		var minX = chunk.OriginWorldX;
		var maxX = minX + chunk.WorldWidthMeters;
		var minZ = chunk.OriginWorldY;
		var maxZ = minZ + chunk.WorldHeightMeters;

		var nearestX = Math.Clamp(cameraPosition.X, minX, maxX);
		var nearestZ = Math.Clamp(cameraPosition.Z, minZ, maxZ);
		var dx = cameraPosition.X - nearestX;
		var dz = cameraPosition.Z - nearestZ;
		var distance = MathF.Sqrt(dx * dx + dz * dz);

		return SelectLod(distance);
	}

	private static int[] BuildOffsets(int span, int step)
	{
		var offsets = new List<int>();
		for (var offset = 0; offset < span; offset += step)
			offsets.Add(offset);

		if (offsets.Count == 0 || offsets[^1] != span)
			offsets.Add(span);

		return offsets.ToArray();
	}
}
