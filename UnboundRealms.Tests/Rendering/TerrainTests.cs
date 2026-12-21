using Microsoft.Xna.Framework;
using UnboundRealms.Rendering;
using UnboundRealms.Rendering.Landscape;
using UnboundRealms.Tests.World;
using UnboundRealms.Utility;
using UnboundRealms.World;

namespace UnboundRealms.Tests.Rendering;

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
		var parameters = new WorldParameters { Seed = 1234, Size = 65 };
		var map = new WorldMap(parameters);
		WorldTestHelpers.FillHeights(map);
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

		// Non-divisible patch sizes produce partial edge patches rather than gaps.
		var partialMap = new WorldMap(new WorldParameters { Seed = 1, Size = 33 });
		var partialTerrain = new Terrain(partialMap, patchSize: 20);
		Assert.Equal(4, partialTerrain.Patches.Count);
		Assert.Equal((20, 0, 32, 20), (
			partialTerrain.Patches[1].SampleX1,
			partialTerrain.Patches[1].SampleZ1,
			partialTerrain.Patches[1].SampleX2,
			partialTerrain.Patches[1].SampleZ2));
		Assert.Equal((0, 20, 20, 32), (
			partialTerrain.Patches[2].SampleX1,
			partialTerrain.Patches[2].SampleZ1,
			partialTerrain.Patches[2].SampleX2,
			partialTerrain.Patches[2].SampleZ2));
	}

	[Fact]
	public void Terrain_Bounds_ExcludeSkirtsAndCoverMap()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 65, Elevation = 100f };
		var map = new WorldMap(parameters);
		WorldTestHelpers.FillHeights(map);
		var terrain = new Terrain(map);

		var minY = float.PositiveInfinity;
		var maxY = float.NegativeInfinity;
		foreach (var tile in map.Tiles)
		{
			minY = MathF.Min(minY, tile.Height * parameters.Elevation);
			maxY = MathF.Max(maxY, tile.Height * parameters.Elevation);
		}

		Assert.Equal(0f, terrain.Bounds.Min.X, 4);
		Assert.Equal(64 * Constants.TileSizeMeters, terrain.Bounds.Max.X, 4);
		Assert.Equal(0f, terrain.Bounds.Min.Z, 4);
		Assert.Equal(64 * Constants.TileSizeMeters, terrain.Bounds.Max.Z, 4);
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
		var parameters = new WorldParameters { Seed = 1, Size = 17, Elevation = 100f };
		var map = new WorldMap(parameters);
		for (var z = 0; z < map.Height; z++)
		for (var x = 0; x < map.Width; x++)
			map[x, z].Height = 0.1f + 0.1f * x + 0.05f * z;

		var terrain = new Terrain(map);
		var spacing = Constants.TileSizeMeters;

		// Bilinear interpolation is exact for a linear height field.
		var expected = (0.1f + 0.1f * 1.5f + 0.05f * 2.25f) * parameters.Elevation;
		Assert.Equal(expected, terrain.GetHeight(1.5f * spacing, 2.25f * spacing), 3);

		var atSample = (0.1f + 0.1f * 3f + 0.05f * 1f) * parameters.Elevation;
		Assert.Equal(atSample, terrain.GetHeight(3f * spacing, 1f * spacing), 3);
	}

	[Fact]
	public void GetHeight_ClampsToMapBounds()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 17, Elevation = 100f };
		var map = new WorldMap(parameters);
		for (var z = 0; z < map.Height; z++)
		for (var x = 0; x < map.Width; x++)
			map[x, z].Height = 0.1f + 0.1f * x + 0.05f * z;

		var terrain = new Terrain(map);

		Assert.Equal(map[0, 0].Height * parameters.Elevation, terrain.GetHeight(-1000f, -1000f), 3);
		Assert.Equal(
			map[map.Width - 1, map.Height - 1].Height * parameters.Elevation,
			terrain.GetHeight(100000f, 100000f),
			3);
	}

	[Fact]
	public void GetHeight_FlatMapReturnsSurfaceHeight()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 17, Elevation = 80f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 0.25f);
		var terrain = new Terrain(map);

		Assert.Equal(0.25f * parameters.Elevation, terrain.GetHeight(33f, 47f), 4);
	}

	[Fact]
	public void SkirtDepth_CoversLodInterpolationError()
	{
		var parameters = new WorldParameters { Seed = 1234, Size = 257 };
		var map = new WorldMap(parameters);
		WorldTestHelpers.FillHeights(map);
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

		// A corner behind the camera yields infinite bounds.
		var behind = new BoundingBox(new Vector3(-1f, -1f, 5f), new Vector3(1f, 1f, 7f))
			.Transform(Matrix.CreateLookAt(Vector3.Zero, new Vector3(0f, 0f, -1f), Vector3.Up) *
				Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, 0.1f, 100f));
		Assert.True(float.IsNegativeInfinity(behind.Min.X));
		Assert.True(float.IsPositiveInfinity(behind.Max.X));
	}

	[Fact]
	public void SelectLod_UsesScreenSpaceSize()
	{
		var bounds = new BoundingBox(new Vector3(-1f, -1f, -1f), new Vector3(1f, 1f, 1f));
		const float fov = MathHelper.PiOver2; // tan(fov / 2) = 1; radius = sqrt(3)

		// screenSpaceSize = radius / distance; thresholds are 0.125 (LOD 2) and 0.25 (LOD 1).
		Assert.Equal(0, TerrainPatch.SelectLod(bounds, new Vector3(0f, 0f, 5f), fov, 3));
		Assert.Equal(1, TerrainPatch.SelectLod(bounds, new Vector3(0f, 0f, 10f), fov, 3));
		Assert.Equal(2, TerrainPatch.SelectLod(bounds, new Vector3(0f, 0f, 20f), fov, 3));
	}

	[Fact]
	public void SelectLod_SingleDetailLevelAlwaysReturnsZero()
	{
		var bounds = new BoundingBox(new Vector3(-0.01f), new Vector3(0.01f));
		const float fov = MathHelper.PiOver2;

		Assert.Equal(0, TerrainPatch.SelectLod(bounds, Vector3.Zero, fov, 1));
		Assert.Throws<ArgumentOutOfRangeException>(() => TerrainPatch.SelectLod(bounds, Vector3.Zero, fov, 0));
	}

	[Fact]
	public void SelectLod_CameraOverload_RefinesNearPatches()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 65, Elevation = 100f };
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
		var parameters = new WorldParameters { Seed = 1, Size = 17, Elevation = 100f };
		var map = WorldTestHelpers.CreateFlatMap(parameters, 0.5f);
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
		var parameters = new WorldParameters { Seed = 1, Size = 17 };
		var map = new WorldMap(parameters);
		WorldTestHelpers.FillHeights(map);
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
