# Rendering

## Application Singletons

`UR` (`UnboundRealmsSharp/UR.cs`) is a static class holding application-wide singleton services
so methods that need them do not have to take them as parameters. `UnboundRealmsGame.LoadContent`
initializes `UR.GraphicsDevice = GraphicsDevice`; renderer, effect, texture/material, map-texture,
and terrain LOD generation code read `UR.GraphicsDevice` instead of receiving a device argument.
Accessing an uninitialized singleton throws `InvalidOperationException`.

## Renderer

`Rendering/Renderer.cs` is the low-level 3D GPU service, driven by our own custom effects
(`BaseEffect` subclasses).

Responsibilities:

- **Frame lifecycle** — `BeginFrame(Camera)` saves the device states (blend, depth/stencil,
  rasterizer, sampler 0, scissor), resets statistics, stores the camera, updates the culling
  frustum from `camera.ViewProjection`, and installs the renderer's defaults (opaque blend,
  default depth, counter-clockwise culling, linear wrap sampler, full-viewport scissor to undo
  Myra's UI state). `EndFrame()` restores the saved states. `Clear(color)` requires an open
  frame.
- **Drawing `DrModelMeshPart`s** — `DrawMeshPart(part, transform, effect, cull, bounds)`:
  skips non-drawable parts, frustum-culls the part's `BoundingSphere` (transformed by
  `transform`, optionally overridden by `bounds`), sets the effect's `World`, `View`, and
  `Projection` matrices from the transform and frame camera, applies the effect's passes
  (switching effects as needed), applies an optional `effect.BlendState` for the draw (restoring
  the previous blend state afterward), binds the vertex/index buffers, and calls
  `DrawIndexedPrimitives` with the part's `VertexOffset`, `StartIndex`, and `PrimitiveCount`.
- **Full-screen passes** — `DrawFullScreen(effect)` draws a clip-space full-screen triangle
  (created lazily on the GPU) with depth testing and culling disabled, then restores the
  previous device states. Used by the sky and the `BlitEffect` screen-map copy/present passes; the
  effect receives the frame camera's view/projection and the identity world matrix, and counts as
  one draw call unless inside an auxiliary pass.
- **Render-target passes** — `BeginRenderTargetPass(target, clear, auxiliary)` switches to a
  render target, sets a matching viewport/scissor rectangle, and installs pass defaults (opaque
  blend, default depth, counter-clockwise culling). With `clear` (default) it clears the target
  and, if the target has a depth buffer, depth; `clear: false` preserves existing contents (used
  by the water pass over the preserved screen buffer). Non-auxiliary passes count toward frame
  statistics/debug overlays and honor `DebugSettings.Wireframe`; auxiliary passes (scene depth
  capture, screen-map copy) skip statistics and always use normal culling.
  `EndRenderTargetPass()` restores the saved viewport, scissor rectangle, backbuffer, and device
  defaults.
- **Debug bounding spheres** — when `DebugSettings.DrawBoundingSphere` is true,
  `DrawMeshPart` draws the mesh's transformed bounding sphere right after the mesh using
  `DrawBoundingSphere`: an ordinary MonoGame `BasicEffect` plus a unit wireframe sphere
  (`PrimitiveType.LineList`) created with DigitalRiseModel's
  `MeshPrimitives.CreateSphereLines`, scaled and translated to the sphere.
- **Render statistics** — `DrawCalls` and `Triangles` are counted per frame and reset in
  `BeginFrame`.

`Renderer` stores no effects itself (the debug `BasicEffect` is created lazily only for
bounding-sphere drawing).

Per-frame code avoids heap allocations where practical: `Scene.Draw` iterates patches by index
and `Renderer` iterates effect passes by index. Generic utility classes live under
`UnboundRealmsSharp/Utility/` (`GeometryUtils`, `TextureAssetLoader`, `CompiledEffectLoader`);
`GeometryUtils.Transform(this BoundingBox, Matrix)` reuses a static `Vector3[8]` corner buffer
for allocation-free bounding-box projection.

`DebugSettings` (`UnboundRealmsSharp/DebugSettings.cs`) holds global debug-drawing switches:

- `DrawBoundingSphere` — draw a wireframe bounding sphere after each mesh (checkbox
  "Draw Bounding Spheres" / `--draw-bounding-spheres`).
- `Wireframe` — `BeginFrame` installs a `CullCounterClockwise` rasterizer state with
  `FillMode.WireFrame`, drawing meshes as wireframes (checkbox "Wireframe" / `--wireframe`).
- `ShowTerrainLods` — `Scene` sets `TerrainEffect.Tint` to a per-LOD color (green LOD 0,
  yellow LOD 1, orange LOD 2, magenta LOD 3, cyan LOD 4+, blended 55% into the lit color) so
  LOD boundaries are visible (checkbox "Show Terrain LODs" / `--show-terrain-lods`).

## Effects

`BaseEffect` (`Rendering/BaseEffect.cs`) is an abstract subclass of MonoGame's `Effect`. It
holds the model transform (`World`), an optional `BlendState`, and a `Camera` reference; effects
read camera matrices directly from `Camera` (`Camera.View`, `Camera.ViewProjection`,
`Camera.InverseViewProjection`, etc.). `Camera` caches its basis vectors, view/projection
matrices, and inverse matrices in
nullable fields that are cleared whenever any camera property changes and recomputed on demand;
it also exposes a version counter bumped on each change. When a pass is applied, `EffectPass.Apply`
calls the effect's `OnApply`, so `BaseEffect.OnApply` pushes the matrices via the abstract
`UpdateMatrixParameters()` only when `World` or the camera version differs from the last applied
values. Derived effects can
override `OnApply` to update their own shader parameters on demand, just like stock MonoGame
effects.

`TerrainEffect : BaseEffect` (`Rendering/Landscape/TerrainEffect.cs`) loads the `Terrain` effect bytes via
`CompiledEffectLoader.LoadBytes("Terrain")` (`Effects/MonoGameOGL/bin/Terrain.efb`). It owns the
four material textures, exposes `SunDirection`, `SunColor`, `AmbientColor`, and `DetailTiling`
properties with dirty tracking, pushes `cViewProjection` in `UpdateMatrixParameters`, and pushes
the terrain uniforms/textures in `OnApply` when dirty. `SetSplat(texture, splatParams)` binds the
per-patch splat texture and its world-to-local UV transform for the patch being drawn.

`SkyEffect : BaseEffect` (`Rendering/Sky/SkyEffect.cs`) loads `Effects/MonoGameOGL/bin/Sky.efb`
and renders a procedural sky and sun atmosphere: a zenith-to-horizon vertical gradient, ground
fade below the horizon, horizon haze, a warm scattering glow around the sun, and a soft sun disc
(`SunSize` angular radius in radians). `UpdateMatrixParameters` reads the camera's cached
`Camera.InverseViewProjection` and `Camera.ViewPosition` so the pixel shader reconstructs view
rays for every pixel; exposed color/atmosphere properties are pushed when dirty. `Scene` owns the `SkyEffect` and the `TerrainEffect`, keeps their sun direction/color in
sync (and exposes `Scene.SunDirection`, `Scene.SunColor`, `Scene.AmbientColor`, and `Scene.Sky`),
and draws the sky first via `renderer.DrawFullScreen(_skyEffect)` before the terrain patches.

Both effects resolve their `EffectParameter` references once in the constructor and store them in
fields, so applying a pass never performs linear name lookups through `Effect.Parameters`.

`DepthEffect : BaseEffect` (`Rendering/Depth/DepthEffect.cs`) loads `Depth.fx` and renders
projected (clip-space) depth into the reusable `SceneDepthBuffer` render target.
`DepthViewEffect : BaseEffect` (`Rendering/Depth/DepthViewEffect.cs`) loads `DepthView.fx` and
displays that depth buffer full-screen as a grayscale debug view, linearizing the stored
projected depth with the camera near/far planes (pushed in `UpdateMatrixParameters`).

`WaterEffect : BaseEffect` (`Rendering/Water/WaterEffect.cs`) loads
`Effects/MonoGameOGL/bin/Water.efb` and shades the water surface with animated analytic ripple
normals, Schlick Fresnel, sky reflection, sun specular highlights, Nursia-style depth-based
shoreline alpha blending (`EdgeFactor`), screen-map refraction (`ScreenMap`, `WaterTint`), and
depth-based murkiness (`WaterColor`, `MurkinessStart`, `MurkinessFactor`) for transparency. See
[water.md](water.md).

`BlitEffect : BaseEffect` (`Rendering/BlitEffect.cs`) loads `Effects/MonoGameOGL/bin/Blit.efb` and
copies a source texture full-screen; `Scene` uses it to copy the opaque screen buffer into the
water refraction map and to present the composed screen buffer to the backbuffer.

`CompiledEffectLoader.LoadBytes(name)` reads `Effects/MonoGameOGL/bin/<name>.efb` and gives a
clear error when the effect has not been compiled.

## Scene Renderers

Scene renderers are high-level helpers: they own scene data, GPU meshes, culling/LOD selection,
and effects, while all device state and draw calls go through `Renderer`.

`Scene` (`Rendering/Scene.cs`) is the high-level scene renderer; it currently draws the sky,
terrain, and water, and additional visual objects will be rendered from it as the scene grows:

- Owns the `SkyEffect`, `TerrainEffect`, `WaterEffect`, `BlitEffect`, `DepthEffect`/`SceneDepthBuffer`,
  `Terrain` patch model, one `WaterSurface` per `WaterBody`, and the reusable screen-sized render
  targets (scene depth buffer, screen color target with preserved contents, screen refraction map).
  Each frame `Scene.Draw(camera, elapsedSeconds)` renders the terrain into the scene depth buffer,
  renders the full-screen sky and terrain into the off-screen screen target, copies that color into
  the screen map, draws each water body over the preserved screen target (applying its per-body
  `WaterBodySettings` and sampling the depth buffer and screen map), and presents the composed
  screen target to the backbuffer (`elapsedSeconds` drives water animation). On construction it
  calls `Terrain.GenerateLods` and `GenerateMesh` on each `WaterSurface`, so every `TerrainPatch`
  builds its own array of LOD levels, each holding a GPU `DrModelMeshPart` (vertex/index buffers
  and a bounding sphere from the patch's base-LOD bounds; skirts excluded).
- Each frame each patch selects its LOD from its screen-space size (`patch.SelectMeshPart(camera)`,
  Nursia's `radius / distance / tan(fov / 2)` metric) and the scene draws the returned
  triangle-list part with
  `renderer.DrawMeshPart(part, Matrix.Identity, _effect)`. `Dispose` releases all patch LOD
  buffers and the effect.

`UnboundRealmsGame` wraps 3D rendering in `renderer.BeginFrame(camera)` →
`renderer.Clear(skyColor)` → `scene.Draw(camera, elapsedSeconds)` (sky + terrain + water) →
`renderer.EndFrame()`. After the
world frame, the Myra `Desktop` renders the UI on top: the map view shows the map widget and
legend, while the 3D view shows the debug overlay. The saved/restored device state keeps the
world and UI from interfering across frames.

## Controls Block

`Ui/Controls` is a Myra `VerticalStackPanel` anchored to the bottom-right (8 px inset, same
panel styling as the debug overlay) and always visible. It lists the current key and mouse
bindings (movement, look, camera mode, debug overlay toggle, view switching and map travel).
Its layout lives in `UnboundRealmsSharp/Ui/Controls.xmmp` and is exported with
`myra-export Controls.xmmp`; keep the `.xmmp` in sync when bindings change in
`UnboundRealmsGame.Update`.

## Debug Overlay

`Ui/DebugOverlay` is a Myra `VerticalStackPanel` anchored to the top-left (8 px inset,
65% black background, 10×6 padding) and shown in the 3D view; `F2` toggles it. It is updated
after `Renderer.EndFrame()` so the frame's counters are final. It displays:

- FPS (computed over a half-second window), elapsed game time
- Camera position, yaw and pitch (degrees), and camera mode
- `Renderer.DrawCalls` and `Renderer.Triangles`, formatted with thousands separators
- A "Show Terrain LODs" checkbox that toggles `DebugSettings.ShowTerrainLods`; when enabled,
  terrain patches are tinted by LOD level. Enabled at startup with `--show-terrain-lods`.
- A "Wireframe" checkbox that toggles `DebugSettings.Wireframe`; when enabled, `Renderer`
  draws meshes with `FillMode.WireFrame`. Enabled at startup with `--wireframe`.
- A "Draw Bounding Spheres" checkbox that toggles `DebugSettings.DrawBoundingSphere` (via the
  checkbox's `IsCheckedChanged` event); when enabled, `Renderer` draws a wireframe bounding
  sphere after each mesh it renders. Enabled at startup with `--draw-bounding-spheres`.
- A "Render Type" combo (`Normal` / `Depth Buffer` / `Screen Buffer`) that sets
  `DebugSettings.RenderType`. In `DepthBuffer` mode `Scene` still captures the depth buffer but
  then draws only the full-screen depth visualisation; in `ScreenBuffer` mode it renders the
  opaque sky + terrain pass into the off-screen screen buffer and shows that buffer before the
  water pass. Enabled at startup with `--depth-buffer` / `--screen-buffer`.

The layout is authored in `UnboundRealmsSharp/Ui/DebugOverlay.xmmp` and exported with
`myra-export DebugOverlay.xmmp` (run from `UnboundRealmsSharp/Ui`). The exporter writes
`DebugOverlay.Generated.cs` (designer: `BuildUI()` and widget fields, private via
`FieldsVisibility="Private"`) and `DebugOverlay.cs` (user code). Re-exporting overwrites the
`.Generated.cs` file but does not overwrite an existing `DebugOverlay.cs`, so all logic lives
there. Re-run `myra-export` after every `.xmmp` change; never edit `.Generated.cs` by hand.
