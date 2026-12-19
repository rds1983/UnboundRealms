using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldRandomTests
{
    [Fact]
    public void SameSeed_ProducesSameSequence()
    {
        var a = new WorldRandom(12345);
        var b = new WorldRandom(12345);

        for (var i = 0; i < 100; i++)
        {
            Assert.Equal(a.NextInt(0, 1000), b.NextInt(0, 1000));
            Assert.Equal(a.NextFloat(), b.NextFloat());
            Assert.Equal(a.NextBool(), b.NextBool());
            Assert.Equal(a.NextSeed(), b.NextSeed());
            Assert.Equal(a.Range(-10f, 10f), b.Range(-10f, 10f));
        }
    }

    [Fact]
    public void DifferentSeed_ProducesDifferentSequence()
    {
        var a = new WorldRandom(1);
        var b = new WorldRandom(2);

        var differences = Enumerable.Range(0, 20).Count(_ => a.NextInt(0, int.MaxValue) != b.NextInt(0, int.MaxValue));

        Assert.True(differences > 0);
    }

    [Fact]
    public void NextFloat_IsWithinZeroToOne()
    {
        var rng = new WorldRandom(77);

        for (var i = 0; i < 1000; i++)
            Assert.InRange(rng.NextFloat(), 0f, 1f);
    }

    [Fact]
    public void Range_IsWithinBounds()
    {
        var rng = new WorldRandom(77);

        for (var i = 0; i < 1000; i++)
        {
            var value = rng.Range(-5f, 7f);
            Assert.InRange(value, -5f, 7f);
        }
    }

    [Fact]
    public void NextInt_IsWithinBounds()
    {
        var rng = new WorldRandom(77);

        for (var i = 0; i < 1000; i++)
            Assert.InRange(rng.NextInt(-3, 4), -3, 3);
    }

    [Fact]
    public void InvalidRange_Throws()
    {
        var rng = new WorldRandom(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => rng.Range(5f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.Range(float.NaN, 1f));
    }
}
