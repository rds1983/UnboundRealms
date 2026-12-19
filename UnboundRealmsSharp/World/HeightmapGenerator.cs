namespace UnboundRealmsSharp.World;

public sealed class HeightmapGenerator
{
    private const float BaseFrequency = 1f / 1000f;
    private const float WarpFrequency = 1f / 1600f;
    private const float WarpAmplitude = 80f;
    private const float RidgeFrequency = 1f / 450f;
    private const float MaskFrequency = 1f / 1600f;
    private const float DetailFrequency = 1f / 90f;

    public Heightmap Generate(WorldParameters parameters)
    {
        if (parameters is null)
            throw new ArgumentNullException(nameof(parameters));
        parameters.Validate();

        var width = parameters.Size * Heightmap.SamplesPerChunk + 1;
        var height = parameters.Size * Heightmap.SamplesPerChunk + 1;
        var spacing = parameters.WorldSizeMeters / (width - 1);
        var seed = parameters.Seed;

        var warper = new ProceduralNoise(unchecked(seed + 7), NoiseAlgorithm.OpenSimplex2);
        warper.EnableDomainWarp(3, WarpAmplitude, WarpFrequency);

        var baseNoise = new ProceduralNoise(unchecked(seed + 101), NoiseAlgorithm.OpenSimplex2, BaseFrequency);
        baseNoise.EnableFbm(5);

        var ridgeNoise = new ProceduralNoise(unchecked(seed + 211), NoiseAlgorithm.Perlin, RidgeFrequency);
        ridgeNoise.EnableRidged(4);

        var maskNoise = new ProceduralNoise(unchecked(seed + 307), NoiseAlgorithm.OpenSimplex2, MaskFrequency);
        maskNoise.EnableFbm(2);

        var detailNoise = new ProceduralNoise(unchecked(seed + 401), NoiseAlgorithm.OpenSimplex2, DetailFrequency);
        detailNoise.EnableFbm(3);

        var heights = new float[width * height];
        var min = float.PositiveInfinity;
        var max = float.NegativeInfinity;

        for (var y = 0; y < height; y++)
        {
            var worldY = y * spacing;
            for (var x = 0; x < width; x++)
            {
                var worldX = x * spacing;

                var (warpedX, warpedY) = warper.Warp(worldX, worldY);
                var baseValue = baseNoise.GetNormalized2D(warpedX, warpedY);
                var ridgeValue = ridgeNoise.GetNormalized2D(warpedX, warpedY);
                var maskValue = maskNoise.GetNormalized2D(worldX, worldY);
                var detailValue = detailNoise.GetNormalized2D(worldX, worldY);

                var mountainMask = SmoothStep(0.52f, 0.78f, maskValue);
                var raw = baseValue * (1f - 0.45f * mountainMask) + ridgeValue * 0.55f * mountainMask;
                raw += (detailValue - 0.5f) * 0.05f;

                heights[y * width + x] = raw;
                if (raw < min) min = raw;
                if (raw > max) max = raw;
            }
        }

        // Normalize to 0..1 so WaterLevel stays comparable across seeds.
        var range = max - min;
        if (range > 0f)
        {
            for (var i = 0; i < heights.Length; i++)
                heights[i] = (heights[i] - min) / range;
        }
        else
        {
            Array.Fill(heights, 0.5f);
        }

        return new Heightmap(width, height, heights);
    }

    private static float SmoothStep(float edge0, float edge1, float value)
    {
        var t = Math.Clamp((value - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
