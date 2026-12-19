# Rendering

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
- **Render statistics** — `DrawCalls` and `Triangles` are counted per frame and reset in
  `BeginFrame`.

`Renderer` stores no effects itself.

## Effects

`BaseEffect` (`Rendering/BaseEffect.cs`) is an abstract subclass of MonoGame's `Effect`. It
provides the required matrix properties (`World`, `View`, `Projection`, plus computed
`ViewProjection` and `WorldViewProjection`) with dirty tracking. When a pass is applied,
`EffectPass.Apply` calls the effect's `OnApply`, so `BaseEffect.OnApply` pushes the matrices via
the abstract `UpdateMatrixParameters()` only if they changed. Derived effects can override
`OnApply` to update their own shader parameters on demand, just like stock MonoGame effects.

`TerrainEffect : BaseEffect` (`Rendering/TerrainEffect.cs`) loads the `Terrain` effect bytes via
`CompiledEffectLoader.LoadBytes("Terrain")` (`Effects/MonoGameOGL/bin/Terrain.efb`). It owns the
world splat texture and the four material textures, exposes `SunDirection`, `SunColor`,
`AmbientColor`, and `DetailTiling` properties with dirty tracking, pushes `cViewProjection` in
`UpdateMatrixParameters`, and pushes the terrain uniforms/textures in `OnApply` when dirty.

`CompiledEffectLoader.LoadBytes(name)` reads `Effects/MonoGameOGL/bin/<name>.efb` and gives a
clear error when the effect has not been compiled.

## Scene Renderers

Scene renderers are high-level helpers: they own scene data, GPU meshes, culling/LOD selection,
and effects, while all device state and draw calls go through `Renderer`.

`TerrainRenderer` (`Rendering/TerrainRenderer.cs`):

- Owns the `TerrainEffect` and a cache of GPU `DrModelMeshPart`s keyed by chunk + LOD
  (vertex/index buffers and bounding sphere built directly from `TerrainMesh`).
- Selects each chunk's LOD from the camera and draws every visible part with
  `renderer.DrawMeshPart(part, Matrix.Identity, _effect)`.

`UnboundRealmsGame` wraps terrain rendering in `renderer.BeginFrame(camera)` →
`renderer.Clear(skyColor)` → `terrainRenderer.Draw(camera)` → `renderer.EndFrame()`. The 2D map
view bypasses `Renderer` and is drawn by Myra; the saved/restored device state keeps the two
modes from interfering when toggled with `Tab`.
