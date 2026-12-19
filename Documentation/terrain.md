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

| LOD | Sample step | Standard chunk grid | Base vertices | Base triangles | Skirt vertices | Skirt triangles |
|---|---|---|---|---|---|---|
| `L0` | 1 | 17 × 17 | 289 | 512 | 68 | 128 |
| `L1` | 2 | 9 × 9 | 81 | 128 | 36 | 64 |
| `L2` | 4 | 5 × 5 | 25 | 32 | 20 | 32 |
| `L3` | 8 | 3 × 3 | 9 | 8 | 12 | 16 |

Partial edge chunks always include the final edge sample even when the span is not divisible
by the step (`SampleOffsetsX` / `SampleOffsetsY` record the offsets).

## Skirts

Every chunk mesh includes a 16 m skirt (`TerrainMeshGenerator.SkirtDepthMeters`) around all four
edges. The border vertices of each edge are duplicated with Y lowered by the skirt depth while
keeping the edge vertex's normal and texture coordinate. Skirt strips are appended after the base
terrain indices with outward-facing winding, so the vertical faces close LOD cracks between
neighbouring chunks rendered at different resolutions.

## Vertices and Indices

- Vertex format: `VertexPositionNormalTexture` (`Position`, `Normal`, `TextureCoordinate`).
- Normals are computed from the heightfield gradient using neighboring map samples (clamped /
  one-sided at map borders):
  `normal = normalize(-dH/dx, 1, -dH/dz)` where derivatives are in world meters/meter.
- Indexing is row-major (`row * Columns + col`) with `int` indices. Each quad emits two
  triangles in front-face winding order for MonoGame's default rasterizer:
  `(topLeft, topRight, bottomRight)` and `(topLeft, bottomRight, bottomLeft)`.

## API

`TerrainMeshGenerator.Generate(WorldMap, WorldChunk, TerrainLod lod = TerrainLod.L0)` returns a
`TerrainMesh` with `Chunk`, `Lod`, `Step`, `SampleOffsetsX/Y`, `Columns`, `Rows`,
`BaseVertexCount`, `BaseTriangleCount`, `SkirtVertexCount`, `SkirtTriangleCount`,
`Vertices`, `Indices`, `VertexCount`, `IndexCount`, and `TriangleCount`.

LOD selection:

- `SelectLod(float distanceMeters)` — `L0` < 96 m, `L1` < 192 m, `L2` < 384 m, else `L3`.
- `SelectLod(WorldChunk, Vector3 cameraPosition)` — horizontal distance from the camera to the
  chunk's XZ bounds.

Chunks at different LOD levels form independent grids; edge skirts hide the resulting seams.

## Terrain Shader

`UnboundRealmsSharp/Effects/Terrain.fx` is compiled for MonoGame OpenGL with `efscriptgen` +
`mgfxc`:

```bash
dotnet efscriptgen UnboundRealmsSharp/Effects
UnboundRealmsSharp\Effects\MonoGameOGL\compile_Terrain.bat
```

This produces `Effects/MonoGameOGL/bin/Terrain.efb`, copied to the build output by the csproj.
Generated `Effects/MonoGameOGL/`, `Effects/MonoGameDX11/`, and `Effects/FNA/` folders are
git-ignored.

Shader pipeline (forward rendering):

- **Vertex shader** transforms world-space positions with `cViewProjection` and passes world
  position, world normal, and texture coordinates.
- **Pixel shader** samples `SplatMap` at world XZ (`splatUV = WorldPos.xz * cSplatParams.xy +
  cSplatParams.zw`) and the four detail textures at `TexCoord * cDetailTiling`.
- **Height-blended splat weights**: each splat channel is scaled by its material texture's alpha
  height channel (`0.75 + 0.5 * alpha`) and normalized, blending grass, rock, snow, and sand in
  the transition zones.
- **Lighting**: `ambient + sunColor * saturate(dot(normal, normalize(cSunDirection)))`.

Effect parameters: `cViewProjection`, `cSunDirection`, `cSunColor`, `cAmbientColor`,
`cSplatParams`, `cDetailTiling`, `SplatMap`, `GrassMap`, `RockMap`, `SnowMap`, `SandMap`.

## Splat Map and Material Mapping

`TerrainSplatMapBuilder` (`Rendering/TerrainSplatMapBuilder.cs`) generates an RGBA splat map
from `Tile.MapTile`: `R` = grass, `G` = rock, `B` = snow, `A` = sand.

| Map tile | Grass | Rock | Snow | Sand |
|---|---|---|---|---|
| Forest, Grassland | 1 | 0 | 0 | 0 |
| Hill | 0.5 | 0.5 | 0 | 0 |
| Mountain | 0 | 1 | 0 | 0 |
| Snow, Ice | 0 | 0 | 1 | 0 |
| Tundra | 0.6 | 0 | 0 | 0.4 |
| Desert | 0 | 0 | 0 | 1 |
| DeepWater, Water, Lake, River, Waterfall | 0 | 0 | 0 | 1 |

Material textures live in `UnboundRealmsSharp/Assets/Textures/`: `terrain_grass.png`,
`terrain_rock.png`, `terrain_snow.png`, `terrain_sand.png` (128×128 RGBA, RGB color + alpha
height). They are agent-generated periodic procedural patterns (sine/cosine FBM layers; no
external source). `TextureAssetLoader` decodes them with StbImageSharp.

## Terrain Renderer and View Switching

`TerrainEffect` (`Rendering/TerrainEffect.cs`, a `BaseEffect`) inherits the compiled `Terrain`
effect, owns the splat texture and the four material textures, and updates all terrain shader
parameters on demand in `OnApply` (with `cViewProjection` updated when its matrices change);
`CompiledEffectLoader` loads `Effects/MonoGameOGL/bin/Terrain.efb`.

`TerrainRenderer` (`Rendering/TerrainRenderer.cs`) is a high-level scene renderer: it owns the
`TerrainEffect` and converts each `TerrainMesh` into a GPU `DrModelMeshPart` (vertex/index
buffers + bounding sphere, cached directly per chunk+LOD), selects LODs from the camera
(`TerrainMeshGenerator.SelectLod(chunk, camera.ViewPosition)`), and draws parts through
`Renderer.DrawMeshPart(part, Matrix.Identity, _effect)` (frustum culling, device state, matrix
upload, effect application, and statistics live in `Renderer`; see [rendering.md](rendering.md)).
Sun direction/color, ambient light, and detail tiling are properties on `TerrainEffect` with
the previous values as defaults.

`UnboundRealmsGame` starts in the 2D map view; clicking a map tile enters the 3D terrain view at
that location, `M` returns to the map, and `Tab` toggles between the views. Passing `--terrain`
on the command line starts directly in the 3D terrain view (used for
screenshots/verification). Camera controls: `WASD`, `E`/`Space` and `Q`/`Ctrl` (free-fly),
`Shift` (fast), arrow keys (rotate), right mouse (look), `F1` (cycle camera mode), `F2` (toggle
debug overlay).

![Terrain rendering](Images/terrain-view.png)

