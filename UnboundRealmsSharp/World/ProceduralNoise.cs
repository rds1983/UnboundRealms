namespace UnboundRealmsSharp.World;

public enum NoiseAlgorithm
{
    OpenSimplex2,
    OpenSimplex2S,
    Cellular,
    Perlin,
    ValueCubic,
    Value
}

public sealed class ProceduralNoise
{
    private readonly FastNoiseLite _noise;
    private float _frequency;

    public NoiseAlgorithm Algorithm { get; }
    public int Seed { get; }

    public ProceduralNoise(int seed, NoiseAlgorithm algorithm = NoiseAlgorithm.OpenSimplex2, float frequency = 0.01f)
    {
        Seed = seed;
        Algorithm = algorithm;

        _noise = new FastNoiseLite(seed);
        _noise.SetNoiseType(ToNoiseType(algorithm));
        Frequency = frequency;
    }

    public float Frequency
    {
        get => _frequency;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "Frequency must be a finite, positive number.");

            _frequency = value;
            _noise.SetFrequency(value);
        }
    }

    public float Get2D(float x, float y) => _noise.GetNoise(x, y);

    public float Get3D(float x, float y, float z) => _noise.GetNoise(x, y, z);

    public float GetNormalized2D(float x, float y) => Get2D(x, y) * 0.5f + 0.5f;

    public float GetNormalized3D(float x, float y, float z) => Get3D(x, y, z) * 0.5f + 0.5f;

    public void EnableFbm(int octaves, float lacunarity = 2f, float gain = 0.5f) =>
        ConfigureFractal(FastNoiseLite.FractalType.FBm, octaves, lacunarity, gain);

    public void EnableRidged(int octaves, float lacunarity = 2f, float gain = 0.5f) =>
        ConfigureFractal(FastNoiseLite.FractalType.Ridged, octaves, lacunarity, gain);

    public void EnablePingPong(int octaves, float lacunarity = 2f, float gain = 0.5f) =>
        ConfigureFractal(FastNoiseLite.FractalType.PingPong, octaves, lacunarity, gain);

    public void DisableFractal() => _noise.SetFractalType(FastNoiseLite.FractalType.None);

    public void EnableDomainWarp(int octaves = 3, float amplitude = 1f, float frequency = 0.01f)
    {
        if (octaves < 1)
            throw new ArgumentOutOfRangeException(nameof(octaves), octaves, "Octaves must be at least 1.");
        if (!float.IsFinite(amplitude) || amplitude <= 0f)
            throw new ArgumentOutOfRangeException(nameof(amplitude), amplitude, "Amplitude must be a finite, positive number.");

        _noise.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2);
        _noise.SetFractalType(FastNoiseLite.FractalType.DomainWarpProgressive);
        _noise.SetFractalOctaves(octaves);
        _noise.SetDomainWarpAmp(amplitude);
        Frequency = frequency;
    }

    public (float X, float Y) Warp(float x, float y)
    {
        _noise.DomainWarp(ref x, ref y);
        return (x, y);
    }

    private void ConfigureFractal(FastNoiseLite.FractalType fractalType, int octaves, float lacunarity, float gain)
    {
        if (octaves < 1)
            throw new ArgumentOutOfRangeException(nameof(octaves), octaves, "Octaves must be at least 1.");
        if (!float.IsFinite(lacunarity) || lacunarity <= 0f)
            throw new ArgumentOutOfRangeException(nameof(lacunarity), lacunarity, "Lacunarity must be a finite, positive number.");
        if (!float.IsFinite(gain) || gain <= 0f)
            throw new ArgumentOutOfRangeException(nameof(gain), gain, "Gain must be a finite, positive number.");

        _noise.SetFractalType(fractalType);
        _noise.SetFractalOctaves(octaves);
        _noise.SetFractalLacunarity(lacunarity);
        _noise.SetFractalGain(gain);
    }

    private static FastNoiseLite.NoiseType ToNoiseType(NoiseAlgorithm algorithm) => algorithm switch
    {
        NoiseAlgorithm.OpenSimplex2 => FastNoiseLite.NoiseType.OpenSimplex2,
        NoiseAlgorithm.OpenSimplex2S => FastNoiseLite.NoiseType.OpenSimplex2S,
        NoiseAlgorithm.Cellular => FastNoiseLite.NoiseType.Cellular,
        NoiseAlgorithm.Perlin => FastNoiseLite.NoiseType.Perlin,
        NoiseAlgorithm.ValueCubic => FastNoiseLite.NoiseType.ValueCubic,
        NoiseAlgorithm.Value => FastNoiseLite.NoiseType.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, "Unknown noise algorithm.")
    };
}
