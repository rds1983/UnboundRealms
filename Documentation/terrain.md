# Terrain

`Rendering/Landscape/Terrain.cs`, `TerrainPatch.cs`, and `Rendering/Scene.cs` implement the terrain geometry model. The patch/LOD/skirt design is adapted from GPlayEngine's `Terrain` /
`TerrainPatch` / `HeightField` implementation (Apache-2.0; see `Licenses/libraries.md`) to our
`WorldMap`, MonoGame renderer, and shader. The main change from the original is that meshes are
indexed **triangle lists** instead of degenerate-stitched triangle strips. LOD selection is
adapted from Nursia's `LevelOfDetailNode.CalculateScreenSpaceSize` (MIT; see
`Licenses/libraries.md`) instead of GPlayEngine's projected screen area. `TerrainPatch` owns
mesh generation, the per-patch LOD array, and LOD selection.

## World Coordinates

For heightfield sample `(sampleX, sampleZ)`:

- `X = sampleX * Constants.TileSizeMeters` (4 m)
- `Z = sampleZ * Constants.TileSizeMeters`
- `Y = Tile.Height * WorldParameters.Elevation` (meters)
- `UV = (X / Constants.TexturePeriodMeters, Z / Constants.TexturePeriodMeters)` (world-tiled texture coordinates, 64 m period)

## Patches

`Terrain` partitions the heightfield into a uniform grid of square patches on shared sample
indices. Defaults live on `Terrain`:

- `DefaultPatchSize = 32` quads (128 m at 4 m sample spacing; a partial edge patch is created
  when the map span is not divisible by the patch size).
- `DefaultDetailLevels = 3` → LOD steps `1, 2, 4` samples (`step = 1 << level`).
- `DefaultSkirtScale = 0.1` — skirt depth is a fraction of the terrain elevation (12 m at the
  default 120 m elevation).

Each patch owns inclusive sample bounds `(SampleX1, SampleZ1) .. (SampleX2, SampleZ2)`.
Because neighbouring patches share the same edge samples, meshes at different LOD always land
on the same X/Z coordinates along the shared edge; the only difference is how densely that edge
is tessellated. The resulting vertical gap (crack) is filled by skirts.

`TerrainPatch.Bounds` is the patch's base-LOD world AABB computed directly from its height
samples (skirt vertices are excluded). `Terrain.Bounds` merges all patch bounds.

Each `TerrainPatch` also owns its LOD array: `Terrain.GenerateLods()` calls
`TerrainPatch.GenerateLods(map)`, which builds each level's vertex/index data and uploads it to
a `DrModelMeshPart` (using the ambient `UR.GraphicsDevice`) stored in `Lods` (indexed by LOD
level). A patch selects its own LOD via `SelectLod(Camera)` (using `DetailLevels`) and returns
the matching part from `SelectMeshPart(Camera)` / `GetMeshPart(level)`. Patches do not keep a
`WorldMap` reference; the map is passed into `GenerateLods`/`GenerateMeshData`. `Dispose`
releases all of the patch's vertex/index buffers.

## Mesh Generation

`TerrainPatch.GenerateMeshData(map, int level)` builds one patch LOD (used by `GenerateLods`
and the tests; it returns `Step`, `Columns`, `Rows`, `HasSkirt`, `Vertices`, and `Indices`):

### Vertices

The vertex grid walks the patch from `x1` to `x2` and `z1` to `z2` in `step`-sized increments,
always forcing the final step to land on `x2` / `z2` so coarse meshes still touch the patch
edges (and the shared edge samples of neighbours).

When skirts are enabled (`SkirtScale > 0`) the grid gains a duplicate ring around its border:
the loop emits a skirt copy before `x1` and after `x2` (and likewise along Z), so `Columns` and
`Rows` include two extra rows/columns. Skirt vertices keep the same X/Z, normal, and UV as
their border sample but have Y lowered by `SkirtScale * Elevation`. Because the ring is part of
the regular grid, the normal triangle-list loop automatically builds all four skirt walls (the
four corner cells are degenerate and contribute no area). Bounds never include the lowered
skirt ring.

- Vertex format: `VertexPositionNormalTexture` (`Position`, `Normal`, `TextureCoordinate`).
- Normals come from the heightfield gradient using fixed full-resolution neighbours (clamped at
  map borders): `normal = normalize(-dH/dx, 1, -dH/dz)` in world units. Using fixed neighbours
  instead of the LOD step keeps normals and lighting continuous across patch/LOD boundaries.

### Indices

Indices are 32-bit `int[]` forming a triangle list: two triangles per grid quad, six indices
per quad, in row-major order (`row * Columns + col`). Winding matches MonoGame's
`CullCounterClockwise` front face:

- `(topLeft, topRight, bottomRight)`
- `(topLeft, bottomRight, bottomLeft)`

Topology for a full 32-quad patch:

| Level | Step | Base grid | Grid with skirt | Vertices | Triangles |
|---|---|---|---|---|---|
| 0 | 1 | 33 × 33 | 35 × 35 | 1225 | 1156 |
| 1 | 2 | 17 × 17 | 19 × 19 | 361 | 324 |
| 2 | 4 | 9 × 9 | 11 × 11 | 121 | 100 |

`GenerateMeshData` returns `(Step, Columns, Rows, HasSkirt, Vertices, Indices)`; each generated
LOD is stored as a `DrModelMeshPart` in the patch's `Lods` array.

## LOD Selection

`TerrainPatch.SelectLod(BoundingBox bounds, Vector3 cameraPosition, float fieldOfView, int detailLevels)`
adapts Nursia's `LevelOfDetailNode.CalculateScreenSpaceSize`:

1. Compute the patch bounds radius `radius = (Max - Min).Length() / 2` and center.
2. `distance = Vector3.Distance(center, cameraPosition)`; if it is zero, return `0`.
3. `screenSpaceSize = radius / distance / tan(fieldOfView / 2)`.
4. Walk levels from coarsest to finest and return the first level whose threshold
   `LodLevelSize^(level+1)` (with `LodLevelSize = 0.5`, i.e. `0.5, 0.25, 0.125, ...`) is at least
   `screenSpaceSize`; otherwise return `0`.

`TerrainPatch.SelectLod(Camera camera)` uses `camera.ViewPosition` and `camera.FieldOfView`.
With one detail level, the result is always `0`.

`Scene` calls the selector once per patch per frame and draws the pre-generated GPU mesh part for
the selected level. When `DebugSettings.ShowTerrainLods` is enabled, each patch's effect tint is
set from the LOD level (green LOD 0, yellow LOD 1, orange LOD 2, magenta LOD 3, cyan LOD 4+).

## Height Sampling

`Terrain.GetHeight(float x, float z)` returns the world-space surface height at an X/Z position
using clamped bilinear interpolation between neighbouring heightfield samples (adapted from
GPlayEngine's `Terrain::getHeight` / `HeightField::getHeight`). Map-click travel currently
still places the camera from exact tile heights, which match this sampling at sample positions.

## Sky and Sun

`SkyEffect` (`Rendering/Sky/SkyEffect.cs`) renders a full-screen procedural sky before the
terrain (`Renderer.DrawFullScreen`) with a vertical zenith-to-horizon gradient, ground fade below
the horizon, horizon haze, sun halo, and soft sun disc. `Scene` shares its `SunDirection` and
`SunColor` with `TerrainEffect` so terrain lighting matches the visible sun; `AmbientColor` and
sky colors are configurable through `Scene` / `SkyEffect`. See [rendering.md](rendering.md).

## Terrain Shader

`UnboundRealms/Effects/Terrain.fx` is compiled for MonoGame OpenGL with `efscriptgen` +
`mgfxc`:

```bash
dotnet efscriptgen UnboundRealms/Effects
UnboundRealms\Effects\MonoGameOGL\compile_all.bat
```

This produces `Effects/MonoGameOGL/bin/Terrain.efb` (and `Sky.efb`), copied to the build output by the csproj.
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
- **Debug tint**: the lit color is blended toward `cTint.rgb` by `cTint.a` (`lerp(color, cTint.rgb,
  cTint.a)`); `cTint.a = 0` leaves shading unchanged, while `DebugSettings.ShowTerrainLods`
  (`--show-terrain-lods`) sets a per-LOD tint in `Scene`.

Effect parameters: `cViewProjection`, `cSunDirection`, `cSunColor`, `cAmbientColor`,
`cSplatParams`, `cDetailTiling`, `cTint`, `SplatMap`, `GrassMap`, `RockMap`, `SnowMap`, `SandMap`.

## Splat Map and Material Mapping

`TerrainSplatMapBuilder` (`Rendering/Landscape/TerrainSplatMapBuilder.cs`) generates RGBA splat
weights (`R` = grass, `G` = rock, `B` = snow, `A` = sand) from terrain data rather than
`Tile.MapTile` colors. Each `TerrainPatch` owns its own splat texture (`SplatTexture`) created
alongside its LOD meshes: 1 texel per metre, clamped to 32–128 texels (so a 128 m full patch
gets 128×128, keeping the 4 km default world's 1024 patches within a reasonable GPU memory
budget), with `SplatParams` storing the transform mapping world XZ into the patch's local
texture UV; and `Scene` binds the patch's splat through `TerrainEffect.SetSplat` before drawing
it. Patch texels sample continuous world positions with
edge texels exactly on the patch borders, so adjacent patches match along shared edges.

Weights combine all tile data rather than a single tile-type lookup:

- **Water bodies** — frozen water (`Tile.Temperature < Constants.FreezingTemperature`), `BiomeType.Ice`,
  and `Snow`/`Ice` map tiles paint frozen snow; `Ocean`/`Lake`/`Pond` bodies and
  `DeepWater`/`Water`/`Lake` tiles otherwise paint sand beds.
- **Biome** — provides the land material base: forests/grassland favor grass, desert favors
  sand, savanna mixes grass/sand, tundra mixes grass/sand/snow, and boreal/ice biomes shift
  toward snow; the map tile classification (`Forest`, `Grassland`, `Hill`, `Mountain`,
  `Desert`, `Tundra`) further refines that base.
- **Height** — low land near `WaterLevel` blends toward shoreline sand, while high altitude
  blends toward snow with an amount scaled by how cold the tile is.
- **Temperature** — `Tile.Temperature` is used directly: polar temperatures blend every surface
  (low, high, sloped, or water bed) toward snow, while warmer areas scale out of forced snow.
- **Slope** — the heightfield gradient (meters/meter) exposes rock on steep terrain last, so
  cliffs stay rocky even near the shore or snow line.
- **Smoothing** — raw per-tile weights are blended across a 3×3 tile neighborhood before each
  patch evaluates them bilinearly in world space, producing gradual multi-tile transitions
  instead of one-cell material jumps. Adjacent patches still share identical edge values.

The sampled weights are modulated with seeded noise:

- **Multiplicative modulation**: macro (~40 m) and detail (~6 m) noise shifts the channel
  balance (favoring grass/snow or rock/sand) inside each tile.
- **Noise accents**: detail noise adds rock/dirt patches to grass and desert, grass patches to
  rock, and exposed rock patches to snow, so single-material tiles are not flat.
- **Water surfaces**: water tiles stay sand beds without accents.
- Channels are clamped and normalized to sum to one.

Material textures live in `UnboundRealms/Assets/Textures/`: `terrain_grass.png`,
`terrain_rock.png`, `terrain_snow.png`, `terrain_sand.png` (128×128 RGBA, RGB color + alpha
height). They are agent-generated periodic procedural patterns (sine/cosine FBM layers; no
external source). `TextureAssetLoader` decodes them with StbImageSharp.

## Scene and View Switching

`TerrainEffect` (`Rendering/Landscape/TerrainEffect.cs`, a `BaseEffect`) inherits the compiled `Terrain`
effect, owns the four material textures, binds each patch's splat texture/params through
`SetSplat`, and updates all terrain shader parameters on demand in `OnApply` (with
`cViewProjection` updated when the camera changes); `CompiledEffectLoader` loads
`Effects/MonoGameOGL/bin/Terrain.efb`.

`Scene` (`Rendering/Scene.cs`) is the high-level scene renderer (currently sky, terrain, and
water; later visual objects are added here). It owns the `SkyEffect`, `TerrainEffect`, and the
per-body water surfaces ([water.md](water.md)), draws the sky before the terrain and water after it, calls
`Terrain.GenerateLods` on
startup so each `TerrainPatch` generates its array of GPU `DrModelMeshPart` LOD levels (vertex
buffer, 32-bit index buffer, triangle-list primitive type, bounding sphere from the patch base
bounds excluding skirts), then each frame asks each patch for its camera-selected part
(`patch.SelectMeshPart(camera)`) and draws it through
`Renderer.DrawMeshPart(part, Matrix.Identity, _effect)` (frustum culling, device state, matrix
upload, effect application, and statistics live in `Renderer`; see
[rendering.md](rendering.md)). `Dispose` disposes the terrain (all patch LOD buffers) and the
effect. Sun direction/color, ambient light, and detail tiling are properties on `TerrainEffect`
with the previous values as defaults.

`UnboundRealmsGame` shows the main menu first (see [interface.md](interface.md)); choosing a world
opens the 2D map viewer, clicking a map tile enters the 3D terrain view at that location, `M`
returns to the map, and `Tab` toggles between the views. Passing `--terrain`
on the command line quick-starts the default world directly in the 3D terrain view (used for
screenshots/verification); `--draw-bounding-spheres` enables wireframe patch bounding-sphere
debug drawing. Camera controls: `WASD`, `E`/`Space` and `Q`/`Ctrl` (free-fly),
`Shift` (fast), arrow keys (rotate), right mouse (look), `F1` (cycle camera mode), `F2` (toggle
debug overlay).

![Terrain rendering](Images/terrain-view.png)
