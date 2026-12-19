using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering;
using UnboundRealmsSharp.Rendering.Landscape;
using UnboundRealmsSharp.Tests.World;
using UnboundRealmsSharp.Utility;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.Rendering;

public class TerrainTests
{
	private static void AssertVectorNearlyEqual(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
	{
		Assert.InRange(actual.X, expected.X - tolerance, expected.X + tolerance);
		Assert.InRange(actual.Y, expected.Y - tolerance, expected.Y + tolerance);
		Assert.InRange(actual.Z, expected.Z - tolerance, expected.Z + tolerance);
	}

	[Fact]
	public void Terrain_PartitionsMapIntoPatches()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 4 };
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		var terrain = new Terrain(map);

		Assert.Equal(4, terrain.Patches.Count);
		// Patch 0 covers [0,32] x [0,32] samples.
		var p0 = terrain.Patches[0];
		Assert.Equal((0, 0, 32, 32), (p0.SampleX1, p0.SampleZ1, p0.SampleX2, p0.SampleZ2));
		Assert.Equal(0, p0.Index);
		Assert.Equal(0, p0.Row);
		Assert.Equal(0, p0.Column);

		// Patches tile the whole [0,64] sample span in both axes.
		var p1 = terrain.Patches[1];
		Assert.Equal((32, 0, 64, 32), (p1.SampleX1, p1.SampleZ1, p1.SampleX2, p1.SampleZ2));
		Assert.Equal(0, p1.Row);
		Assert.Equal(1, p1.Column);
		var p2 = terrain.Patches[2];
		Assert.Equal((0, 32, 32, 64), (p2.SampleX1, p2.SampleZ1, p2.SampleX2, p2.SampleZ2));
		Assert.Equal(1, p2.Row);
		Assert.Equal(0, p2.Column);
		var p3 = terrain.Patches[3];
		Assert.Equal((32, 32, 64, 64), (p3.SampleX1, p3.SampleZ1, p3.SampleX2, p3.SampleZ2));
		Assert.Equal(3, p3.Index);

		// Non-divisible map sizes produce a partial edge patch rather than a gap.
		var partialMap = new WorldMap(new WorldParameters { Seed = 1, Size = 2 }, 40, 20);
		var partialTerrain = new Terrain(partialMap, patchSize: 32);
		Assert.Equal(2, partialTerrain.Patches.Count);
		Assert.Equal((0, 0, 32, 19), (
			partialTerrain.Patches[0].SampleX1,
			partialTerrain.Patches[0].SampleZ1,
			partialTerrain.Patches[0].SampleX2,
			partialTerrain.Patches[0].SampleZ2));
		Assert.Equal((32, 0, 39, 19), (
			partialTerrain.Patches[1].SampleX1,
			partialTerrain.Patches[1].SampleZ1,
			partialTerrain.Patches[1].SampleX2,
			partialTerrain.Patches[1].SampleZ2));
	}

	[Fact]
	public void Terrain_Bounds_ExcludeSkirtsAndCoverMap()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 4, Elevation = 100f };
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		var terrain = new Terrain(map);

		var minY = float.PositiveInfinity;
		var maxY = float.NegativeInfinity;
		foreach (var tile in map.Tiles)
		{
			minY = MathF.Min(minY, tile.Height * parameters.Elevation);
			maxY = MathF.Max(maxY, tile.Height * parameters.Elevation);
		}

		Assert.Equal(0f, terrain.Bounds.Min.X, 4);
		Assert.Equal(64 * map.SpacingMeters, terrain.Bounds.Max.X, 4);
		Assert.Equal(0f, terrain.Bounds.Min.Z, 4);
		Assert.Equal(64 * map.SpacingMeters, terrain.Bounds.Max.Z, 4);
		Assert.Equal(minY, terrain.Bounds.Min.Y, 4);
		Assert.Equal(maxY, terrain.Bounds.Max.Y, 4);

		// The base LOD mesh surface must not extend below the unpadded bounds (skirts excluded).
		var mesh = terrain.Patches[0].GenerateMeshData(map, 0);
		var baseMinY = float.PositiveInfinity;
		for (var i = 0; i < mesh.Vertices.Length; i++)
		{
			var row = i / mesh.Columns;
			var col = i % mesh.Columns;
			if (row == 0 || row == mesh.Rows - 1 || col == 0 || col == mesh.Columns - 1)
				continue;
			baseMinY = MathF.Min(baseMinY, mesh.Vertices[i].Position.Y);
		}

		Assert.Equal(terrain.Patches[0].Bounds.Min.Y, baseMinY, 4);

		var patch = terrain.Patches[0];
		var expectedCenter = (patch.Bounds.Min + patch.Bounds.Max) * 0.5f;
		var expectedRadius = Vector3.Distance(patch.Bounds.Min, patch.Bounds.Max) * 0.5f;
		AssertVectorNearlyEqual(expectedCenter, patch.BoundingSphere.Center);
		Assert.Equal(expectedRadius, patch.BoundingSphere.Radius, 4);
	}

	[Fact]
	public void GetHeight_BilinearlyInterpolatesWithinCells()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, Elevation = 100f };
		var map = new WorldMap(parameters, 5, 4);
		for (var z = 0; z < map.Height; z++)
		for (var x = 0; x < map.Width; x++)
			map[x, z].Height = 0.1f + 0.1f * x + 0.05f * z;

		var terrain = new Terrain(map);
		var spacing = map.SpacingMeters;

		// Bilinear interpolation is exact for a linear height field.
		var expected = (0.1f + 0.1f * 1.5f + 0.05f * 2.25f) * parameters.Elevation;
		Assert.Equal(expected, terrain.GetHeight(1.5f * spacing, 2.25f * spacing), 3);

		var atSample = (0.1f + 0.1f * 3f + 0.05f * 1f) * parameters.Elevation;
		Assert.Equal(atSample, terrain.GetHeight(3f * spacing, 1f * spacing), 3);
	}

	[Fact]
	public void GetHeight_ClampsToMapBounds()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, Elevation = 100f };
		var map = new WorldMap(parameters, 5, 4);
		for (var z = 0; z < map.Height; z++)
		for (var x = 0; x < map.Width; x++)
			map[x, z].Height = 0.1f + 0.1f * x + 0.05f * z;

		var terrain = new Terrain(map);

		Assert.Equal(0.1f * parameters.Elevation, terrain.GetHeight(-1000f, -1000f), 3);
		Assert.Equal((0.1f + 0.4f + 0.15f) * parameters.Elevation, terrain.GetHeight(100000f, 100000f), 3);
	}

	[Fact]
	public void GetHeight_FlatMapReturnsSurfaceHeight()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, Elevation = 80f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 17, 17, 0.25f);
		var terrain = new Terrain(map);

		Assert.Equal(0.25f * parameters.Elevation, terrain.GetHeight(33f, 47f), 4);
	}

	[Fact]
	public void SkirtDepth_CoversLodInterpolationError()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 16 };
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		var terrain = new Terrain(map);
		var skirtDepth = Terrain.DefaultSkirtScale * parameters.Elevation;
		var maxError = 0f;

		foreach (var patch in terrain.Patches)
		{
			// Shared right edge with the next patch column, and shared bottom edge with next row.
			if (patch.SampleX2 < map.Width - 1)
				maxError = MathF.Max(maxError, MaxEdgeError(map, patch.SampleX2, patch.SampleZ1, patch.SampleZ2, alongX: false));
			if (patch.SampleZ2 < map.Height - 1)
				maxError = MathF.Max(maxError, MaxEdgeError(map, patch.SampleZ1, patch.SampleX1, patch.SampleX2, alongX: true));
		}

		Assert.True(maxError > 0f);
		Assert.True(maxError < skirtDepth, $"Max LOD edge deviation {maxError} m exceeds skirt depth {skirtDepth} m.");
	}

	private static float MaxEdgeError(WorldMap map, int fixedSample, int start, int end, bool alongX)
	{
		var span = end - start;
		var elevation = map.Parameters.Elevation;

		float HeightAt(int offset)
		{
			var sample = start + offset;
			return alongX ? map[sample, fixedSample].Height * elevation : map[fixedSample, sample].Height * elevation;
		}

		var maxError = 0f;
		for (var level = 0; level < Terrain.DefaultDetailLevels - 1; level++)
		{
			var fineOffsets = BuildEdgeOffsets(span, 1 << level);
			var coarseOffsets = BuildEdgeOffsets(span, 1 << (level + 1));

			for (var c = 0; c < coarseOffsets.Count - 1; c++)
			{
				var a = coarseOffsets[c];
				var b = coarseOffsets[c + 1];
				var ha = HeightAt(a);
				var hb = HeightAt(b);

				foreach (var fineOffset in fineOffsets)
				{
					if (fineOffset <= a || fineOffset >= b)
						continue;

					var t = (fineOffset - a) / (float)(b - a);
					var coarseHeight = ha + (hb - ha) * t;
					var error = MathF.Abs(HeightAt(fineOffset) - coarseHeight);
					maxError = MathF.Max(maxError, error);
				}
			}
		}

		return maxError;
	}

	private static List<int> BuildEdgeOffsets(int span, int step)
	{
		var offsets = new List<int>();
		for (var offset = 0; offset < span; offset += step)
			offsets.Add(offset);
		offsets.Add(span);
		return offsets;
	}

	[Fact]
	public void GeometryUtils_Transform_ProjectsBoundingBox()
	{
		var bounds = new BoundingBox(new Vector3(-1f, -2f, -3f), new Vector3(4f, 5f, 6f));

		var translated = bounds.Transform(Matrix.CreateTranslation(1f, 2f, 3f));
		AssertVectorNearlyEqual(new Vector3(0f, 0f, 0f), translated.Min);
		AssertVectorNearlyEqual(new Vector3(5f, 7f, 9f), translated.Max);

		// A corner behind the camera yields infinite bounds (SelectLod treats that as full detail).
		var behind = new BoundingBox(new Vector3(-1f, -1f, 5f), new Vector3(1f, 1f, 7f))
			.Transform(Matrix.CreateLookAt(Vector3.Zero, new Vector3(0f, 0f, -1f), Vector3.Up) *
				Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, 0.1f, 100f));
		Assert.True(float.IsNegativeInfinity(behind.Min.X));
		Assert.True(float.IsPositiveInfinity(behind.Max.X));
	}

	[Fact]
	public void SelectLod_UsesProjectedScreenArea()
	{
		var view = Matrix.CreateLookAt(new Vector3(0f, 0f, -10f), Vector3.Zero, Vector3.Up);
		var projection = Matrix.CreateOrthographic(20f, 20f, 0.1f, 100f);
		var viewProjection = view * projection;

		// With an orthographic half-extent of 10, bounds half-size 5 cover 50% of NDC per axis
		// (area fraction 0.25), 2.5 covers 25% per axis (area fraction 0.0625), 1 covers 10%.
		Assert.Equal(0, TerrainPatch.SelectLod(
			new BoundingBox(new Vector3(-5f, -5f, -5f), new Vector3(5f, 5f, 5f)),
			viewProjection,
			3));
		Assert.Equal(1, TerrainPatch.SelectLod(
			new BoundingBox(new Vector3(-2.5f, -2.5f, -2.5f), new Vector3(2.5f, 2.5f, 2.5f)),
			viewProjection,
			3));
		Assert.Equal(2, TerrainPatch.SelectLod(
			new BoundingBox(new Vector3(-1f, -1f, -1f), new Vector3(1f, 1f, 1f)),
			viewProjection,
			3));
	}

	[Fact]
	public void SelectLod_SingleDetailLevelAlwaysReturnsZero()
	{
		var viewProjection = Matrix.CreateLookAt(new Vector3(0f, 0f, -10f), Vector3.Zero, Vector3.Up) *
			Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, 0.1f, 100f);
		var tinyBounds = new BoundingBox(new Vector3(-0.01f), new Vector3(0.01f));

		Assert.Equal(0, TerrainPatch.SelectLod(tinyBounds, viewProjection, 1));
		Assert.Throws<ArgumentOutOfRangeException>(() => TerrainPatch.SelectLod(tinyBounds, viewProjection, 0));
	}

	[Fact]
	public void SelectLod_BehindCameraReturnsFinestLevel()
	{
		var view = Matrix.CreateLookAt(Vector3.Zero, new Vector3(0f, 0f, -1f), Vector3.Up);
		var projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, 0.1f, 100f);
		var bounds = new BoundingBox(new Vector3(-1f, -1f, 5f), new Vector3(1f, 1f, 7f));

		Assert.Equal(0, TerrainPatch.SelectLod(bounds, view * projection, 3));
	}

	[Fact]
	public void SelectLod_CameraOverload_RefinesNearPatches()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 4, Elevation = 100f };
		var map = new WorldMap(parameters);
		for (var z = 0; z < map.Height; z++)
		for (var x = 0; x < map.Width; x++)
			map[x, z].Height = 0.3f + 0.002f * x + 0.0015f * z;

		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var center = (patch.Bounds.Min + patch.Bounds.Max) * 0.5f;
		var camera = new Camera
		{
			Position = center + new Vector3(0f, 50f, 200f),
			Yaw = 0f,
			Pitch = 0f
		};
		var nearLod = patch.SelectLod(camera);

		camera.Position = center + new Vector3(0f, 50f, 100000f);
		var farLod = patch.SelectLod(camera);

		Assert.InRange(nearLod, 0, terrain.DetailLevels - 1);
		Assert.Equal(terrain.DetailLevels - 1, farLod);
		Assert.True(nearLod < farLod, $"Expected near LOD {nearLod} to be finer than far LOD {farLod}.");
	}

	[Fact]
	public void SelectLod_PatchInsideCameraReturnsFinestLevel()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1, Elevation = 100f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 17, 17, 0.5f);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var camera = new Camera
		{
			Position = new Vector3(32f, 50f, 32f),
			Yaw = 0f,
			Pitch = 0f
		};

		Assert.Equal(0, patch.SelectLod(camera));
	}

	[Fact]
	public void TerrainPatch_Lods_AreGeneratedBeforeUse()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = new WorldMap(parameters);
		new HeightmapGenerator().Generate(map);
		var terrain = new Terrain(map);
		var patch = terrain.Patches[0];
		var camera = new Camera();

		Assert.Equal(terrain.DetailLevels, patch.DetailLevels);
		Assert.Empty(patch.Lods);
		Assert.Throws<InvalidOperationException>(() => patch.GetMeshPart(0));
		Assert.Throws<InvalidOperationException>(() => patch.SelectMeshPart(camera));
		Assert.Throws<ArgumentNullException>(() => patch.GenerateLods(null!));
		Assert.Throws<InvalidOperationException>(() => patch.GenerateLods(map));
		Assert.Throws<ArgumentNullException>(() => patch.GenerateMeshData(null!, 0));
		Assert.Throws<ArgumentNullException>(() => patch.SelectLod(null!));
		Assert.Throws<InvalidOperationException>(() => terrain.GenerateLods());
	}
}
