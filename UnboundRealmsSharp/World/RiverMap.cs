namespace UnboundRealmsSharp.World;

public sealed class RiverMap
{
    internal static readonly (int Dx, int Dy)[] Directions =
    [
        (-1, -1), (0, -1), (1, -1),
        (-1, 0),           (1, 0),
        (-1, 1),  (0, 1),  (1, 1)
    ];

    private readonly float[] _flow;
    private readonly sbyte[] _downhill;
    private readonly bool[] _isRiver;
    private readonly float _riverThreshold;

    public int Width { get; }
    public int Height { get; }
    public float RiverThreshold => _riverThreshold;

    public RiverMap(int width, int height, float[] flow, sbyte[] downhill, bool[] isRiver, float riverThreshold)
    {
        if (width < 1)
            throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be at least 1.");
        if (height < 1)
            throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be at least 1.");
        if (flow is null)
            throw new ArgumentNullException(nameof(flow));
        if (downhill is null)
            throw new ArgumentNullException(nameof(downhill));
        if (isRiver is null)
            throw new ArgumentNullException(nameof(isRiver));
        if (flow.Length != width * height)
            throw new ArgumentException("Flow data length must equal width * height.", nameof(flow));
        if (downhill.Length != width * height)
            throw new ArgumentException("Downhill data length must equal width * height.", nameof(downhill));
        if (isRiver.Length != width * height)
            throw new ArgumentException("River mask length must equal width * height.", nameof(isRiver));
        if (!float.IsFinite(riverThreshold) || riverThreshold <= 0f)
            throw new ArgumentOutOfRangeException(nameof(riverThreshold), riverThreshold, "River threshold must be a finite, positive number.");

        Width = width;
        Height = height;
        _flow = flow;
        _downhill = downhill;
        _isRiver = isRiver;
        _riverThreshold = riverThreshold;
    }

    public float GetFlow(int x, int y) => _flow[y * Width + x];

    public bool HasRiver(int x, int y) => _isRiver[y * Width + x];

    public float GetRiverStrength(int x, int y)
    {
        var index = y * Width + x;
        if (!_isRiver[index])
            return 0f;

        return Math.Clamp(_flow[index] / (_riverThreshold * 8f), 0f, 1f);
    }

    public bool TryGetDownhill(int x, int y, out int neighborX, out int neighborY)
    {
        var direction = _downhill[y * Width + x];
        if (direction < 0 || direction >= Directions.Length)
        {
            neighborX = x;
            neighborY = y;
            return false;
        }

        neighborX = x + Directions[direction].Dx;
        neighborY = y + Directions[direction].Dy;
        return true;
    }

    public int CountRiverCells()
    {
        var count = 0;
        foreach (var isRiver in _isRiver)
            if (isRiver)
                count++;
        return count;
    }
}
