namespace UnboundRealmsSharp.World;

public sealed class LakeResult
{
    public Heightmap Heightmap { get; }
    public LakeMap Lakes { get; }

    public LakeResult(Heightmap heightmap, LakeMap lakes)
    {
        Heightmap = heightmap ?? throw new ArgumentNullException(nameof(heightmap));
        Lakes = lakes ?? throw new ArgumentNullException(nameof(lakes));
    }
}
