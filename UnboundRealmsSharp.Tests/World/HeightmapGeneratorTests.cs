using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class HeightmapGeneratorTests
{
	private static readonly WorldParameters Parameters = new() { Seed = 1234, Size = 8 };

	[Fact]
	public void Generate_ProducesExpectedResolution()
	{
		var map = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(map);

		var expected = Parameters.Size * WorldMap.SamplesPerChunk + 1;
		Assert.Equal(expected, map.Width);
		Assert.Equal(expected, map.Height);
	}

	[Fact]
	public void SameSeed_ProducesIdenticalHeightmap()
	{
		var a = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(a);
		var b = new WorldMap(new WorldParameters { Seed = 1234, Size = 8 });
		new HeightmapGenerator().Generate(b);

		for (var y = 0; y < a.Height; y++)
		for (var x = 0; x < a.Width; x++)
			Assert.Equal(a[x, y].Height, b[x, y].Height);
	}

	[Fact]
	public void DifferentSeed_ProducesDifferentHeightmap()
	{
		var a = new WorldMap(new WorldParameters { Seed = 1, Size = 4 });
		new HeightmapGenerator().Generate(a);
		var b = new WorldMap(new WorldParameters { Seed = 2, Size = 4 });
		new HeightmapGenerator().Generate(b);

		var anyDifferent = false;
		for (var y = 0; y < a.Height && !anyDifferent; y++)
		for (var x = 0; x < a.Width && !anyDifferent; x++)
			anyDifferent = a[x, y].Height != b[x, y].Height;

		Assert.True(anyDifferent);
	}

	[Fact]
	public void Heights_AreNormalizedToUnitRange()
	{
		var map = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(map);

		var min = map.Tiles.Min(t => t.Height);
		var max = map.Tiles.Max(t => t.Height);

		Assert.Equal(0f, min, 4);
		Assert.Equal(1f, max, 4);
		foreach (var tile in map.Tiles)
			Assert.InRange(tile.Height, 0f, 1f);
	}

	[Fact]
	public void Heights_HaveMeaningfulRelief()
	{
		var map = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(map);

		var sum = map.Tiles.Sum(t => t.Height);
		var sumSq = map.Tiles.Sum(t => t.Height * t.Height);
		var count = map.Tiles.Count;
		var mean = sum / count;
		var variance = sumSq / count - mean * mean;

		Assert.True(variance > 0.01, $"Variance too low: {variance}");
	}

	[Fact]
	public void Heights_AreLocallyContinuous()
	{
		var map = new WorldMap(Parameters);
		new HeightmapGenerator().Generate(map);
		var maxDelta = 0f;

		for (var y = 0; y < map.Height; y++)
		for (var x = 1; x < map.Width; x++)
			maxDelta = MathF.Max(maxDelta, MathF.Abs(map[x, y].Height - map[x - 1, y].Height));

		Assert.True(maxDelta < 0.25f, $"Discontinuity detected: max adjacent delta {maxDelta}");
	}

	[Fact]
	public void Generate_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new HeightmapGenerator().Generate(null!));
	}
}
