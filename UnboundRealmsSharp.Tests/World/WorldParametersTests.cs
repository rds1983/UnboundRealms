using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldParametersTests
{
	[Fact]
	public void Defaults_AreValid()
	{
		var parameters = new WorldParameters();

		parameters.Validate();

		Assert.Equal(1, parameters.Seed);
		Assert.Equal(64, parameters.Size);
		Assert.Equal(120f, parameters.Elevation);
		Assert.Equal(0.35f, parameters.WaterLevel);
		Assert.Equal(64 * WorldParameters.ChunkSizeMeters, parameters.WorldSizeMeters);
	}

	[Theory]
	[InlineData(WorldParameters.MinSize)]
	[InlineData(WorldParameters.MaxSize)]
	public void SizeBounds_AreAccepted(int size)
	{
		var parameters = new WorldParameters { Size = size };

		parameters.Validate();
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(WorldParameters.MaxSize + 1)]
	public void InvalidSize_Throws(int size)
	{
		var parameters = new WorldParameters { Size = size };

		Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate());
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-10f)]
	[InlineData(float.NaN)]
	[InlineData(float.PositiveInfinity)]
	public void InvalidElevation_Throws(float elevation)
	{
		var parameters = new WorldParameters { Elevation = elevation };

		Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate());
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(0.5f)]
	[InlineData(1f)]
	public void WaterLevelBounds_AreAccepted(float waterLevel)
	{
		var parameters = new WorldParameters { WaterLevel = waterLevel };

		parameters.Validate();
	}

	[Theory]
	[InlineData(-0.01f)]
	[InlineData(1.01f)]
	[InlineData(float.NaN)]
	public void InvalidWaterLevel_Throws(float waterLevel)
	{
		var parameters = new WorldParameters { WaterLevel = waterLevel };

		Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate());
	}
}
