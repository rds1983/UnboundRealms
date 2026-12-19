# Terrain Meshing

`Rendering/TerrainMeshGenerator.cs`, `TerrainMesh.cs`, and `TerrainLod.cs` turn a `WorldMap`
chunk (a `WorldChunk` view, 17×17 samples including shared borders) into CPU mesh data.

## World Coordinates

For sample `(sampleX, sampleY)`:

- `X = sampleX * WorldMap.SpacingMeters` (4 m for standard maps)
- `Z = sampleY * WorldMap.SpacingMeters`
- `Y = Tile.Height * WorldParameters.Elevation` (meters)
- `UV = (X / ChunkSizeMeters, Z / ChunkSizeMeters)` (world-tiled texture coordinates, 64 m period)

## LOD Levels

| LOD | Sample step | Standard chunk grid | Vertices | Triangles |
|---|---|---|---|---|
| `L0` | 1 | 17 × 17 | 289 | 512 |
| `L1` | 2 | 9 × 9 | 81 | 128 |
| `L2` | 4 | 5 × 5 | 25 | 32 |
| `L3` | 8 | 3 × 3 | 9 | 8 |

Partial edge chunks always include the final edge sample even when the span is not divisible
by the step (`SampleOffsetsX` / `SampleOffsetsY` record the offsets).

## Vertices and Indices

- Vertex format: `VertexPositionNormalTexture` (`Position`, `Normal`, `TextureCoordinate`).
- Normals are computed from the heightfield gradient using neighboring map samples (clamped /
  one-sided at map borders):
  `normal = normalize(-dH/dx, 1, -dH/dz)` where derivatives are in world meters/meter.
- Indexing is row-major (`row * Columns + col`) with `ushort` indices. Each quad emits two
  triangles with upward right-handed winding:
  `(topLeft, bottomLeft, bottomRight)` and `(topLeft, bottomRight, topRight)`.

## API

`TerrainMeshGenerator.Generate(WorldMap, WorldChunk, TerrainLod lod = TerrainLod.L0)` returns a
`TerrainMesh` with `Chunk`, `Lod`, `Step`, `SampleOffsetsX/Y`, `Columns`, `Rows`,
`Vertices`, `Indices`, `VertexCount`, `IndexCount`, and `TriangleCount`.

LOD selection:

- `SelectLod(float distanceMeters)` — `L0` < 96 m, `L1` < 192 m, `L2` < 384 m, else `L3`.
- `SelectLod(WorldChunk, Vector3 cameraPosition)` — horizontal distance from the camera to the
  chunk's XZ bounds.

Chunks at different LOD levels form independent grids; LOD seam stitching and GPU buffers are
later work. The 3D terrain shader/renderer consumes `TerrainMesh` next.
