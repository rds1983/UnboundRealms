namespace UnboundRealmsSharp.World;

public sealed class Region
{
	public int Id { get; }
	public string Name { get; internal set; } = string.Empty;
	public RegionTheme Theme { get; internal set; } = RegionTheme.Mixed;
	public int Size { get; }

	public bool HasName => !string.IsNullOrWhiteSpace(Name);

	internal Region(int id, int size)
	{
		if (id < 0)
			throw new ArgumentOutOfRangeException(nameof(id), id, "Region id must be non-negative.");
		if (size < 1)
			throw new ArgumentOutOfRangeException(nameof(size), size, "Region size must be at least 1.");

		Id = id;
		Size = size;
	}
}
