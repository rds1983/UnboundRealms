using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class ProceduralNoiseTests
{
    private static readonly (float X, float Y)[] SamplePoints =
    [
        (0f, 0f), (1.5f, -2.25f), (100.25f, 64.125f), (-37.5f, 12.75f), (512.5f, 1024.5f)
    ];

    [Theory]
    [InlineData(NoiseAlgorithm.OpenSimplex2)]
    [InlineData(NoiseAlgorithm.OpenSimplex2S)]
    [InlineData(NoiseAlgorithm.Perlin)]
    [InlineData(NoiseAlgorithm.ValueCubic)]
    [InlineData(NoiseAlgorithm.Value)]
    public void SameSeed_ProducesIdenticalSamples(NoiseAlgorithm algorithm)
    {
        var a = new ProceduralNoise(1337, algorithm);
        var b = new ProceduralNoise(1337, algorithm);

        foreach (var (x, y) in SamplePoints)
            Assert.Equal(a.Get2D(x, y), b.Get2D(x, y));
    }

    [Theory]
    [InlineData(NoiseAlgorithm.OpenSimplex2)]
    [InlineData(NoiseAlgorithm.OpenSimplex2S)]
    [InlineData(NoiseAlgorithm.Perlin)]
    public void DifferentSeed_ProducesDifferentSamples(NoiseAlgorithm algorithm)
    {
        var a = new ProceduralNoise(1, algorithm);
        var b = new ProceduralNoise(2, algorithm);

        var anyDifferent = SamplePoints.Any(p => a.Get2D(p.X, p.Y) != b.Get2D(p.X, p.Y));

        Assert.True(anyDifferent);
    }

    [Theory]
    [InlineData(NoiseAlgorithm.OpenSimplex2)]
    [InlineData(NoiseAlgorithm.OpenSimplex2S)]
    [InlineData(NoiseAlgorithm.Perlin)]
    [InlineData(NoiseAlgorithm.ValueCubic)]
    [InlineData(NoiseAlgorithm.Value)]
    public void Output_IsWithinUnitRange(NoiseAlgorithm algorithm)
    {
        var noise = new ProceduralNoise(42, algorithm, 0.05f);
        var rng = new WorldRandom(42);

        for (var i = 0; i < 500; i++)
        {
            var x = rng.Range(-500f, 500f);
            var y = rng.Range(-500f, 500f);
            var value = noise.Get2D(x, y);

            Assert.InRange(value, -1f, 1f);
        }
    }

    [Fact]
    public void GetNormalized_IsWithinZeroToOne()
    {
        var noise = new ProceduralNoise(7, NoiseAlgorithm.OpenSimplex2, 0.05f);
        var rng = new WorldRandom(7);

        for (var i = 0; i < 500; i++)
        {
            var x = rng.Range(-500f, 500f);
            var y = rng.Range(-500f, 500f);

            Assert.InRange(noise.GetNormalized2D(x, y), 0f, 1f);
        }
    }

    [Fact]
    public void Fbm_IsDeterministic()
    {
        var a = new ProceduralNoise(99, NoiseAlgorithm.OpenSimplex2, 0.02f);
        var b = new ProceduralNoise(99, NoiseAlgorithm.OpenSimplex2, 0.02f);
        a.EnableFbm(5);
        b.EnableFbm(5);

        foreach (var (x, y) in SamplePoints)
            Assert.Equal(a.Get2D(x, y), b.Get2D(x, y));
    }

    [Fact]
    public void Fbm_DiffersFromNonFractal()
    {
        var plain = new ProceduralNoise(99, NoiseAlgorithm.Perlin, 0.02f);
        var fbm = new ProceduralNoise(99, NoiseAlgorithm.Perlin, 0.02f);
        fbm.EnableFbm(5);

        Assert.NotEqual(plain.Get2D(10.5f, 20.5f), fbm.Get2D(10.5f, 20.5f));
    }

    [Fact]
    public void Ridged_IsDeterministic()
    {
        var a = new ProceduralNoise(5, NoiseAlgorithm.Perlin, 0.02f);
        var b = new ProceduralNoise(5, NoiseAlgorithm.Perlin, 0.02f);
        a.EnableRidged(4);
        b.EnableRidged(4);

        foreach (var (x, y) in SamplePoints)
            Assert.Equal(a.Get2D(x, y), b.Get2D(x, y));
    }

    [Fact]
    public void Get3D_IsDeterministic()
    {
        var a = new ProceduralNoise(11, NoiseAlgorithm.OpenSimplex2);
        var b = new ProceduralNoise(11, NoiseAlgorithm.OpenSimplex2);

        Assert.Equal(a.Get3D(1f, 2f, 3f), b.Get3D(1f, 2f, 3f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void InvalidFrequency_Throws(float frequency)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProceduralNoise(1, frequency: frequency));
        var noise = new ProceduralNoise(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => noise.Frequency = frequency);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void InvalidOctaves_Throws(int octaves)
    {
        var noise = new ProceduralNoise(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => noise.EnableFbm(octaves));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void InvalidLacunarityOrGain_Throws(float value)
    {
        var noise = new ProceduralNoise(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => noise.EnableFbm(3, lacunarity: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => noise.EnableFbm(3, gain: value));
    }

    [Fact]
    public void DomainWarp_IsDeterministic()
    {
        var a = new ProceduralNoise(21);
        var b = new ProceduralNoise(21);
        a.EnableDomainWarp(3, 50f, 0.002f);
        b.EnableDomainWarp(3, 50f, 0.002f);

        var first = a.Warp(100f, 200f);
        var second = b.Warp(100f, 200f);

        Assert.Equal(first.X, second.X);
        Assert.Equal(first.Y, second.Y);
    }

    [Fact]
    public void DomainWarp_MovesPosition()
    {
        var noise = new ProceduralNoise(21);
        noise.EnableDomainWarp(3, 50f, 0.002f);

        var (x, y) = noise.Warp(123.5f, -45.25f);

        Assert.NotEqual(123.5f, x);
        Assert.NotEqual(-45.25f, y);
    }

    [Theory]
    [InlineData(0, 50f)]
    [InlineData(3, 0f)]
    [InlineData(3, -5f)]
    [InlineData(3, float.NaN)]
    public void InvalidDomainWarpSettings_Throw(int octaves, float amplitude)
    {
        var noise = new ProceduralNoise(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => noise.EnableDomainWarp(octaves, amplitude));
    }
}
