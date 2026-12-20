using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering.Water;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.Rendering;

public class WaterSurfaceTests
{
	[Fact]
	public void Constructor_ValidatesInputs()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 1 }, 3, 3);
		var body = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 1, 1, 1, 1);
		var settings = WaterBodySettings.CreateDefault(map, body);

		Assert.Throws<ArgumentNullException>(() => new WaterSurface(null!, body, settings));
		Assert.Throws<ArgumentNullException>(() => new WaterSurface(map, null!, settings));
		Assert.Throws<ArgumentNullException>(() => new WaterSurface(map, body, null!));
	}

	[Fact]
	public void WaterHeight_MatchesBodySurfaceAndElevation()
	{
		var parameters = new WorldParameters { Seed = 2, Size = 1, Elevation = 120f };
		var map = new WorldMap(parameters, 4, 4);
		var lakeBody = map.AddWaterBody(WaterBodyKind.Lake, 0.5f, 1, 1, 1, 1, 1);
		var oceanBody = map.AddWaterBody(WaterBodyKind.Ocean, 0.35f, 1, 0, 0, 0, 0);

		var lake = new WaterSurface(map, lakeBody, WaterBodySettings.CreateDefault(map, lakeBody));
		var ocean = new WaterSurface(map, oceanBody, WaterBodySettings.CreateDefault(map, oceanBody));

		Assert.Same(lakeBody, lake.Body);
		Assert.Same(oceanBody, ocean.Body);
		Assert.Equal(60f, lake.WaterHeight, 3);
		Assert.Equal(42f, ocean.WaterHeight, 3);
		Assert.NotSame(lake.Settings, ocean.Settings);
	}

	[Fact]
	public void MeshPart_ThrowsBeforeGenerateMesh()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 1 }, 3, 3);
		var body = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 1, 1, 1, 1);
		var surface = new WaterSurface(map, body, WaterBodySettings.CreateDefault(map, body));

		Assert.Throws<InvalidOperationException>(() => surface.MeshPart);
	}

	[Fact]
	public void SettingsPresets_DifferByKindAndAreIndependent()
	{
		var map = new WorldMap(new WorldParameters { Seed = 7, Size = 1 }, 4, 4);
		var lakeBody = map.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 1, 1, 1, 1);
		var oceanBody = map.AddWaterBody(WaterBodyKind.Ocean, 0.35f, 1, 0, 0, 0, 0);

		var lake = WaterBodySettings.CreateDefault(map, lakeBody);
		var ocean = WaterBodySettings.CreateDefault(map, oceanBody);

		Assert.Equal(WaterNormalMap.Lake, lake.NormalMap);
		Assert.Equal(WaterNormalMap.Ocean, ocean.NormalMap);
		Assert.NotEqual(lake.WaveStrength, ocean.WaveStrength);
		Assert.NotEqual(lake.NormalTiling, ocean.NormalTiling);
		Assert.NotEqual(lake.WaterTint, ocean.WaterTint);
		Assert.NotSame(lake, WaterBodySettings.CreateDefault(map, lakeBody));
	}

	[Fact]
	public void LakeVariation_IsDeterministicAndDiffersPerLake()
	{
		var mapA = new WorldMap(new WorldParameters { Seed = 42, Size = 1 }, 4, 4);
		var lakeA = mapA.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 0, 0, 0, 0);
		var lakeB = mapA.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 1, 1, 1, 1);
		var mapB = new WorldMap(new WorldParameters { Seed = 42, Size = 1 }, 4, 4);
		var lakeC = mapB.AddWaterBody(WaterBodyKind.Lake, 0.6f, 1, 0, 0, 0, 0);

		var a = WaterBodySettings.CreateDefault(mapA, lakeA);
		var b = WaterBodySettings.CreateDefault(mapA, lakeB);
		var c = WaterBodySettings.CreateDefault(mapB, lakeC);

		Assert.Equal(a.WaterTint, c.WaterTint);
		Assert.Equal(a.WaterColor, c.WaterColor);
		Assert.Equal(a.WaveStrength, c.WaveStrength);
		Assert.Equal(a.NormalTiling, c.NormalTiling);
		Assert.Equal(a.MurkinessFactor, c.MurkinessFactor);

		var differs = a.WaterTint != b.WaterTint ||
			a.WaterColor != b.WaterColor ||
			a.WaveStrength != b.WaveStrength ||
			a.NormalTiling != b.NormalTiling ||
			a.MurkinessFactor != b.MurkinessFactor;
		Assert.True(differs, "Different lakes should get different deterministic settings.");
	}

	[Fact]
	public void OceanVariation_IsFixed()
	{
		var map = new WorldMap(new WorldParameters { Seed = 9, Size = 1 }, 4, 4);
		var first = map.AddWaterBody(WaterBodyKind.Ocean, 0.35f, 1, 0, 0, 0, 0);
		var second = map.AddWaterBody(WaterBodyKind.Ocean, 0.35f, 1, 1, 1, 1, 1);

		var a = WaterBodySettings.CreateDefault(map, first);
		var b = WaterBodySettings.CreateDefault(map, second);

		Assert.Equal(a.WaterTint, b.WaterTint);
		Assert.Equal(a.WaterColor, b.WaterColor);
		Assert.Equal(a.WaveStrength, b.WaveStrength);
		Assert.Equal(a.NormalTiling, b.NormalTiling);
		Assert.Equal(a.MurkinessFactor, b.MurkinessFactor);
	}
}
