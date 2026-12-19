using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Tests.World;

public class WorldChunkTests
{
	[Fact]
	public void DefaultMap_HasExpectedChunkLayout()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 4 };
		var map = new WorldMap(parameters);

		Assert.Equal(65, map.Width);
		Assert.Equal(4, map.ChunksPerRow);
		Assert.Equal(4, map.ChunksPerColumn);
		Assert.Equal(16, map.ChunkCount);
		Assert.Equal(16, map.Chunks.Count);

		for (var chunkY = 0; chunkY < map.ChunksPerColumn; chunkY++)
		for (var chunkX = 0; chunkX < map.ChunksPerRow; chunkX++)
		{
			var chunk = map.GetChunk(chunkX, chunkY);
			Assert.Equal(chunkX, chunk.ChunkX);
			Assert.Equal(chunkY, chunk.ChunkY);
			Assert.Equal(chunkX * WorldMap.SamplesPerChunk, chunk.OriginX);
			Assert.Equal(chunkY * WorldMap.SamplesPerChunk, chunk.OriginY);
			Assert.Equal(17, chunk.Width);
			Assert.Equal(17, chunk.Height);
			Assert.Equal(289, chunk.SampleCount);
			Assert.Same(map, chunk.World);
			Assert.Same(chunk, map.Chunks[chunkY * map.ChunksPerRow + chunkX]);
		}

		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetChunk(-1, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetChunk(4, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetChunk(0, -1));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetChunk(0, 4));
	}

	[Fact]
	public void Chunk_SharesBorderTilesWithNeighbors()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 2 };
		var map = new WorldMap(parameters, 33, 33);
		var topLeft = map.GetChunk(0, 0);
		var topRight = map.GetChunk(1, 0);
		var bottomLeft = map.GetChunk(0, 1);

		Assert.Equal(2, map.ChunksPerRow);
		Assert.Equal(2, map.ChunksPerColumn);
		Assert.Equal(4, map.ChunkCount);
		Assert.Equal(4f, map.SpacingMeters);

		Assert.Same(map[16, 0], topLeft[16, 0]);
		Assert.Same(map[16, 0], topRight[0, 0]);
		Assert.Same(topLeft[16, 0], topRight[0, 0]);
		Assert.Same(map[0, 16], topLeft[0, 16]);
		Assert.Same(map[0, 16], bottomLeft[0, 0]);

		Assert.Equal(0f, topLeft.OriginWorldX);
		Assert.Equal(0f, topLeft.OriginWorldY);
		Assert.Equal(64f, topLeft.WorldWidthMeters);
		Assert.Equal(64f, topLeft.WorldHeightMeters);
		Assert.Equal(64f, topRight.OriginWorldX);
		Assert.Equal(64f, bottomLeft.OriginWorldY);

		topLeft[16, 16].Height = 0.75f;
		Assert.Equal(0.75f, map[16, 16].Height);
		Assert.Equal(17 * 17, topLeft.Tiles.Count());
	}

	[Fact]
	public void GetChunkAt_MapsSamplesToChunks()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 4 });

		Assert.Same(map.GetChunk(0, 0), map.GetChunkAt(0, 0));
		Assert.Same(map.GetChunk(0, 0), map.GetChunkAt(15, 15));
		Assert.Same(map.GetChunk(1, 0), map.GetChunkAt(16, 0));
		Assert.Same(map.GetChunk(2, 2), map.GetChunkAt(32, 32));
		Assert.Same(map.GetChunk(3, 3), map.GetChunkAt(64, 64));

		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetChunkAt(-1, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetChunkAt(65, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => map.GetChunkAt(0, 65));
	}

	[Fact]
	public void CustomSmallMap_HasSinglePartialChunk()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = WorldTestHelpers.CreateMap(parameters, 3, 2, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f);

		Assert.Equal(1, map.ChunksPerRow);
		Assert.Equal(1, map.ChunksPerColumn);
		Assert.Equal(1, map.ChunkCount);

		var chunk = map.GetChunk(0, 0);
		Assert.Equal(3, chunk.Width);
		Assert.Equal(2, chunk.Height);
		Assert.Equal(6, chunk.SampleCount);

		for (var y = 0; y < 2; y++)
		for (var x = 0; x < 3; x++)
			Assert.Same(map[x, y], chunk[x, y]);

		var chunkTiles = chunk.Tiles.ToList();
		Assert.Equal(6, chunkTiles.Count);
		for (var i = 0; i < chunkTiles.Count; i++)
			Assert.Same(map.Tiles[i], chunkTiles[i]);

		Assert.True(chunk.ContainsSample(0, 0));
		Assert.True(chunk.ContainsSample(2, 1));
		Assert.False(chunk.ContainsSample(3, 0));
		Assert.False(chunk.ContainsSample(0, 2));
		Assert.Throws<ArgumentOutOfRangeException>(() => chunk[3, 0]);
		Assert.Throws<ArgumentOutOfRangeException>(() => chunk[0, 2]);
	}

	[Fact]
	public void PartialRightEdgeChunk_HasReducedWidth()
	{
		var parameters = new WorldParameters { Seed = 1, Size = 1 };
		var map = new WorldMap(parameters, 18, 17);

		Assert.Equal(2, map.ChunksPerRow);
		Assert.Equal(1, map.ChunksPerColumn);
		Assert.Equal(2, map.ChunkCount);

		var left = map.GetChunk(0, 0);
		var right = map.GetChunk(1, 0);
		Assert.Equal(17, left.Width);
		Assert.Equal(17, left.Height);
		Assert.Equal(16, right.OriginX);
		Assert.Equal(2, right.Width);
		Assert.Equal(17, right.Height);
		Assert.Same(right, map.GetChunkAt(17, 0));
	}

	[Fact]
	public void Chunk_Tiles_EnumerateRowMajor()
	{
		var map = new WorldMap(new WorldParameters { Seed = 1, Size = 2 }, 33, 33);
		var chunk = map.GetChunk(0, 0);
		var tiles = chunk.Tiles.ToList();

		Assert.Equal(289, tiles.Count);
		Assert.Same(map[0, 0], tiles[0]);
		Assert.Same(map[16, 0], tiles[16]);
		Assert.Same(map[0, 1], tiles[17]);
		Assert.Same(map[16, 16], tiles[288]);
	}
}
