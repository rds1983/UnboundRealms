using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Rendering;
using UnboundRealmsSharp.Tests.World;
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
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];

		var cases = new (int Level, int Step, int BaseColumns, int Columns, int Rows)[]
		{
			(0, 1, 17, 19, 19),
			(1, 2, 9, 11, 11),
			(2, 4, 5, 7, 7)
		};

		foreach (var (level, step, baseColumns, columns, rows) in cases)
		{
			var mesh = terrain.GenerateMesh(patch, level);

			Assert.Same(patch, mesh.Patch);
			Assert.Equal(level, mesh.Level);
			Assert.Equal(step, mesh.Step);
			Assert.Equal(columns, mesh.Columns);
			Assert.Equal(rows, mesh.Rows);
			Assert.True(mesh.HasSkirt);
			Assert.Equal(columns * rows, mesh.VertexCount);
			Assert.Equal((columns - 1) * (rows - 1) * 6, mesh.IndexCount);
			Assert.Equal((columns - 1) * (rows - 1) * 2, mesh.TriangleCount);
			Assert.Equal(baseColumns + 2, columns);
		}

		var noSkirt = new TerrainMeshGenerator(detailLevels: 1, skirtScale: 0f);
		var level0 = noSkirt.Generate(map, patch, 0);
		Assert.False(level0.HasSkirt);
		Assert.Equal(17, level0.Columns);
		Assert.Equal(17, level0.Rows);
		Assert.Equal(289, level0.VertexCount);
		Assert.Equal(16 * 16 * 6, level0.IndexCount);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	public void VertexPositions_MatchHeightmapAndWorldCoordinates(int level)
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 2 };
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var mesh = terrain.GenerateMesh(patch, level);

		var step = 1 << level;
		var spanX = patch.SampleX2 - patch.SampleX1;
		var spanZ = patch.SampleZ2 - patch.SampleZ1;
		var skirtDepth = TerrainMeshGenerator.DefaultSkirtScale * parameters.Elevation;

		for (var row = 0; row < mesh.Rows; row++)
		{
			for (var col = 0; col < mesh.Columns; col++)
			{
				var sampleX = patch.SampleX1 + Math.Min(Math.Max(0, (col - 1) * step), spanX);
				var sampleZ = patch.SampleZ1 + Math.Min(Math.Max(0, (row - 1) * step), spanZ);
				var onSkirtRing = col == 0 || col == mesh.Columns - 1 || row == 0 || row == mesh.Rows - 1;
				var expectedY = map[sampleX, sampleZ].Height * parameters.Elevation;
				if (onSkirtRing)
					expectedY -= skirtDepth;
				var expectedPosition = new Vector3(
					sampleX * map.SpacingMeters,
					expectedY,
					sampleZ * map.SpacingMeters);
				var vertex = mesh.Vertices[row * mesh.Columns + col];

				AssertVectorNearlyEqual(expectedPosition, vertex.Position);
				Assert.Equal(expectedPosition.X / WorldParameters.ChunkSizeMeters, vertex.TextureCoordinate.X, 4);
				Assert.Equal(expectedPosition.Z / WorldParameters.ChunkSizeMeters, vertex.TextureCoordinate.Y, 4);
				Assert.Equal(1f, vertex.Normal.Length(), 4);
				Assert.True(vertex.Normal.Y > 0f);
			}
		}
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

		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];

		for (var level = 0; level < terrain.DetailLevels; level++)
		{
			var mesh = terrain.GenerateMesh(patch, level);
			foreach (var vertex in mesh.Vertices)
			{
				AssertVectorNearlyEqual(expectedNormal, vertex.Normal);
				Assert.Equal(1f, vertex.Normal.Length(), 4);
				Assert.True(vertex.Normal.Y > 0f);
			}
		}
	}

	[Fact]
	public void Indices_AreValidWithUpwardWinding()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = CreatePlanarMap(parameters);
		var terrain = new Terrain(map, detailLevels: 3, skirtScale: 0f);
		var mesh = terrain.GenerateMesh(terrain.Patches[0], 0);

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
	public void Skirts_ExtendBelowEdgesAndFaceOutward()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, Elevation = 100f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 17, 17, 0.5f);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var mesh = terrain.GenerateMesh(patch, 0);

		var surfaceY = 0.5f * parameters.Elevation;
		var skirtDepth = TerrainMeshGenerator.DefaultSkirtScale * parameters.Elevation;
		Assert.Equal(surfaceY - skirtDepth, mesh.Vertices[0].Position.Y, 4);
		Assert.Equal(surfaceY - skirtDepth, mesh.Vertices[1].Position.Y, 4);
		Assert.Equal(surfaceY, mesh.Vertices[mesh.Columns + 1].Position.Y, 4);

		var center = new Vector3(
			(patch.Bounds.Min.X + patch.Bounds.Max.X) * 0.5f,
			0f,
			(patch.Bounds.Min.Z + patch.Bounds.Max.Z) * 0.5f);

		var nonDegenerateTriangles = 0;
		for (var i = 0; i < mesh.Indices.Length; i += 3)
		{
			var v0 = mesh.Vertices[mesh.Indices[i]].Position;
			var v1 = mesh.Vertices[mesh.Indices[i + 1]].Position;
			var v2 = mesh.Vertices[mesh.Indices[i + 2]].Position;
			var cross = Vector3.Cross(v1 - v0, v2 - v0);

			// Degenerate corner cells of the skirt ring have all three vertices at one X/Z.
			if (cross.LengthSquared() < 1e-6f)
				continue;

			nonDegenerateTriangles++;
			if (v0.Y < surfaceY - 1e-3f || v1.Y < surfaceY - 1e-3f || v2.Y < surfaceY - 1e-3f)
			{
				var centroid = (v0 + v1 + v2) / 3f;
				var outward = new Vector3(centroid.X - center.X, 0f, centroid.Z - center.Z);

				Assert.InRange(MathF.Abs(cross.Y), 0f, 1e-3f);
				Assert.True(Vector3.Dot(cross, outward) < 0f, $"Skirt triangle {i / 3} faces inward.");
			}
			else
			{
				Assert.True(cross.Y < 0f, $"Surface triangle {i / 3} does not face up.");
			}
		}

		// 18 x 18 grid quads * 2 triangles, minus the 4 degenerate corner cells * 2.
		Assert.Equal((mesh.Columns - 1) * (mesh.Rows - 1) * 2 - 8, nonDegenerateTriangles);
	}

	[Fact]
	public void PartialPatch_ClampsFinalEdges()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 2 };
		var map = new WorldMap(parameters, 40, 20);
		new HeightmapGenerator().Generate(map);
		var terrain = new Terrain(map, patchSize: 32, detailLevels: 3);
		var patch = terrain.Patches[1];

		Assert.Equal(2, terrain.Patches.Count);
		Assert.Equal(32, patch.SampleX1);
		Assert.Equal(39, patch.SampleX2);
		Assert.Equal(0, patch.SampleZ1);
		Assert.Equal(19, patch.SampleZ2);

		var mesh = terrain.GenerateMesh(patch, 2);
		Assert.Equal(5, mesh.Columns);
		Assert.Equal(8, mesh.Rows);
		Assert.Equal(40, mesh.VertexCount);
		Assert.Equal(4 * 7 * 6, mesh.IndexCount);

		var step = 4;
		var spanX = patch.SampleX2 - patch.SampleX1;
		var spanZ = patch.SampleZ2 - patch.SampleZ1;
		for (var row = 0; row < mesh.Rows; row++)
		{
			for (var col = 0; col < mesh.Columns; col++)
			{
				var sampleX = patch.SampleX1 + Math.Min(Math.Max(0, (col - 1) * step), spanX);
				var sampleZ = patch.SampleZ1 + Math.Min(Math.Max(0, (row - 1) * step), spanZ);
				var vertex = mesh.Vertices[row * mesh.Columns + col];

				Assert.Equal(sampleX * map.SpacingMeters, vertex.Position.X, 4);
				Assert.Equal(sampleZ * map.SpacingMeters, vertex.Position.Z, 4);
			}
		}

		// Base sample offsets for the partial patch are 0, 4, 7 on X and 0, 4, 8, 12, 16, 19 on Z.
		Assert.Equal(32 * map.SpacingMeters, mesh.Vertices[mesh.Columns + 1].Position.X, 4);
		Assert.Equal(36 * map.SpacingMeters, mesh.Vertices[mesh.Columns + 2].Position.X, 4);
		Assert.Equal(39 * map.SpacingMeters, mesh.Vertices[mesh.Columns + 3].Position.X, 4);
		var lastBaseVertex = mesh.Vertices[(mesh.Rows - 2) * mesh.Columns + 3];
		Assert.Equal(39 * map.SpacingMeters, lastBaseVertex.Position.X, 4);
		Assert.Equal(19 * map.SpacingMeters, lastBaseVertex.Position.Z, 4);
	}

	[Fact]
	public void Generate_ValidatesInput()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = CreatePlanarMap(parameters);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var otherTerrain = new Terrain(CreatePlanarMap(parameters));
		var otherPatch = otherTerrain.Patches[0];

		Assert.Throws<ArgumentNullException>(() => terrain.GenerateMesh(null!, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => terrain.GenerateMesh(patch, -1));
		Assert.Throws<ArgumentOutOfRangeException>(() => terrain.GenerateMesh(patch, terrain.DetailLevels));
		Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainMeshGenerator(patchSize: 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainMeshGenerator(detailLevels: 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainMeshGenerator(detailLevels: 17));
		Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainMeshGenerator(skirtScale: -0.1f));
		Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainMeshGenerator(skirtScale: float.NaN));
		Assert.NotSame(patch, otherPatch);
		Assert.Throws<ArgumentNullException>(() => new Terrain(null!));
	}

	[Fact]
	public void TerrainMesh_ValidatesConstruction()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = CreatePlanarMap(parameters);
		var patch = new Terrain(map).Patches[0];
		var vertices = new VertexPositionNormalTexture[4];
		var indices = new[] { 0, 1, 2, 0, 2, 3 };

		var mesh = new TerrainMesh(patch, 0, 1, 2, 2, false, vertices, indices);
		Assert.Equal(4, mesh.VertexCount);
		Assert.Equal(6, mesh.IndexCount);
		Assert.Equal(2, mesh.TriangleCount);

		Assert.Throws<ArgumentNullException>(() => new TerrainMesh(null!, 0, 1, 2, 2, false, vertices, indices));
		Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainMesh(patch, -1, 1, 2, 2, false, vertices, indices));
		Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainMesh(patch, 0, 0, 2, 2, false, vertices, indices));
		Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainMesh(patch, 0, 1, 1, 2, false, vertices, indices));
		Assert.Throws<ArgumentException>(() => new TerrainMesh(patch, 0, 1, 2, 2, false, new VertexPositionNormalTexture[3], indices));
		Assert.Throws<ArgumentException>(() => new TerrainMesh(patch, 0, 1, 2, 2, false, vertices, new[] { 0, 1, 2 }));
		Assert.Throws<ArgumentException>(() => new TerrainMesh(patch, 0, 1, 2, 2, false, vertices, new[] { 0, 1, 4, 0, 2, 3 }));
	}
}
