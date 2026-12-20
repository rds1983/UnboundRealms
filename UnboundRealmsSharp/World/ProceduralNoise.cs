namespace UnboundRealmsSharp.World;

/// <summary>
/// Thin seeded wrapper around FastNoiseLite's OpenSimplex2 noise with optional FBm fractals.
/// Used by terrain splat generation; world generation uses the vendored AccidentalNoise library.
/// </summary>
public sealed class ProceduralNoise
{
	private readonly FastNoiseLite _noise;

	public ProceduralNoise(int seed, float frequency = 0.01f)
	{
		if (!float.IsFinite(frequency) || frequency <= 0f)
			throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "Frequency must be a finite, positive number.");

		_noise = new FastNoiseLite(seed);
		_noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
		_noise.SetFrequency(frequency);
	}

	public float GetNormalized2D(float x, float y) => _noise.GetNoise(x, y) * 0.5f + 0.5f;

	public void EnableFbm(int octaves)
	{
		if (octaves < 1)
			throw new ArgumentOutOfRangeException(nameof(octaves), octaves, "Octaves must be at least 1.");

		_noise.SetFractalType(FastNoiseLite.FractalType.FBm);
		_noise.SetFractalOctaves(octaves);
		_noise.SetFractalLacunarity(2f);
		_noise.SetFractalGain(0.5f);
	}
}
