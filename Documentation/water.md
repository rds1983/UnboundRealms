# Water

`Rendering/Water/` renders one water surface per water body. `World/WaterBodyGenerator.cs` and
`World/LakeGenerator.cs` provide the body data on the `WorldMap`; `Scene` owns a `WaterSurface`
per body, draws them after the terrain, and shares one `WaterEffect` (with per-body settings)
and one sun direction/color with the sky and terrain.

## Water Bodies

Each water body is a `WaterBody` (`World/WaterBody.cs`) with a
`Kind` (`Lake`, `Pond`, or `Ocean`), `SurfaceLevel` (normalized 0..1), `SampleCount`, inclusive
sample bounds (`MinX/MinY/MaxX/MaxY`), and an optional `Name` for lakes. `Tile.WaterBody`
references the owning body directly for inland water and ocean cells (`Tile.IsLake`/`IsPond`/
`IsInlandWater`); land and river tiles have `null`.

- **Lakes and ponds** — `LakeBasinShaper` first carves seeded large basins into the heightmap
  (see [world-generation.md](world-generation.md)); `LakeGenerator` then creates one
  `WaterBody` per detected depression, classified as `Lake` (`≥ 20000 m²`) or `Pond`
  (`≥ 4000 m²`) by physical area, at the basin's spill surface, and assigns it to each tile.
- **Ocean** — `WaterBodyGenerator` creates a single `Ocean` body at the global
  `WorldParameters.WaterLevel` when any non-inland-water tile has `Height <= WaterLevel`, and
  assigns it to those ocean-level tiles.
- Lake/pond bodies are created first, followed by the ocean body. Bodies are exposed through
  `WorldMap.WaterBodies`, `WaterBodyCount`, `LakeCount`, `PondCount`, and `GetWaterBody(id)`.

Rivers do not have water surfaces yet; they are handled by the future waterfall/flow work.

## Surface Geometry

`WaterSurface` (`Rendering/Water/WaterSurface.cs`) represents one water body at
`Body.SurfaceLevel * Elevation`. On `GenerateMesh` it calls `WaterMeshBuilder.Build(map, body)`,
which produces world-space `VertexPositionNormalTexture` vertices and 32-bit indices for a flat
mesh at the body's surface height, then uploads a `DrModelMeshPart` with a bounding sphere for
frustum culling. `Scene` draws the mesh with `Matrix.Identity`.

`WaterMeshBuilder` (`Rendering/Water/WaterMeshBuilder.cs`) walks grid cells in the body's bounds
expanded by one cell; a cell belongs to the body if any of its four corner samples satisfies
`body.Contains(tile)` (reference equality with `Tile.WaterBody`). Consecutive cells in each row
are merged into spans and emitted as one flat quad per span with the same winding as terrain
(`TL, TR, BR, BL`), normal `+Y`. Extending one cell past the body's samples lets the terrain
depth buffer hide water outside the basin, while the depth-based shoreline fade shapes the
visible edge. Because lake and ocean samples are never 8-adjacent, bodies do not share cells
and their meshes do not overlap, even when lakes sit at different surface levels.

## Water Body Settings

`WaterBodySettings` (`Rendering/Water/WaterBodySettings.cs`) stores appearance per body:
`NormalMap` (`WaterNormalMap.Lake` or `WaterNormalMap.Ocean`), `WaterTint`, `WaterColor`,
`MurkinessStart`, `MurkinessFactor`, `WaveStrength`, `SpecularPower`, and `NormalTiling`.
`WaterBodySettings.CreateDefault(map, body)` returns a fresh instance for each body:

- **Ocean preset** — `Ocean` normal map, `WaveStrength = 1.0`, `NormalTiling = 0.09` (larger
  swells), tint `0.85/0.93/0.97`, deep color `0.06/0.25/0.33`, murkiness `1`/`8`, specular `128`.
- **Lake preset** — `Lake` normal map, `WaveStrength = 0.55`, `NormalTiling = 0.16` (calmer,
  smaller ripples), clearer tint `0.86/0.95/0.92`, deep color `0.05/0.22/0.24`, same murkiness
  and specular defaults.
- **Pond preset** — `Lake` normal map, `WaveStrength = 0.35`, `NormalTiling = 0.20`, shallow
  `MurkinessStart = 0.5`, clearer greenish tint `0.88/0.94/0.90` and deep color `0.07/0.20/0.19`.
- Lake and pond presets get subtle deterministic variation per body (stable hash of the world
  seed and body id jittering tint/color, wave strength, normal tiling, and murkiness); the ocean
  preset stays fixed, and each body owns a separate settings instance.

## Scene Depth Buffer

`Rendering/Depth/SceneDepthBuffer.cs` owns a reusable screen-sized `RenderTarget2D`
(`SurfaceFormat.Single` + `Depth24`) and a `DepthEffect`. Each frame `Scene.Draw` renders the
terrain patches into it using `Depth.fx`, which writes projected (clip-space) depth
`clip.z / clip.w` into the red channel, then passes the target to
`WaterEffect.SetSceneDepth`. The render target is recreated if the viewport size changes. The
depth capture runs through `Renderer.BeginRenderTargetPass`/`EndRenderTargetPass`, which restore
the backbuffer viewport and device defaults afterward and exclude the auxiliary draws from frame
stats and debug overlays.

`DepthViewEffect`/`DepthView.fx` show that buffer full-screen in the debug overlay's Depth Buffer
render mode; since the stored value is projected depth, the view linearizes it with the camera
near/far planes before displaying a near-bright distance falloff.

## Screen Buffer and Refraction Map

To make the water see the scene beneath it, `Scene.Draw` renders the opaque scene (full-screen
sky + terrain) into a screen-sized off-screen color target
(`SurfaceFormat.Color`, `Depth24`, `RenderTargetUsage.PreserveContents`). The color is copied into
a separate `_screenMap` target with `BlitEffect`/`Effects/Blit.fx` so the water shader can sample
the opaque scene while drawing into the preserved screen target (sampling the target being drawn
to would be a feedback loop). Both targets are recreated when the viewport size changes. The water
pass binds the screen target again with `clear: false` to keep the opaque color and depth buffer
(depth testing still hides water behind terrain), then the composed screen target is presented to
the backbuffer with the same `BlitEffect`. The debug overlay's `Screen Buffer` render type shows
this off-screen opaque scene buffer (sky + terrain before the water pass) full-screen.

## Water Shader

`Effects/Water.fx` is compiled for MonoGame OpenGL with `efscriptgen` + `mgfxc` (generated
`compile_Water.bat` / `compile_all.bat`), producing `Effects/MonoGameOGL/bin/Water.efb`.

- **World transform**: the vertex shader transforms the water mesh by `cWorld` (passed from
  `WaterEffect.World`) before `cViewProjection`, and passes the world position to the pixel
  shader.
- **Animated normals**: the pixel shader samples the body's tileable normal map (`NormalMap`) —
  `Assets/Textures/water_lake_normal.png` or `Assets/Textures/water_ocean_normal.png`, both
  512×512 with R = world X, G = world Z, B = up — at the world XZ position scaled by
  `cNormalTiling`. Two scrolling layers — the second rotated 90° and scaled 1.37× — are summed to
  hide texture repetition and form crossing ripples; `cTime` moves the layers and
  `cWaveStrength` scales their tilt before the normal is remapped onto the XZ plane for Fresnel
  and reflection.
- **Refraction/transparency** (adapted from Nursia's `Water.fx`): the pixel shader samples
  `ScreenMap` (the opaque scene copied before the water pass) at the water pixel's screen UV and
  multiplies it by `cWaterTint`.
- **Murkiness** (Nursia's `MurkinessStart`/`MurkinessFactor` parameters): deeper water absorbs
  the refracted scene and fades into the opaque deep-water color `cWaterColor`
  (`murkiness = 1 - saturate(exp((waterDepth - cMurkinessStart) * -(cMurkinessFactor / 10)))`,
  `refractColor = lerp(refractColor, cWaterColor, murkiness)`). The per-body settings keep the
  lakebed visible in the shallows and fade deep water to an opaque Skyrim-style blue; setting
  `MurkinessFactor` to 0 disables the fade (fully clear water).
- **Fresnel**: Schlick Fresnel (`0.02 + 0.98 * (1 - N·V)^5`) blends the refracted/murky color
  toward the reflected sky at grazing angles.
- **Shoreline transition** (adapted from Nursia's `Water.fx`): the vertex shader stores the
  clip-space position (`PosCopy`) and the screen-space UV pre-multiplied by clip `w`
  (`ScreenPos`); the pixel shader divides by the interpolated `w`, which keeps the lookups exact
  across each water quad. It samples `SceneDepthMap` (projected terrain depth) and
  linearizes both the terrain distance (`Edge(sceneDepth)`) and the water surface distance
  (`Edge(PosCopy.z / PosCopy.w)`) with `cNearPlane`/`cFarPlane`. Their difference is the
  view-space water depth; the shader outputs
  `alpha = clamp(waterDepth / cEdgeFactor, 0, 1)`, so water fades in smoothly over
  `cEdgeFactor` metres of depth near the shore instead of ending at a hard edge. `WaterEffect`
  sets `BaseEffect.BlendState = BlendState.NonPremultiplied`, which blends the straight-alpha
  output as `src * alpha + dst * (1 - alpha)` so the terrain beneath shows through in shallow
  water.

`WaterEffect` inherits `BaseEffect`, caches its `EffectParameter` references, and keeps the
shared properties `SunDirection`, `SunColor`, `SkyHorizonColor`, `SkyZenithColor`, `EdgeFactor`,
`Time`, `SetSceneDepth(texture)`, and `SetScreenMap(texture)`. It loads both normal maps
(`water_lake_normal.png` and `water_ocean_normal.png`), and `ApplySettings(WaterBodySettings)`
copies a body's settings and selects its normal texture before `Scene` draws that body. It updates
`cWorld`, `cViewProjection`, `cCameraPosition`, `cNearPlane`, and `cFarPlane` when the camera or
world transform changes.

## Timing

`UnboundRealmsGame.Draw` passes `gameTime.TotalGameTime.TotalSeconds` to `Scene.Draw(camera,
elapsedSeconds)`, which sets `WaterEffect.Time` each frame to animate the ripples.
