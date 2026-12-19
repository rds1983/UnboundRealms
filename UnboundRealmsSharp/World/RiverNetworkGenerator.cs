namespace UnboundRealmsSharp.World;

public sealed class RiverNetworkGenerator
{
    public const float DefaultRiverThreshold = 96f;
    private const float DiagonalDistance = 1.41421356f;

    public float RiverThreshold { get; }

    public RiverNetworkGenerator(float riverThreshold = DefaultRiverThreshold)
    {
        if (!float.IsFinite(riverThreshold) || riverThreshold <= 0f)
            throw new ArgumentOutOfRangeException(nameof(riverThreshold), riverThreshold, "River threshold must be a finite, positive number.");

        RiverThreshold = riverThreshold;
    }

    public RiverMap Generate(WorldParameters parameters, Heightmap heightmap)
    {
        if (parameters is null)
            throw new ArgumentNullException(nameof(parameters));
        if (heightmap is null)
            throw new ArgumentNullException(nameof(heightmap));
        parameters.Validate();

        var width = heightmap.Width;
        var height = heightmap.Height;
        var count = width * height;
        var waterLevel = parameters.WaterLevel;

        var downstream = new int[count];
        Array.Fill(downstream, -1);
        var downhill = new sbyte[count];
        Array.Fill(downhill, (sbyte)-1);

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                var surfaceHeight = heightmap[x, y];
                if (surfaceHeight <= waterLevel)
                    continue;

                var bestSlope = 0f;
                var bestDirection = -1;

                for (var d = 0; d < RiverMap.Directions.Length; d++)
                {
                    var (dx, dy) = RiverMap.Directions[d];
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx < 0 || nx >= width || ny < 0 || ny >= height)
                        continue;

                    var drop = surfaceHeight - heightmap[nx, ny];
                    if (drop <= 0f)
                        continue;

                    var distance = dx != 0 && dy != 0 ? DiagonalDistance : 1f;
                    var slope = drop / distance;
                    if (slope > bestSlope)
                    {
                        bestSlope = slope;
                        bestDirection = d;
                    }
                }

                if (bestDirection >= 0)
                {
                    var (dx, dy) = RiverMap.Directions[bestDirection];
                    downhill[index] = (sbyte)bestDirection;
                    downstream[index] = (y + dy) * width + (x + dx);
                }
            }
        }

        var flow = new float[count];
        Array.Fill(flow, 1f);

        var keys = new float[count];
        var order = new int[count];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                keys[index] = heightmap[x, y];
                order[index] = index;
            }
        }

        Array.Sort(keys, order);

        for (var i = count - 1; i >= 0; i--)
        {
            var index = order[i];
            var target = downstream[index];
            if (target >= 0)
                flow[target] += flow[index];
        }

        var isRiver = new bool[count];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                isRiver[index] = heightmap[x, y] > waterLevel && flow[index] >= RiverThreshold;
            }
        }

        return new RiverMap(width, height, flow, downhill, isRiver, RiverThreshold);
    }
}
