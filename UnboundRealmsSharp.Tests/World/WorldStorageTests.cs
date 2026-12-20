using System.Text.Json;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldStorageTests : IDisposable
{
	private readonly string _root;
	private readonly WorldStorage _storage;

	public WorldStorageTests()
	{
		_root = Path.Combine(Path.GetTempPath(), "UnboundRealmsTests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_root);
		_storage = new WorldStorage(_root);
	}

	public void Dispose()
	{
		try
		{
			if (Directory.Exists(_root))
				Directory.Delete(_root, recursive: true);
		}
		catch (IOException)
		{
		}
	}

	private static WorldParameters CreateParameters(int seed = 77) => new()
	{
		Seed = seed,
		Size = 2,
		Elevation = 90f,
		WaterLevel = 0.4f,
		BiomeWeights = new BiomeWeights
		{
			Forest = 1.5f,
			Snow = 0.5f,
			Tundra = 2f,
			Desert = 0.25f,
			Ocean = 1.25f,
			Ice = 0.75f
		}
	};

	[Fact]
	public void Save_WritesFullWorldSnapshotJson()
	{
		var parameters = CreateParameters(12345);
		var map = new WorldGenerator().Generate(parameters);

		_storage.Save("Skyrim", map);

		var expectedPath = Path.Combine(_root, "Worlds", "Skyrim.json");
		Assert.True(File.Exists(expectedPath));
		Assert.Equal(expectedPath, _storage.GetWorldPath("Skyrim"));
		Assert.True(_storage.Exists("Skyrim"));

		var json = File.ReadAllText(expectedPath);
		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;
		Assert.Equal(1, root.GetProperty("version").GetInt32());
		Assert.Equal("Skyrim", root.GetProperty("name").GetString());
		Assert.Equal(map.Width, root.GetProperty("width").GetInt32());
		Assert.Equal(map.Height, root.GetProperty("height").GetInt32());
		Assert.Equal(map.RiverThreshold, root.GetProperty("riverThreshold").GetSingle());
		var savedParameters = root.GetProperty("parameters");
		Assert.Equal(12345, savedParameters.GetProperty("seed").GetInt32());
		Assert.Equal(2, savedParameters.GetProperty("size").GetInt32());
		Assert.Equal(90f, savedParameters.GetProperty("elevation").GetSingle());
		Assert.Equal(0.4f, savedParameters.GetProperty("waterLevel").GetSingle());
		Assert.Equal(1.5f, savedParameters.GetProperty("biomeWeights").GetProperty("forest").GetSingle());
		Assert.Equal(map.WaterBodyCount, root.GetProperty("waterBodies").GetArrayLength());
		Assert.Equal(map.RegionCount, root.GetProperty("regions").GetArrayLength());
		Assert.Equal(map.RiverCount, root.GetProperty("riverNames").GetArrayLength());
		Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("tileData").GetString()));
	}

	[Fact]
	public void Save_RejectsDuplicateNamesCaseInsensitively()
	{
		_storage.Save("Skyrim", new WorldGenerator().Generate(CreateParameters()));

		Assert.True(_storage.Exists("skyrim"));
		Assert.Throws<IOException>(() => _storage.Save("SKYRIM", new WorldGenerator().Generate(CreateParameters(99))));
		Assert.Throws<ArgumentException>(() => _storage.ValidateNewWorldName("skyrim"));
	}

	[Fact]
	public void Save_NullMap_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => _storage.Save("Null", null!));
	}

	[Fact]
	public void ValidateWorldName_TrimsAndRejectsInvalidNames()
	{
		Assert.Equal("Skyrim", _storage.ValidateWorldName("  Skyrim  "));
		Assert.Throws<ArgumentException>(() => _storage.ValidateWorldName(null));
		Assert.Throws<ArgumentException>(() => _storage.ValidateWorldName("   "));
		Assert.Throws<ArgumentException>(() => _storage.ValidateWorldName("bad/name"));
		Assert.Throws<ArgumentException>(() => _storage.ValidateWorldName("bad\\name"));
		Assert.Throws<ArgumentException>(() => _storage.ValidateWorldName("bad:name"));
		Assert.Throws<ArgumentException>(() => _storage.ValidateWorldName(".."));
		Assert.Throws<ArgumentException>(() => _storage.ValidateWorldName(new string('x', WorldStorage.MaxNameLength + 1)));
	}

	[Fact]
	public void ListWorlds_ReturnsSortedNamesAndIgnoresOtherFiles()
	{
		Assert.Empty(_storage.ListWorlds());
		_storage.Save("Beta", new WorldGenerator().Generate(CreateParameters()));
		_storage.Save("Alpha", new WorldGenerator().Generate(CreateParameters()));
		_storage.Save("Gamma", new WorldGenerator().Generate(CreateParameters()));
		File.WriteAllText(Path.Combine(_storage.WorldsDirectory, "notes.txt"), "ignore");

		var worlds = _storage.ListWorlds();

		Assert.Equal(["Alpha", "Beta", "Gamma"], worlds);
	}

	[Fact]
	public void Load_RestoresCompleteWorldSnapshot()
	{
		var parameters = CreateParameters(4321);
		var expected = new WorldGenerator().Generate(parameters);
		_storage.Save("Roundtrip", expected);

		var actual = _storage.Load("Roundtrip");

		Assert.Equal(expected.Width, actual.Width);
		Assert.Equal(expected.Height, actual.Height);
		Assert.Equal(expected.RiverThreshold, actual.RiverThreshold);
		Assert.Equal(expected.Parameters.Seed, actual.Parameters.Seed);
		Assert.Equal(expected.Parameters.Size, actual.Parameters.Size);
		Assert.Equal(expected.Parameters.Elevation, actual.Parameters.Elevation);
		Assert.Equal(expected.Parameters.WaterLevel, actual.Parameters.WaterLevel);
		Assert.Equal(expected.Parameters.BiomeWeights.Forest, actual.Parameters.BiomeWeights.Forest);
		Assert.Equal(expected.Parameters.BiomeWeights.Ice, actual.Parameters.BiomeWeights.Ice);
		Assert.Equal(expected.WaterBodyCount, actual.WaterBodyCount);
		Assert.Equal(expected.RegionCount, actual.RegionCount);
		Assert.Equal(expected.RiverCount, actual.RiverCount);

		for (var i = 0; i < expected.WaterBodyCount; i++)
		{
			var a = expected.WaterBodies[i];
			var b = actual.WaterBodies[i];
			Assert.Equal(a.Id, b.Id);
			Assert.Equal(a.Kind, b.Kind);
			Assert.Equal(a.SurfaceLevel, b.SurfaceLevel);
			Assert.Equal(a.SampleCount, b.SampleCount);
			Assert.Equal(a.MinX, b.MinX);
			Assert.Equal(a.MinY, b.MinY);
			Assert.Equal(a.MaxX, b.MaxX);
			Assert.Equal(a.MaxY, b.MaxY);
			Assert.Equal(a.Name, b.Name);
		}

		for (var i = 0; i < expected.RegionCount; i++)
		{
			var a = expected.Regions[i];
			var b = actual.Regions[i];
			Assert.Equal(a.Id, b.Id);
			Assert.Equal(a.Size, b.Size);
			Assert.Equal(a.Name, b.Name);
			Assert.Equal(a.Theme, b.Theme);
		}

		for (var i = 0; i < expected.RiverCount; i++)
			Assert.Equal(expected.GetRiverName(i), actual.GetRiverName(i));

		for (var i = 0; i < expected.Tiles.Count; i++)
		{
			var a = expected.Tiles[i];
			var b = actual.Tiles[i];
			Assert.Equal(a.Height, b.Height);
			Assert.Equal(a.Slope, b.Slope);
			Assert.Equal(a.Biome, b.Biome);
			Assert.Equal(a.RiverFlow, b.RiverFlow);
			Assert.Equal(a.IsRiver, b.IsRiver);
			Assert.Equal(a.RiverDirection, b.RiverDirection);
			Assert.Equal(a.RiverId, b.RiverId);
			Assert.Equal(a.IsWaterfall, b.IsWaterfall);
			Assert.Equal(a.WaterfallDropMeters, b.WaterfallDropMeters);
			Assert.Equal(a.IsIce, b.IsIce);
			Assert.Equal(a.MapTile, b.MapTile);
			Assert.Equal(a.WaterBody?.Id, b.WaterBody?.Id);
			Assert.Equal(a.Region?.Id, b.Region?.Id);
			if (b.WaterBody is not null)
				Assert.Same(actual.GetWaterBody(b.WaterBody.Id), b.WaterBody);
			if (b.Region is not null)
				Assert.Same(actual.GetRegion(b.Region.Id), b.Region);
		}
	}

	[Fact]
	public void Delete_RemovesWorldFile()
	{
		_storage.Save("DeleteMe", new WorldGenerator().Generate(CreateParameters()));
		Assert.True(_storage.Exists("DeleteMe"));

		_storage.Delete("DeleteMe");

		Assert.False(_storage.Exists("DeleteMe"));
		Assert.Empty(_storage.ListWorlds());
		Assert.Throws<FileNotFoundException>(() => _storage.Delete("DeleteMe"));
	}

	[Fact]
	public void Load_RejectsMissingAndCorruptFiles()
	{
		Assert.Throws<FileNotFoundException>(() => _storage.Load("Missing"));

		Directory.CreateDirectory(_storage.WorldsDirectory);
		File.WriteAllText(Path.Combine(_storage.WorldsDirectory, "Broken.json"), "{ not json");
		Assert.Throws<InvalidDataException>(() => _storage.Load("Broken"));

		File.WriteAllText(Path.Combine(_storage.WorldsDirectory, "Future.json"), "{\"version\":99}");
		Assert.Throws<InvalidDataException>(() => _storage.Load("Future"));
	}
}
