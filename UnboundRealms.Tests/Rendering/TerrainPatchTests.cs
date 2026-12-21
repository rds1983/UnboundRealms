using Microsoft.Xna.Framework;
using UnboundRealms.Rendering;
using UnboundRealms.Rendering.Landscape;
using UnboundRealms.Tests.World;
using UnboundRealms.World;

namespace UnboundRealms.Tests.Rendering;

public class TerrainPatchTests
{
	private const float SlopeX = 0.01f;
	private const float SlopeZ = -0.005f;

	private static void AssertVectorNearlyEqual(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
	{
		Assert.InRange(actual.X, expected.X - tolerance, expected.X + tolerance);
		Assert.InRange(actual.Y, expected.Y - tolerance, expected.Y + tolerance);
		Assert.InRange(actual.Z, expected.Z - tolerance, expected.Z + tolerance);
	}

	private static WorldMap CreatePlanarMap(WorldParameters parameters)
	{
		var map = new WorldMap(parameters);
		for (var y = 0; y < map.Height; y++)
		for (var x = 0; x < map.Width; x++)
			map[x, y].Height = 0.4f + SlopeX * x + SlopeZ * y;
		return map;
	}

	[Fact]
	public void LodLevels_ProduceExpectedTopology()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 17 };
		var map = new WorldMap(parameters);
		WorldTestHelpers.FillHeights(map);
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
			var mesh = patch.GenerateMeshData(map, level);

			Assert.Equal(step, mesh.Step);
			Assert.Equal(columns, mesh.Columns);
			Assert.Equal(rows, mesh.Rows);
			Assert.True(mesh.HasSkirt);
			Assert.Equal(columns * rows, mesh.Vertices.Length);
			Assert.Equal((columns - 1) * (rows - 1) * 6, mesh.Indices.Length);
			Assert.Equal(baseColumns + 2, columns);
		}

		var noSkirtTerrain = new Terrain(map, detailLevels: 1, skirtScale: 0f);
		var noSkirtPatch = noSkirtTerrain.Patches[0];
		var level0 = noSkirtPatch.GenerateMeshData(map, 0);
		Assert.False(level0.HasSkirt);
		Assert.Equal(17, level0.Columns);
		Assert.Equal(17, level0.Rows);
		Assert.Equal(289, level0.Vertices.Length);
		Assert.Equal(16 * 16 * 6, level0.Indices.Length);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	public void VertexPositions_MatchHeightmapAndWorldCoordinates(int level)
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 33 };
		var map = new WorldMap(parameters);
		WorldTestHelpers.FillHeights(map);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var mesh = patch.GenerateMeshData(map, level);

		var step = 1 << level;
		var spanX = patch.SampleX2 - patch.SampleX1;
		var spanZ = patch.SampleZ2 - patch.SampleZ1;
		var skirtDepth = Terrain.DefaultSkirtScale * parameters.Elevation;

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
					sampleX * Constants.TileSizeMeters,
					expectedY,
					sampleZ * Constants.TileSizeMeters);
				var vertex = mesh.Vertices[row * mesh.Columns + col];

				AssertVectorNearlyEqual(expectedPosition, vertex.Position);
				Assert.Equal(expectedPosition.X / Constants.TexturePeriodMeters, vertex.TextureCoordinate.X, 4);
				Assert.Equal(expectedPosition.Z / Constants.TexturePeriodMeters, vertex.TextureCoordinate.Y, 4);
				Assert.Equal(1f, vertex.Normal.Length(), 4);
				Assert.True(vertex.Normal.Y > 0f);
			}
		}
	}

	[Fact]
	public void Normals_MatchPlanarHeightfieldGradient()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 17 };
		var map = CreatePlanarMap(parameters);
		var expectedNormal = Vector3.Normalize(new Vector3(
			-SlopeX * parameters.Elevation / Constants.TileSizeMeters,
			1f,
			-SlopeZ * parameters.Elevation / Constants.TileSizeMeters));

		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];

		for (var level = 0; level < terrain.DetailLevels; level++)
		{
			var mesh = patch.GenerateMeshData(map, level);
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
		var parameters = new WorldParameters { Seed = 1, Size = 17 };
		var map = CreatePlanarMap(parameters);
		var terrain = new Terrain(map, detailLevels: 3, skirtScale: 0f);
		var mesh = terrain.Patches[0].GenerateMeshData(map, 0);

		Assert.Equal(0, mesh.Indices[0]);
		Assert.Equal(1, mesh.Indices[1]);
		Assert.Equal(18, mesh.Indices[2]);
		Assert.Equal(0, mesh.Indices[3]);
		Assert.Equal(18, mesh.Indices[4]);
		Assert.Equal(17, mesh.Indices[5]);

		foreach (var index in mesh.Indices)
			Assert.InRange(index, 0, mesh.Vertices.Length - 1);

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
		var parameters = new WorldParameters { Seed = 1, Size = 17, Elevation = 100f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 0.5f);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var mesh = patch.GenerateMeshData(map, 0);

		var surfaceY = 0.5f * parameters.Elevation;
		var skirtDepth = Terrain.DefaultSkirtScale * parameters.Elevation;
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

		// Grid quads * 2 triangles, minus the 4 degenerate corner cells * 2.
		Assert.Equal((mesh.Columns - 1) * (mesh.Rows - 1) * 2 - 8, nonDegenerateTriangles);
	}

	[Fact]
	public void PartialPatch_ClampsFinalEdges()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 17 };
		var map = new WorldMap(parameters);
		WorldTestHelpers.FillHeights(map);
		var terrain = new Terrain(map, patchSize: 10, detailLevels: 3);
		var patch = terrain.Patches[1];

		Assert.Equal(4, terrain.Patches.Count);
		Assert.Equal(10, patch.SampleX1);
		Assert.Equal(16, patch.SampleX2);
		Assert.Equal(0, patch.SampleZ1);
		Assert.Equal(10, patch.SampleZ2);

		var mesh = patch.GenerateMeshData(map, 2);
		Assert.Equal(5, mesh.Columns);
		Assert.Equal(6, mesh.Rows);
		Assert.Equal(30, mesh.Vertices.Length);
		Assert.Equal(4 * 5 * 6, mesh.Indices.Length);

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

				Assert.Equal(sampleX * Constants.TileSizeMeters, vertex.Position.X, 4);
				Assert.Equal(sampleZ * Constants.TileSizeMeters, vertex.Position.Z, 4);
			}
		}

		// Base sample offsets for the partial patch are 0, 4, 6 on X and 0, 4, 8, 10 on Z.
		Assert.Equal(10 * Constants.TileSizeMeters, mesh.Vertices[mesh.Columns + 1].Position.X, 4);
		Assert.Equal(14 * Constants.TileSizeMeters, mesh.Vertices[mesh.Columns + 2].Position.X, 4);
		Assert.Equal(16 * Constants.TileSizeMeters, mesh.Vertices[mesh.Columns + 3].Position.X, 4);
		var lastBaseVertex = mesh.Vertices[(mesh.Rows - 2) * mesh.Columns + 3];
		Assert.Equal(16 * Constants.TileSizeMeters, lastBaseVertex.Position.X, 4);
		Assert.Equal(10 * Constants.TileSizeMeters, lastBaseVertex.Position.Z, 4);
	}

	[Fact]
	public void Generate_ValidatesInput()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 17 };
		var map = CreatePlanarMap(parameters);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];

		Assert.Throws<ArgumentNullException>(() => patch.GenerateMeshData(null!, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => patch.GenerateMeshData(map, -1));
		Assert.Throws<ArgumentOutOfRangeException>(() => patch.GenerateMeshData(map, terrain.DetailLevels));
		Assert.Throws<ArgumentOutOfRangeException>(() => new Terrain(map, patchSize: 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => new Terrain(map, detailLevels: 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => new Terrain(map, detailLevels: 17));
		Assert.Throws<ArgumentOutOfRangeException>(() => new Terrain(map, skirtScale: -0.1f));
		Assert.Throws<ArgumentOutOfRangeException>(() => new Terrain(map, skirtScale: float.NaN));
		Assert.Throws<ArgumentNullException>(() => new Terrain(null!));
	}

	[Fact]
	public void SplatParams_MapPatchBoundsToLocalUv()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 65 };
		var map = new WorldMap(parameters);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var min = patch.Bounds.Min;
		var max = patch.Bounds.Max;

		Assert.Equal(patch, terrain.Patches[0]);
		Assert.Equal(TerrainPatch.MaxSplatResolution, patch.SplatResolution);
		Assert.Null(patch.SplatTexture);

		var uvMin = new Vector2(min.X, min.Z) * new Vector2(patch.SplatParams.X, patch.SplatParams.Y) +
			new Vector2(patch.SplatParams.Z, patch.SplatParams.W);
		var uvMax = new Vector2(max.X, max.Z) * new Vector2(patch.SplatParams.X, patch.SplatParams.Y) +
			new Vector2(patch.SplatParams.Z, patch.SplatParams.W);

		Assert.Equal(0f, uvMin.X, 4);
		Assert.Equal(0f, uvMin.Y, 4);
		Assert.Equal(1f, uvMax.X, 4);
		Assert.Equal(1f, uvMax.Y, 4);
	}

	[Fact]
	public void SplatResolution_UsesTexelDensityWithBounds()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 17 };
		var map = new WorldMap(parameters);
		var terrain = new Terrain(map, patchSize: 1);
		var patch = terrain.Patches[0];

		Assert.Equal(TerrainPatch.MinSplatResolution, patch.SplatResolution);
	}
}
