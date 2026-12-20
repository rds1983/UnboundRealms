using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering.Water;
using UnboundRealmsSharp.Tests.World;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.Rendering;

public class WaterMeshBuilderTests
{
	private static WorldParameters Parameters => new() { Seed = 1, Size = 1, Elevation = 100f, WaterLevel = 0.35f };

	[Fact]
	public void LakeMesh_CoversFootprintPlusBorderRing()
	{
		var map = new WorldMap(Parameters, 5, 5);
		var lake = WorldTestHelpers.CreateLake(map, 0.6f, (1, 1), (2, 1));
		var spacing = map.SpacingMeters;

		var mesh = WaterMeshBuilder.Build(map, lake);

		// Two rows (y = 0..1) each merged into one horizontal span x = 0..3.
		Assert.Equal(8, mesh.Vertices.Length);
		Assert.Equal(12, mesh.Indices.Length);
		var expectedY = 0.6f * Parameters.Elevation;
		foreach (var vertex in mesh.Vertices)
		{
			Assert.Equal(expectedY, vertex.Position.Y, 4);
			Assert.Equal(Vector3.Up, vertex.Normal);
		}

		var minX = mesh.Vertices.Min(v => v.Position.X);
		var maxX = mesh.Vertices.Max(v => v.Position.X);
		var minZ = mesh.Vertices.Min(v => v.Position.Z);
		var maxZ = mesh.Vertices.Max(v => v.Position.Z);
		Assert.Equal(0f, minX, 4);
		Assert.Equal(3f * spacing, maxX, 4);
		Assert.Equal(0f, minZ, 4);
		Assert.Equal(2f * spacing, maxZ, 4);

		var expectedCenter = new Vector3(1.5f * spacing, expectedY, 1f * spacing);
		Assert.Equal(expectedCenter, mesh.BoundingSphere.Center);
		Assert.True(mesh.BoundingSphere.Radius > 0f);
	}

	[Fact]
	public void LakeMesh_AtMapEdge_StaysWithinTerrain()
	{
		var map = new WorldMap(Parameters, 3, 3);
		var lake = WorldTestHelpers.CreateLake(map, 0.5f, (0, 0));
		var spacing = map.SpacingMeters;

		var mesh = WaterMeshBuilder.Build(map, lake);

		foreach (var vertex in mesh.Vertices)
		{
			Assert.InRange(vertex.Position.X, 0f, 2f * spacing);
			Assert.InRange(vertex.Position.Z, 0f, 2f * spacing);
		}
	}

	[Fact]
	public void SeparateBodies_UseTheirOwnSurfaceHeights()
	{
		var map = new WorldMap(Parameters, 6, 6);
		var low = WorldTestHelpers.CreateLake(map, 0.5f, (1, 1));
		var high = WorldTestHelpers.CreateLake(map, 0.8f, (4, 4));

		var lowMesh = WaterMeshBuilder.Build(map, low);
		var highMesh = WaterMeshBuilder.Build(map, high);

		Assert.All(lowMesh.Vertices, v => Assert.Equal(50f, v.Position.Y, 4));
		Assert.All(highMesh.Vertices, v => Assert.Equal(80f, v.Position.Y, 4));
		Assert.NotEqual(lowMesh.BoundingSphere.Center, highMesh.BoundingSphere.Center);
	}

	[Fact]
	public void OceanMesh_FollowsAllBelowWaterLevelCells()
	{
		var map = WorldTestHelpers.CreateFlatMap(Parameters, 4, 4, 0.6f);
		var ocean = map.AddWaterBody(WaterBodyKind.Ocean, 0.35f, 3, 0, 0, 1, 1);
		map[0, 0].Height = 0.2f;
		map[1, 0].Height = 0.2f;
		map[0, 1].Height = 0.2f;
		map[0, 0].WaterBody = ocean;
		map[1, 0].WaterBody = ocean;
		map[0, 1].WaterBody = ocean;
		var spacing = map.SpacingMeters;

		var mesh = WaterMeshBuilder.Build(map, ocean);

		Assert.NotEmpty(mesh.Vertices);
		Assert.All(mesh.Vertices, v => Assert.Equal(35f, v.Position.Y, 4));
		Assert.Equal(0f, mesh.Vertices.Min(v => v.Position.X), 4);
		Assert.Equal(2f * spacing, mesh.Vertices.Max(v => v.Position.X), 4);
		Assert.Equal(0f, mesh.Vertices.Min(v => v.Position.Z), 4);
		Assert.Equal(2f * spacing, mesh.Vertices.Max(v => v.Position.Z), 4);
	}

	[Fact]
	public void MeshBuilder_ValidatesInputs()
	{
		var map = new WorldMap(Parameters, 3, 3);
		var lake = WorldTestHelpers.CreateLake(map, 0.5f, (1, 1));

		Assert.Throws<ArgumentNullException>(() => WaterMeshBuilder.Build(null!, lake));
		Assert.Throws<ArgumentNullException>(() => WaterMeshBuilder.Build(map, null!));
	}
}
