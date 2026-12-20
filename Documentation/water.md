# Water

`Rendering/Water/WaterSurface.cs` and `WaterEffect.cs` render the water. `Scene` owns both,
creates the water plane on startup, draws it after the terrain, and shares its sun
direction/color/ambient light with the sky and terrain.

## Surface Geometry

`WaterSurface` represents water as one simple rectangle matching the terrain footprint
(`(map.Width - 1) * spacing` by `(map.Height - 1) * spacing`) at the world water height
(`WaterLevel * Elevation`). On `GenerateMesh` it creates the plane with DigitalRiseModel's
`MeshPrimitives.CreatePlane(device, Width, Depth, 1, 1, cullClockwise: false)` and stores
`Transform = Matrix.CreateTranslation(Width / 2, WaterHeight, Depth / 2)`. The plane is centered
in XZ at the terrain center, facing +Y; terrain above the water occludes it through the depth
buffer, giving a shoreline that follows the terrain surface rather than tile boundaries.

Lakes and rivers are currently not represented as separate water surfaces; the single plane at
the global water height is the first implementation.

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

## Water Shader

`Effects/Water.fx` is compiled for MonoGame OpenGL with `efscriptgen` + `mgfxc` (generated
`compile_Water.bat` / `compile_all.bat`), producing `Effects/MonoGameOGL/bin/Water.efb`.

- **World transform**: the vertex shader transforms the DigitalRiseModel plane by `cWorld`
  (passed from `WaterEffect.World`) before `cViewProjection`, and passes the world position to
  the pixel shader.
- **Animated normals**: the pixel shader computes the analytic gradient of four scrolling
  directional sine waves in world XZ (`cTime`, `cWaveStrength`) and perturbs the surface normal.
- **Fresnel**: Schlick Fresnel (`0.02 + 0.98 * (1 - N·V)^5`) blends between the lit water body
  color and the reflected sky.
- **Reflection**: the reflected view ray is mapped through the sky horizon/zenith gradient
  (`cSkyHorizonColor`, `cSkyZenithColor`), plus a sun specular highlight
  (`cSpecularPower`, `cSunColor`).
- **Lighting**: the water body color is lit by `cAmbientColor + cSunColor * diffuse`.
- **Shoreline transition** (adapted from Nursia's `Water.fx`): the vertex shader stores the
  clip-space position (`PosCopy`) and the screen-space UV pre-multiplied by clip `w`
  (`ScreenPos`); the pixel shader divides by the interpolated `w`, which keeps the depth lookup
  exact across the large water plane. It samples `SceneDepthMap` (projected terrain depth) and
  linearizes both the terrain distance (`Edge(sceneDepth)`) and the water surface distance
  (`Edge(PosCopy.z / PosCopy.w)`) with `cNearPlane`/`cFarPlane`. Their difference is the
  view-space water depth; the shader outputs
  `alpha = clamp(waterDepth / cEdgeFactor, 0, 1)`, so water fades in smoothly over
  `cEdgeFactor` metres of depth near the shore instead of ending at a hard edge. `WaterEffect`
  sets `BaseEffect.BlendState = BlendState.NonPremultiplied`, which blends the straight-alpha
  output as `src * alpha + dst * (1 - alpha)` so the terrain beneath shows through in shallow
  water.

`WaterEffect` inherits `BaseEffect`, caches its `EffectParameter` references, exposes
`SunDirection`, `SunColor`, `AmbientColor`, `WaterColor`, `SkyHorizonColor`, `SkyZenithColor`,
`EdgeFactor`, `Time`, `WaveStrength`, `SpecularPower`, and `SetSceneDepth(texture)`. It updates
`cWorld`, `cViewProjection`, `cCameraPosition`, `cNearPlane`, and `cFarPlane` when the camera or
world transform changes.

## Timing

`UnboundRealmsGame.Draw` passes `gameTime.TotalGameTime.TotalSeconds` to `Scene.Draw(camera,
elapsedSeconds)`, which sets `WaterEffect.Time` each frame to animate the ripples.
