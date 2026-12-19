namespace UnboundRealmsSharp.World;

public sealed class LakeGenerator
{
    public const int DefaultMinLakeCells = 16;
    public const float DefaultMinLakeDepth = 0.01f;
    private const float DepressionEpsilon = 1e-5f;

    public int MinLakeCells { get; }
    public float MinLakeDepth { get; }

    public LakeGenerator(int minLakeCells = DefaultMinLakeCells, float minLakeDepth = DefaultMinLakeDepth)
    {
        if (minLakeCells < 1)
            throw new ArgumentOutOfRangeException(nameof(minLakeCells), minLakeCells, "Minimum lake cells must be at least 1.");
        if (!float.IsFinite(minLakeDepth) || minLakeDepth < 0f)
            throw new ArgumentOutOfRangeException(nameof(minLakeDepth), minLakeDepth, "Minimum lake depth must be a finite, non-negative number.");

        MinLakeCells = minLakeCells;
        MinLakeDepth = minLakeDepth;
    }

    public LakeResult Generate(WorldParameters parameters, Heightmap heightmap)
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

        var filled = new float[count];
        var visited = new bool[count];
        var queue = new PriorityQueue<int, float>();

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                var surfaceHeight = heightmap[x, y];
                var isBoundary = x == 0 || x == width - 1 || y == 0 || y == height - 1;
                if (isBoundary || surfaceHeight <= waterLevel)
                {
                    visited[index] = true;
                    filled[index] = surfaceHeight;
                    queue.Enqueue(index, surfaceHeight);
                }
            }
        }

        while (queue.TryDequeue(out var index, out _))
        {
            var level = filled[index];
            var x = index % width;
            var y = index / width;

            for (var d = 0; d < RiverMap.Directions.Length; d++)
            {
                var (dx, dy) = RiverMap.Directions[d];
                var nx = x + dx;
                var ny = y + dy;
                if (nx < 0 || nx >= width || ny < 0 || ny >= height)
                    continue;

                var neighborIndex = ny * width + nx;
                if (visited[neighborIndex])
                    continue;

                visited[neighborIndex] = true;
                var neighborHeight = heightmap[nx, ny];
                var newLevel = MathF.Max(neighborHeight, level);
                filled[neighborIndex] = newLevel;
                queue.Enqueue(neighborIndex, newLevel);
            }
        }

        var isDepression = new bool[count];
        for (var i = 0; i < count; i++)
        {
            var surfaceHeight = heightmap[i % width, i / width];
            isDepression[i] = visited[i] && filled[i] > surfaceHeight + DepressionEpsilon;
        }

        var lakeIds = new int[count];
        Array.Fill(lakeIds, -1);
        var surfaceLevels = new float[count];
        var lakeSizes = new List<int>();
        var lakeSurfaces = new List<float>();
        var component = new List<int>();
        var work = new Stack<int>();

        for (var start = 0; start < count; start++)
        {
            if (!isDepression[start] || lakeIds[start] != -1)
                continue;

            component.Clear();
            work.Push(start);
            lakeIds[start] = -2;

            while (work.Count > 0)
            {
                var index = work.Pop();
                component.Add(index);

                var x = index % width;
                var y = index / width;
                for (var d = 0; d < RiverMap.Directions.Length; d++)
                {
                    var (dx, dy) = RiverMap.Directions[d];
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx < 0 || nx >= width || ny < 0 || ny >= height)
                        continue;

                    var neighborIndex = ny * width + nx;
                    if (!isDepression[neighborIndex] || lakeIds[neighborIndex] != -1)
                        continue;

                    lakeIds[neighborIndex] = -2;
                    work.Push(neighborIndex);
                }
            }

            if (component.Count < MinLakeCells)
            {
                foreach (var index in component)
                    lakeIds[index] = -1;
                continue;
            }

            var lakeSurface = 0f;
            foreach (var index in component)
                lakeSurface = MathF.Max(lakeSurface, filled[index]);

            var lakeId = lakeSizes.Count;
            foreach (var index in component)
            {
                lakeIds[index] = lakeId;
                surfaceLevels[index] = lakeSurface;
            }

            lakeSizes.Add(component.Count);
            lakeSurfaces.Add(lakeSurface);
        }

        var carvedHeights = new float[count];
        for (var i = 0; i < count; i++)
        {
            var original = heightmap[i % width, i / width];
            carvedHeights[i] = lakeIds[i] >= 0
                ? MathF.Min(original, surfaceLevels[i] - MinLakeDepth)
                : original;
        }

        var lakes = new LakeMap(width, height, lakeIds, surfaceLevels, lakeSizes.ToArray(), lakeSurfaces.ToArray());
        return new LakeResult(new Heightmap(width, height, carvedHeights), lakes);
    }
}
