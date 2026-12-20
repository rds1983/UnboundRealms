using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering.Water;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.Rendering;

public class WaterSurfaceTests
{
	private static WorldMap CreateMap(WorldParameters parameters, int width = 5, int height = 5)
	{
		return new WorldMap(parameters, width, height);
	}

	[Fact]
	public void WaterSurface_CoversTerrainFootprintAtWaterHeight()
	{
		var parameters = new WorldParameters
		{
			Seed = 1,
			Size = 1,
			Elevation = 100f,
			WaterLevel = 0.35f
		};
		var map = CreateMap(parameters);
		var surface = new WaterSurface(map);
		const float worldSize = 64f;

		Assert.Equal(0.35f * 100f, surface.WaterHeight, 3);
		Assert.Equal(worldSize, surface.Width, 3);
		Assert.Equal(worldSize, surface.Depth, 3);
		Assert.Equal(worldSize * 0.5f, surface.Transform.Translation.X, 3);
		Assert.Equal(0.35f * 100f, surface.Transform.Translation.Y, 3);
		Assert.Equal(worldSize * 0.5f, surface.Transform.Translation.Z, 3);

		// The origin-centered plane corners map onto the terrain corners.
		var minCorner = Vector3.Transform(new Vector3(-surface.Width * 0.5f, 0f, -surface.Depth * 0.5f), surface.Transform);
		var maxCorner = Vector3.Transform(new Vector3(surface.Width * 0.5f, 0f, surface.Depth * 0.5f), surface.Transform);
		Assert.Equal(0f, minCorner.X, 3);
		Assert.Equal(0f, minCorner.Z, 3);
		Assert.Equal(worldSize, maxCorner.X, 3);
		Assert.Equal(worldSize, maxCorner.Z, 3);
		Assert.Equal(surface.WaterHeight, minCorner.Y, 3);
		Assert.Equal(surface.WaterHeight, maxCorner.Y, 3);
	}

	[Fact]
	public void WaterSurface_MatchesRectangularTerrainAndParameters()
	{
		var parameters = new WorldParameters
		{
			Seed = 2,
			Size = 1,
			Elevation = 50f,
			WaterLevel = 0.4f
		};
		var map = CreateMap(parameters, width: 6, height: 4);
		var spacing = map.SpacingMeters;
		var surface = new WaterSurface(map);

		Assert.Equal(20f, surface.WaterHeight, 3);
		Assert.Equal(5f * spacing, surface.Width, 3);
		Assert.Equal(3f * spacing, surface.Depth, 3);
		Assert.Equal(2.5f * spacing, surface.Transform.Translation.X, 3);
		Assert.Equal(1.5f * spacing, surface.Transform.Translation.Z, 3);
	}

	[Fact]
	public void WaterSurface_ValidatesMapAndGenerationState()
	{
		Assert.Throws<ArgumentNullException>(() => new WaterSurface(null!));

		var map = CreateMap(new WorldParameters { Seed = 1, Size = 1 });
		var surface = new WaterSurface(map);
		Assert.Throws<InvalidOperationException>(() => surface.MeshPart);
	}
}
