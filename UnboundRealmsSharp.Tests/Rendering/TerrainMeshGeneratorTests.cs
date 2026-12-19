using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Rendering;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.Rendering;

public class TerrainMeshGeneratorTests
{
	private const float SlopeX = 0.01f;
	private const float SlopeZ = -0.005f;

	private static void AssertVectorNearlyEqual(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
	{
		Assert.InRange(actual.X, expected.X - tolerance, expected.X + tolerance);
		Assert.InRange(actual.Y, expected.Y - tolerance, expected.Y + tolerance);
		Assert.InRange(actual.Z, expected.Z - tolerance, expected.Z + tolerance);
	}

	private static WorldMap CreatePlanarMap(WorldParameters parameters, int width = 17, int height = 17)
	{
		var map = new WorldMap(parameters, width, height);
		for (var y = 0; y < height; y++)
		for (var x = 0; x < width; x++)
			map[x, y].Height = 0.4f + SlopeX * x + SlopeZ * y;
		return map;
	}

	[Fact]
	public void LodLevels_ProduceExpectedTopology()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 1 };
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		var chunk = map.GetChunk(0, 0);
		var generator = new TerrainMeshGenerator();

		var cases = new (TerrainLod Lod, int Step, int Columns, int Rows, int Triangles)[]
		{
			(TerrainLod.L0, 1, 17, 17, 512),
			(TerrainLod.L1, 2, 9, 9, 128),
			(TerrainLod.L2, 4, 5, 5, 32),
			(TerrainLod.L3, 8, 3, 3, 8)
		};

		foreach (var (lod, step, columns, rows, triangles) in cases)
		{
			var mesh = generator.Generate(map, chunk, lod);

			Assert.Same(chunk, mesh.Chunk);
			Assert.Equal(lod, mesh.Lod);
			Assert.Equal(step, mesh.Step);
			Assert.Equal(columns, mesh.Columns);
			Assert.Equal(rows, mesh.Rows);
			Assert.Equal(columns * rows, mesh.VertexCount);
			Assert.Equal(triangles, mesh.TriangleCount);
			Assert.Equal(triangles * 3, mesh.IndexCount);
			Assert.Equal(columns, mesh.SampleOffsetsX.Length);
			Assert.Equal(rows, mesh.SampleOffsetsY.Length);

			for (var i = 0; i < columns; i++)
				Assert.Equal(i * step, mesh.SampleOffsetsX[i]);
			for (var i = 0; i < rows; i++)
				Assert.Equal(i * step, mesh.SampleOffsetsY[i]);
		}
	}

	[Fact]
	public void VertexPositions_MatchHeightmapAndWorldCoordinates()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 2 };
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		var chunk = map.GetChunk(1, 0);
		var mesh = new TerrainMeshGenerator().Generate(map, chunk, TerrainLod.L0);

		for (var row = 0; row < mesh.Rows; row++)
		{
			for (var col = 0; col < mesh.Columns; col++)
			{
				var sampleX = chunk.OriginX + mesh.SampleOffsetsX[col];
				var sampleY = chunk.OriginY + mesh.SampleOffsetsY[row];
				var expectedPosition = new Vector3(
					sampleX * map.SpacingMeters,
					map[sampleX, sampleY].Height * parameters.Elevation,
					sampleY * map.SpacingMeters);
				var vertex = mesh.Vertices[row * mesh.Columns + col];

				AssertVectorNearlyEqual(expectedPosition, vertex.Position);
				Assert.Equal(expectedPosition.X / WorldParameters.ChunkSizeMeters, vertex.TextureCoordinate.X, 4);
				Assert.Equal(expectedPosition.Z / WorldParameters.ChunkSizeMeters, vertex.TextureCoordinate.Y, 4);
			}
		}

		Assert.Equal(chunk.OriginX * map.SpacingMeters, mesh.Vertices[0].Position.X, 4);
		Assert.Equal(0f, mesh.Vertices[0].Position.Z, 4);
		Assert.Equal((chunk.OriginX + 16) * map.SpacingMeters, mesh.Vertices[^1].Position.X, 4);
		Assert.Equal(16 * map.SpacingMeters, mesh.Vertices[^1].Position.Z, 4);
	}

	[Fact]
	public void Normals_MatchPlanarHeightfieldGradient()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = CreatePlanarMap(parameters);
		var expectedNormal = Vector3.Normalize(new Vector3(
			-SlopeX * parameters.Elevation / map.SpacingMeters,
			1f,
			-SlopeZ * parameters.Elevation / map.SpacingMeters));

		var chunk = map.GetChunk(0, 0);
		var l0 = new TerrainMeshGenerator().Generate(map, chunk, TerrainLod.L0);
		var l1 = new TerrainMeshGenerator().Generate(map, chunk, TerrainLod.L1);

		foreach (var vertex in l0.Vertices.Concat(l1.Vertices))
		{
			AssertVectorNearlyEqual(expectedNormal, vertex.Normal);
			Assert.Equal(1f, vertex.Normal.Length(), 4);
			Assert.True(vertex.Normal.Y > 0f);
		}
	}

	[Fact]
	public void Indices_AreValidWithUpwardWinding()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = CreatePlanarMap(parameters);
		var mesh = new TerrainMeshGenerator().Generate(map, map.GetChunk(0, 0), TerrainLod.L0);

		Assert.Equal(0, mesh.Indices[0]);
		Assert.Equal(1, mesh.Indices[1]);
		Assert.Equal(18, mesh.Indices[2]);
		Assert.Equal(0, mesh.Indices[3]);
		Assert.Equal(18, mesh.Indices[4]);
		Assert.Equal(17, mesh.Indices[5]);

		foreach (var index in mesh.Indices)
			Assert.InRange(index, 0, mesh.VertexCount - 1);

		for (var i = 0; i < mesh.Indices.Length; i += 3)
		{
			var v0 = mesh.Vertices[mesh.Indices[i]].Position;
			var v1 = mesh.Vertices[mesh.Indices[i + 1]].Position;
			var v2 = mesh.Vertices[mesh.Indices[i + 2]].Position;
			var cross = Vector3.Cross(v1 - v0, v2 - v0);

			Assert.True(cross.Y < 0f, $"Triangle {i / 3} does not have front-face winding for MonoGame.");
		}
	}

	[Fact]
	public void PartialChunk_ClampsFinalEdgeOffsets()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = new WorldMap(parameters, 18, 17);
		var chunk = map.GetChunk(1, 0);

		Assert.Equal(2, chunk.Width);
		Assert.Equal(17, chunk.Height);

		var mesh = new TerrainMeshGenerator().Generate(map, chunk, TerrainLod.L1);

		Assert.Equal(new[] { 0, 1 }, mesh.SampleOffsetsX);
		Assert.Equal(new[] { 0, 2, 4, 6, 8, 10, 12, 14, 16 }, mesh.SampleOffsetsY);
		Assert.Equal(2, mesh.Columns);
		Assert.Equal(9, mesh.Rows);
		Assert.Equal(18, mesh.VertexCount);
		Assert.Equal(16, mesh.TriangleCount);
		Assert.Equal(48, mesh.IndexCount);
	}

	[Fact]
	public void SelectLod_ByDistance_UsesThresholds()
	{
		Assert.Equal(TerrainLod.L0, TerrainMeshGenerator.SelectLod(0f));
		Assert.Equal(TerrainLod.L0, TerrainMeshGenerator.SelectLod(95.9f));
		Assert.Equal(TerrainLod.L1, TerrainMeshGenerator.SelectLod(96f));
		Assert.Equal(TerrainLod.L1, TerrainMeshGenerator.SelectLod(191.9f));
		Assert.Equal(TerrainLod.L2, TerrainMeshGenerator.SelectLod(192f));
		Assert.Equal(TerrainLod.L2, TerrainMeshGenerator.SelectLod(383.9f));
		Assert.Equal(TerrainLod.L3, TerrainMeshGenerator.SelectLod(384f));
		Assert.Equal(TerrainLod.L3, TerrainMeshGenerator.SelectLod(10000f));

		Assert.Throws<ArgumentOutOfRangeException>(() => TerrainMeshGenerator.SelectLod(-1f));
		Assert.Throws<ArgumentOutOfRangeException>(() => TerrainMeshGenerator.SelectLod(float.NaN));
		Assert.Throws<ArgumentOutOfRangeException>(() => TerrainMeshGenerator.SelectLod(float.PositiveInfinity));
	}

	[Fact]
	public void SelectLod_ByChunk_UsesNearestPointOnChunkBounds()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 2 }, 33, 33);
		var chunk = map.GetChunk(0, 0);

		Assert.Equal(TerrainLod.L0, TerrainMeshGenerator.SelectLod(chunk, new Vector3(32f, 100f, 32f)));
		Assert.Equal(TerrainLod.L0, TerrainMeshGenerator.SelectLod(chunk, new Vector3(64f, 0f, 64f)));
		Assert.Equal(TerrainLod.L1, TerrainMeshGenerator.SelectLod(chunk, new Vector3(164f, 0f, 32f)));
		Assert.Equal(TerrainLod.L3, TerrainMeshGenerator.SelectLod(chunk, new Vector3(1000f, 0f, 1000f)));

		Assert.Throws<ArgumentNullException>(() => TerrainMeshGenerator.SelectLod(null!, Vector3.Zero));
	}

	[Fact]
	public void Generate_ValidatesInput()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = CreatePlanarMap(parameters);
		var chunk = map.GetChunk(0, 0);
		var otherMap = CreatePlanarMap(parameters);
		var otherChunk = otherMap.GetChunk(0, 0);
		var generator = new TerrainMeshGenerator();

		Assert.Throws<ArgumentNullException>(() => generator.Generate(null!, chunk));
		Assert.Throws<ArgumentNullException>(() => generator.Generate(map, null!));
		Assert.Throws<ArgumentException>(() => generator.Generate(map, otherChunk));
		Assert.Throws<ArgumentOutOfRangeException>(() => generator.Generate(map, chunk, (TerrainLod)4));
		Assert.Throws<ArgumentOutOfRangeException>(() => generator.Generate(map, chunk, (TerrainLod)(-1)));
	}

	[Fact]
	public void TerrainMesh_ValidatesConstruction()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = CreatePlanarMap(parameters);
		var chunk = map.GetChunk(0, 0);
		var offsets = new[] { 0, 1 };
		var vertices = new VertexPositionNormalTexture[4];
		var indices = new[] { 0, 1, 2 };

		Assert.Throws<ArgumentNullException>(() =>
			new TerrainMesh(null!, TerrainLod.L0, 1, offsets, offsets, vertices, indices));
		Assert.Throws<ArgumentOutOfRangeException>(() =>
			new TerrainMesh(chunk, TerrainLod.L0, 0, offsets, offsets, vertices, indices));
		Assert.Throws<ArgumentException>(() =>
			new TerrainMesh(chunk, TerrainLod.L0, 1, [0], offsets, vertices, indices));
		Assert.Throws<ArgumentException>(() =>
			new TerrainMesh(chunk, TerrainLod.L0, 1, offsets, offsets, new VertexPositionNormalTexture[3], indices));
		Assert.Throws<ArgumentException>(() =>
			new TerrainMesh(chunk, TerrainLod.L0, 1, offsets, offsets, vertices, new[] { 0, 1 }));
		Assert.Throws<ArgumentException>(() =>
			new TerrainMesh(chunk, TerrainLod.L0, 1, offsets, offsets, vertices, new[] { 0, 1, 4 }));
	}
}
