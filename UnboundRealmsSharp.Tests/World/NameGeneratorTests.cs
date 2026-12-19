using System.Text.RegularExpressions;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class NameGeneratorTests
{
	[Fact]
	public void SameSeed_ProducesSameNames()
	{
		var a = new NameGenerator(1234);
		var b = new NameGenerator(1234);

		Assert.Equal(a.GenerateRegionNames(100), b.GenerateRegionNames(100));
		Assert.Equal(a.GenerateLakeNames(200), b.GenerateLakeNames(200));
		Assert.Equal(a.GenerateRiverNames(200), b.GenerateRiverNames(200));
	}

	[Fact]
	public void DifferentSeeds_ProduceDifferentNames()
	{
		var a = new NameGenerator(1);
		var b = new NameGenerator(2);

		Assert.NotEqual(a.GenerateRegionNames(10), b.GenerateRegionNames(10));
		Assert.NotEqual(a.GenerateLakeNames(10), b.GenerateLakeNames(10));
		Assert.NotEqual(a.GenerateRiverNames(10), b.GenerateRiverNames(10));
	}

	[Fact]
	public void Names_AreUniqueWithinEachCategory()
	{
		var generator = new NameGenerator(999);

		var regions = generator.GenerateRegionNames(200);
		var lakes = generator.GenerateLakeNames(400);
		var rivers = generator.GenerateRiverNames(400);

		Assert.Equal(regions.Count, regions.Distinct().Count());
		Assert.Equal(lakes.Count, lakes.Distinct().Count());
		Assert.Equal(rivers.Count, rivers.Distinct().Count());
	}

	[Fact]
	public void Names_FollowHighFantasyFormats()
	{
		var generator = new NameGenerator(4242);

		foreach (var name in generator.GenerateRegionNames(100))
		{
			Assert.Matches(new Regex("^[A-Z][a-z]+$"), name);
		}

		foreach (var name in generator.GenerateLakeNames(100))
		{
			Assert.StartsWith("Lake ", name);
			Assert.Matches(new Regex("^Lake [A-Z][a-z]+$"), name);
		}

		foreach (var name in generator.GenerateRiverNames(100))
		{
			Assert.EndsWith(" River", name);
			Assert.Matches(new Regex("^[A-Z][a-z]+ River$"), name);
		}
	}

	[Fact]
	public void ConsecutiveCalls_AreDeterministicAndUnique()
	{
		var a = new NameGenerator(55);
		var b = new NameGenerator(55);

		var first = a.NextRegionName();
		var second = a.NextRegionName();

		Assert.Equal(first, b.NextRegionName());
		Assert.Equal(second, b.NextRegionName());
		Assert.NotEqual(first, second);
		Assert.Equal(42, new NameGenerator(42).Seed);
	}

	[Fact]
	public void ThemedRegionNames_UseMatchingSuffixesAndStayUnique()
	{
		var cases = new (RegionTheme Theme, string[] Suffixes)[]
		{
			(RegionTheme.Frozen,
				["hold", "fell", "helm", "reach", "march", "gard", "heim", "watch", "crest", "ridge",
				 "peak", "stone", "spire", "tarn", "barrow", "garth", "holm", "veil", "shield", "wall", "cairn"]),
			(RegionTheme.Woodland,
				["wood", "glen", "vale", "hollow", "haven", "field", "grove", "thicket", "dell",
				 "copse", "bough", "shade", "glade", "dale"]),
			(RegionTheme.Arid,
				["waste", "reach", "barrens", "dunes", "crag", "mesa", "strand", "delve", "spire",
				 "cairn", "barrow", "rock", "scar", "expanse", "rift", "pass", "march", "shore", "flats"])
		};

		var regex = new Regex("^[A-Z][a-z]+$");
		foreach (var (theme, suffixes) in cases)
		{
			var generator = new NameGenerator(987);
			var names = generator.GenerateRegionNames(100, theme);

			Assert.Equal(names.Count, names.Distinct().Count());
			foreach (var name in names)
			{
				Assert.Matches(regex, name);
				Assert.True(suffixes.Any(s => name.EndsWith(s, StringComparison.Ordinal)),
					$"{theme} name '{name}' does not end with a matching suffix.");
			}
		}
	}

	[Fact]
	public void FrozenRegionNames_AvoidWoodlandSuffixes()
	{
		var woodlandSuffixes = new[]
		{
			"wood", "glen", "vale", "hollow", "haven", "field", "grove", "thicket", "dell",
			"copse", "bough", "shade", "glade", "dale"
		};
		var names = new NameGenerator(4242).GenerateRegionNames(200, RegionTheme.Frozen);

		foreach (var name in names)
			Assert.False(woodlandSuffixes.Any(s => name.EndsWith(s, StringComparison.Ordinal)), name);
	}

	[Fact]
	public void Counts_ValidateAndHandleZero()
	{
		var generator = new NameGenerator(1);

		Assert.Empty(generator.GenerateRegionNames(0));
		Assert.Empty(generator.GenerateLakeNames(0));
		Assert.Empty(generator.GenerateRiverNames(0));

		Assert.Throws<ArgumentOutOfRangeException>(() => generator.GenerateRegionNames(-1));
		Assert.Throws<ArgumentOutOfRangeException>(() => generator.GenerateLakeNames(-1));
		Assert.Throws<ArgumentOutOfRangeException>(() => generator.GenerateRiverNames(-1));
	}
}
