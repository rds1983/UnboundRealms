namespace UnboundRealmsSharp.World;

public sealed class NameGenerator
{
	private static readonly string[] Roots =
	[
		"Ald", "Ash", "Bjor", "Brom", "Cael", "Dorn", "Dra", "Dun", "Eld", "Fal", "Fen",
		"Fyr", "Frost", "Gal", "Grim", "Har", "Hjal", "Hroth", "Ivar", "Jarl", "Jor",
		"Kald", "Karth", "Kor", "Kral", "Lund", "Mael", "Mark", "Mor", "Nir", "Nor",
		"Ost", "Ragn", "Rif", "Ror", "Sig", "Skar", "Sol", "Sver", "Thal", "Thor", "Thur",
		"Tor", "Ulf", "Uth", "Vaer", "Val", "Vid", "Ving", "Wulf", "Yl", "Yr", "Zal", "Zorn",
		"Falk", "Hjalm", "Storm", "Iron", "Stone", "Wolf", "Bear", "Hawk", "Raven", "Pine", "Oak"
	];

	private static readonly string[] Prefixes =
	[
		"White", "Black", "Dark", "Pale", "Grey", "Red", "Cold", "Frost", "Storm", "Stone",
		"Iron", "Ash", "Snow", "Wind", "Winter", "Wolf", "Shadow", "Dawn", "Dusk", "Star",
		"Moon", "Sun", "Mist", "Sky", "Sea", "High", "Low", "Deep", "Old", "New", "North",
		"South", "East", "West", "Wild", "Silver", "Gold", "Copper", "Thorn", "Raven", "Bear",
		"Hawk", "Bitter", "Amber", "Crimson", "Ivory", "Obsidian"
	];

	private static readonly string[] RegionSuffixes =
	[
		"march", "run", "helm", "fell", "hold", "wood", "vale", "crest", "cliff", "ford",
		"gard", "heim", "kirk", "mark", "mere", "moor", "reach", "ridge", "rift", "stead",
		"stone", "strand", "thorpe", "watch", "wick", "wold", "fall", "glen", "haven",
		"hollow", "spire", "tarn", "water", "peak", "bury", "gate", "field", "shore", "cairn",
		"barrow", "reath", "ten", "arth", "thal", "star"
	];

	private static readonly string[] FrozenPrefixes =
	[
		"Frost", "Snow", "Winter", "Cold", "Ice", "White", "Pale", "Grey", "Storm", "Star",
		"Moon", "Sky", "Bitter", "Rime", "Hail"
	];

	private static readonly string[] FrozenSuffixes =
	[
		"hold", "fell", "helm", "reach", "march", "gard", "heim", "watch", "crest", "ridge",
		"peak", "stone", "spire", "tarn", "barrow", "garth", "holm", "veil", "shield", "wall",
		"cairn"
	];

	private static readonly string[] WoodlandPrefixes =
	[
		"Green", "Oak", "Pine", "Wild", "Thorn", "Amber", "Silver", "Elder", "Raven", "Wolf",
		"Willow", "Linden", "Briar", "Hazel", "Aspen", "Birch"
	];

	private static readonly string[] WoodlandSuffixes =
	[
		"wood", "glen", "vale", "hollow", "haven", "field", "grove", "thicket", "dell",
		"copse", "bough", "shade", "glade", "dale"
	];

	private static readonly string[] AridPrefixes =
	[
		"Sun", "Dust", "Amber", "Gold", "Copper", "Red", "Crimson", "Ivory", "Obsidian",
		"Scorch", "Ember", "Sand", "Salt", "Dry", "Blaze"
	];

	private static readonly string[] AridSuffixes =
	[
		"waste", "reach", "barrens", "dunes", "crag", "mesa", "strand", "delve", "spire",
		"cairn", "barrow", "rock", "scar", "expanse", "rift", "pass", "march", "shore", "flats"
	];

	private static readonly string[] NameEndings =
	[
		"a", "en", "ir", "eth", "ora", "mar", "dal", "in", "ar", "is", "ell", "orn", "ira", "ael"
	];

	private static readonly string[] NameSuffixes =
	[
		"mere", "water", "tarn", "fall", "glen", "moor", "strand", "reach", "ford", "beck",
		"burn", "run", "pool", "rich", "ril", "thorpe", "stead", "watch", "wood", "helm"
	];

	private readonly WorldRandom _random;
	private readonly HashSet<string> _usedRegionNames = new(StringComparer.Ordinal);
	private readonly HashSet<string> _usedLakeNames = new(StringComparer.Ordinal);
	private readonly HashSet<string> _usedRiverNames = new(StringComparer.Ordinal);

	public int Seed { get; }

	public NameGenerator(int seed)
	{
		Seed = seed;
		_random = new WorldRandom(seed);
	}

	public string NextRegionName(RegionTheme theme = RegionTheme.Mixed) =>
		GenerateUnique(() => BuildRegionName(theme), _usedRegionNames);

	public string NextLakeName() => GenerateUnique(() => "Lake " + BuildCoinedName(), _usedLakeNames);

	public string NextRiverName() => GenerateUnique(BuildRiverName, _usedRiverNames);

	public IReadOnlyList<string> GenerateRegionNames(int count, RegionTheme theme = RegionTheme.Mixed)
	{
		ValidateCount(count);
		var names = new List<string>(count);
		for (var i = 0; i < count; i++)
			names.Add(NextRegionName(theme));
		return names;
	}

	public IReadOnlyList<string> GenerateLakeNames(int count)
	{
		ValidateCount(count);
		var names = new List<string>(count);
		for (var i = 0; i < count; i++)
			names.Add(NextLakeName());
		return names;
	}

	public IReadOnlyList<string> GenerateRiverNames(int count)
	{
		ValidateCount(count);
		var names = new List<string>(count);
		for (var i = 0; i < count; i++)
			names.Add(NextRiverName());
		return names;
	}

	private static void ValidateCount(int count)
	{
		if (count < 0)
			throw new ArgumentOutOfRangeException(nameof(count), count, "Count must be non-negative.");
	}

	private string BuildRegionName(RegionTheme theme) => theme switch
	{
		RegionTheme.Frozen => BuildThemedRegionName(FrozenPrefixes, FrozenSuffixes),
		RegionTheme.Woodland => BuildThemedRegionName(WoodlandPrefixes, WoodlandSuffixes),
		RegionTheme.Arid => BuildThemedRegionName(AridPrefixes, AridSuffixes),
		_ => BuildMixedRegionName()
	};

	private string BuildThemedRegionName(string[] prefixes, string[] suffixes)
	{
		if (_random.NextInt(0, 10) < 6)
			return Pick(prefixes) + Pick(suffixes);

		return Pick(Roots) + Pick(suffixes);
	}

	private string BuildMixedRegionName()
	{
		var style = _random.NextInt(0, 10);
		if (style < 5)
			return Pick(Roots) + Pick(RegionSuffixes);
		if (style < 8)
			return Pick(Prefixes) + Pick(RegionSuffixes);

		var first = Pick(Roots);
		var second = Pick(Roots);
		return first + second.ToLowerInvariant();
	}

	private string BuildRiverName()
	{
		if (_random.NextInt(0, 10) < 3)
			return Pick(Prefixes) + " River";

		return BuildCoinedName() + " River";
	}

	private string BuildCoinedName()
	{
		var style = _random.NextInt(0, 10);
		if (style < 4)
			return Pick(Roots) + Pick(NameEndings);
		if (style < 7)
			return Pick(Roots) + Pick(NameSuffixes);

		var first = Pick(Roots);
		var second = Pick(Roots);
		return first + second.ToLowerInvariant();
	}

	private string Pick(string[] values) => values[_random.NextInt(0, values.Length)];

	private static string GenerateUnique(Func<string> factory, HashSet<string> used)
	{
		for (var attempt = 0; attempt < 64; attempt++)
		{
			var name = factory();
			if (used.Add(name))
				return name;
		}

		throw new InvalidOperationException("Unable to generate a unique name.");
	}
}
