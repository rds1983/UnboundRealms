using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class ProceduralNoiseTests
{
	private static readonly (float X, float Y)[] SamplePoints =
	[
		(0f, 0f), (1.5f, -2.25f), (100.25f, 64.125f), (-37.5f, 12.75f), (512.5f, 1024.5f)
	];

	[Fact]
	public void SameSeed_ProducesIdenticalSamples()
	{
		var a = new ProceduralNoise(1337);
		var b = new ProceduralNoise(1337);

		foreach (var (x, y) in SamplePoints)
			Assert.Equal(a.GetNormalized2D(x, y), b.GetNormalized2D(x, y));
	}

	[Fact]
	public void DifferentSeed_ProducesDifferentSamples()
	{
		var a = new ProceduralNoise(1);
		var b = new ProceduralNoise(2);

		Assert.Contains(SamplePoints, p => a.GetNormalized2D(p.X, p.Y) != b.GetNormalized2D(p.X, p.Y));
	}

	[Fact]
	public void Output_IsWithinZeroToOne()
	{
		var noise = new ProceduralNoise(7, 0.05f);
		var rng = new WorldRandom(7);

		for (var i = 0; i < 500; i++)
		{
			var x = rng.Range(-500f, 500f);
			var y = rng.Range(-500f, 500f);

			Assert.InRange(noise.GetNormalized2D(x, y), 0f, 1f);
		}
	}

	[Fact]
	public void Fbm_IsDeterministicAndDiffersFromNonFractal()
	{
		var plain = new ProceduralNoise(99, 0.02f);
		var a = new ProceduralNoise(99, 0.02f);
		var b = new ProceduralNoise(99, 0.02f);
		a.EnableFbm(5);
		b.EnableFbm(5);

		foreach (var (x, y) in SamplePoints)
			Assert.Equal(a.GetNormalized2D(x, y), b.GetNormalized2D(x, y));
		Assert.NotEqual(plain.GetNormalized2D(10.5f, 20.5f), a.GetNormalized2D(10.5f, 20.5f));
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-0.1f)]
	[InlineData(float.NaN)]
	[InlineData(float.PositiveInfinity)]
	public void InvalidFrequency_Throws(float frequency)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new ProceduralNoise(1, frequency));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-3)]
	public void InvalidOctaves_Throws(int octaves)
	{
		var noise = new ProceduralNoise(1);

		Assert.Throws<ArgumentOutOfRangeException>(() => noise.EnableFbm(octaves));
	}
}
