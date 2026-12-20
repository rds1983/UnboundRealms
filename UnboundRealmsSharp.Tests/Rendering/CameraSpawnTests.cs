using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering;

namespace UnboundRealmsSharp.Tests.Rendering;

public class CameraSpawnTests
{
	[Fact]
	public void TryParse_ThreeValues_ParsesPositionWithDefaultAngles()
	{
		var ok = CameraSpawn.TryParse("100.5, 25, -40", out var spawn, out var error);

		Assert.True(ok);
		Assert.Null(error);
		Assert.Equal(new Vector3(100.5f, 25f, -40f), spawn.Position);
		Assert.Equal(CameraSpawn.DefaultYaw, spawn.Yaw);
		Assert.Equal(CameraSpawn.DefaultPitch, spawn.Pitch);
	}

	[Fact]
	public void TryParse_FiveValues_ParsesPositionAndDegreeAngles()
	{
		var ok = CameraSpawn.TryParse("-10,20.5,30,90,-45", out var spawn, out var error);

		Assert.True(ok);
		Assert.Null(error);
		Assert.Equal(new Vector3(-10f, 20.5f, 30f), spawn.Position);
		Assert.Equal(MathHelper.PiOver2, spawn.Yaw, 4);
		Assert.Equal(-MathHelper.PiOver4, spawn.Pitch, 4);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("1,2")]
	[InlineData("1,2,3,4")]
	[InlineData("1,2,3,4,5,6")]
	[InlineData("a,2,3")]
	[InlineData("1,NaN,3")]
	[InlineData("1,2,Infinity")]
	public void TryParse_InvalidInput_ReturnsFalseWithError(string? text)
	{
		var ok = CameraSpawn.TryParse(text, out _, out var error);

		Assert.False(ok);
		Assert.False(string.IsNullOrWhiteSpace(error));
	}
}
