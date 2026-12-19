namespace UnboundRealmsSharp.World;

public sealed class Heightmap
{
    public const int SamplesPerChunk = 16;

    private readonly float[] _heights;

    public int Width { get; }
    public int Height { get; }
    public float MinHeight { get; }
    public float MaxHeight { get; }

    public Heightmap(int width, int height, float[] heights)
    {
        if (width < 2)
            throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be at least 2.");
        if (height < 2)
            throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be at least 2.");
        if (heights is null)
            throw new ArgumentNullException(nameof(heights));
        if (heights.Length != width * height)
            throw new ArgumentException("Height data length must equal width * height.", nameof(heights));

        Width = width;
        Height = height;
        _heights = heights;

        var min = float.PositiveInfinity;
        var max = float.NegativeInfinity;
        foreach (var h in heights)
        {
            if (!float.IsFinite(h))
                throw new ArgumentException("Height data must contain only finite values.", nameof(heights));
            if (h < min) min = h;
            if (h > max) max = h;
        }

        MinHeight = min;
        MaxHeight = max;
    }

    public float this[int x, int y]
    {
        get => _heights[y * Width + x];
    }

    public float GetNormalized(int x, int y) => this[x, y];
}
