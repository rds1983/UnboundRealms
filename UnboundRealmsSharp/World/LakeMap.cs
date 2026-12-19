namespace UnboundRealmsSharp.World;

public sealed class LakeMap
{
    private readonly int[] _lakeIds;
    private readonly float[] _surfaceLevels;
    private readonly int[] _lakeSizes;
    private readonly float[] _lakeSurfaces;

    public int Width { get; }
    public int Height { get; }
    public int LakeCount => _lakeSizes.Length;

    public LakeMap(
        int width,
        int height,
        int[] lakeIds,
        float[] surfaceLevels,
        int[] lakeSizes,
        float[] lakeSurfaces)
    {
        if (width < 1)
            throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be at least 1.");
        if (height < 1)
            throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be at least 1.");
        if (lakeIds is null)
            throw new ArgumentNullException(nameof(lakeIds));
        if (surfaceLevels is null)
            throw new ArgumentNullException(nameof(surfaceLevels));
        if (lakeSizes is null)
            throw new ArgumentNullException(nameof(lakeSizes));
        if (lakeSurfaces is null)
            throw new ArgumentNullException(nameof(lakeSurfaces));
        if (lakeIds.Length != width * height)
            throw new ArgumentException("Lake id data length must equal width * height.", nameof(lakeIds));
        if (surfaceLevels.Length != width * height)
            throw new ArgumentException("Lake surface data length must equal width * height.", nameof(surfaceLevels));
        if (lakeSizes.Length != lakeSurfaces.Length)
            throw new ArgumentException("Lake size and surface lists must have the same length.", nameof(lakeSizes));

        Width = width;
        Height = height;
        _lakeIds = lakeIds;
        _surfaceLevels = surfaceLevels;
        _lakeSizes = lakeSizes;
        _lakeSurfaces = lakeSurfaces;
    }

    public bool HasLake(int x, int y) => _lakeIds[y * Width + x] >= 0;

    public int GetLakeId(int x, int y) => _lakeIds[y * Width + x];

    public float GetSurfaceLevel(int x, int y) => _surfaceLevels[y * Width + x];

    public int GetLakeSize(int lakeId) => _lakeSizes[lakeId];

    public float GetLakeSurface(int lakeId) => _lakeSurfaces[lakeId];

    public int CountLakeCells()
    {
        var count = 0;
        foreach (var id in _lakeIds)
            if (id >= 0)
                count++;
        return count;
    }
}
