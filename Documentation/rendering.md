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
  (switching effects as needed), binds the vertex/index buffers, and calls
  `DrawIndexedPrimitives` with the part's `VertexOffset`, `StartIndex`, and `PrimitiveCount`.
- **Debug bounding spheres** — when `DebugSettings.DrawBoundingSphere` is true,
  `DrawMeshPart` draws the mesh's transformed bounding sphere right after the mesh using
  `DrawBoundingSphere`: an ordinary MonoGame `BasicEffect` plus a unit wireframe sphere
  (`PrimitiveType.LineList`) created with DigitalRiseModel's
  `MeshPrimitives.CreateSphereLines`, scaled and translated to the sphere.
- **Render statistics** — `DrawCalls` and `Triangles` are counted per frame and reset in
  `BeginFrame`.

`Renderer` stores no effects itself (the debug `BasicEffect` is created lazily only for
bounding-sphere drawing).

Per-frame code avoids heap allocations where practical: the `BoundingBox` extension
`GeometryUtils.Transform(this BoundingBox, Matrix)` in `Utility/GeometryUtils.cs` reuses a static
`Vector3[8]` corner buffer for LOD projection instead of allocating, `Scene.Draw` iterates
patches by index, and `Renderer` iterates effect passes by index. Generic utility classes live
under `UnboundRealmsSharp/Utility/` (`GeometryUtils`, `TextureAssetLoader`,
`CompiledEffectLoader`).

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
provides the required matrix properties (`World`, `View`, `Projection`, plus computed
`ViewProjection` and `WorldViewProjection`) with dirty tracking. When a pass is applied,
`EffectPass.Apply` calls the effect's `OnApply`, so `BaseEffect.OnApply` pushes the matrices via
the abstract `UpdateMatrixParameters()` only if they changed. Derived effects can override
`OnApply` to update their own shader parameters on demand, just like stock MonoGame effects.

`TerrainEffect : BaseEffect` (`Rendering/Landscape/TerrainEffect.cs`) loads the `Terrain` effect bytes via
`CompiledEffectLoader.LoadBytes("Terrain")` (`Effects/MonoGameOGL/bin/Terrain.efb`). It owns the
world splat texture and the four material textures, exposes `SunDirection`, `SunColor`,
`AmbientColor`, and `DetailTiling` properties with dirty tracking, pushes `cViewProjection` in
`UpdateMatrixParameters`, and pushes the terrain uniforms/textures in `OnApply` when dirty.

`CompiledEffectLoader.LoadBytes(name)` reads `Effects/MonoGameOGL/bin/<name>.efb` and gives a
clear error when the effect has not been compiled.

## Scene Renderers

Scene renderers are high-level helpers: they own scene data, GPU meshes, culling/LOD selection,
and effects, while all device state and draw calls go through `Renderer`.

`Scene` (`Rendering/Scene.cs`) is the high-level scene renderer; it currently draws the terrain,
and additional visual objects will be rendered from it as the scene grows:

- Owns the `TerrainEffect` and the `Terrain` patch model. On construction it calls
  `Terrain.GenerateLods`, so every `TerrainPatch` builds its own array of LOD levels, each
  holding a GPU `DrModelMeshPart` (vertex/index buffers and a bounding sphere from the patch's
  base-LOD bounds; skirts excluded).
- Each frame each patch selects its LOD from the projected screen area (`patch.SelectMeshPart(camera)`)
  and the scene draws the returned triangle-list part with
  `renderer.DrawMeshPart(part, Matrix.Identity, _effect)`. `Dispose` releases all patch LOD
  buffers and the effect.

`UnboundRealmsGame` wraps terrain rendering in `renderer.BeginFrame(camera)` →
`renderer.Clear(skyColor)` → `scene.Draw(camera)` → `renderer.EndFrame()`. After the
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

The layout is authored in `UnboundRealmsSharp/Ui/DebugOverlay.xmmp` and exported with
`myra-export DebugOverlay.xmmp` (run from `UnboundRealmsSharp/Ui`). The exporter writes
`DebugOverlay.Generated.cs` (designer: `BuildUI()` and widget fields, private via
`FieldsVisibility="Private"`) and `DebugOverlay.cs` (user code). Re-exporting overwrites the
`.Generated.cs` file but does not overwrite an existing `DebugOverlay.cs`, so all logic lives
there. Re-run `myra-export` after every `.xmmp` change; never edit `.Generated.cs` by hand.
