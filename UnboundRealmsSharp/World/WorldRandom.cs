namespace UnboundRealmsSharp.World;

public sealed class WorldRandom
{
    private readonly Random _random;

    public int Seed { get; }

    public WorldRandom(int seed)
    {
        Seed = seed;
        _random = new Random(seed);
    }

    public int NextInt(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);

    public float NextFloat() => _random.NextSingle();

    public bool NextBool() => _random.Next(2) == 0;

    public int NextSeed() => _random.Next();

    public float Range(float min, float max)
    {
        if (!float.IsFinite(min) || !float.IsFinite(max) || min > max)
            throw new ArgumentOutOfRangeException(nameof(min), $"{min}..{max} is not a valid finite range.");

        return min + (max - min) * _random.NextSingle();
    }
}
