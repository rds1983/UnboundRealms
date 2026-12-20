# Water

`Rendering/Water/WaterSurface.cs` and `WaterEffect.cs` render the water. `Scene` owns both,
creates the water plane on startup, draws it after the terrain, and shares its sun
direction/color with the sky and terrain.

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

- **World transform**: the vertex shader transforms the DigitalRiseModel plane by `cWorld`
  (passed from `WaterEffect.World`) before `cViewProjection`, and passes the world position to
  the pixel shader.
- **Animated normals**: the pixel shader samples the tileable normal map `Assets/Textures/water_normal.png`
  (512×512, R = world X, G = world Z, B = up) at the world XZ position scaled by `cNormalTiling`
  (0.125 tiles per metre, i.e. one tile every 8 m). Two scrolling layers — the second rotated 90°
  and scaled 1.37× — are summed to hide texture repetition and form crossing ripples; `cTime`
  moves the layers and `cWaveStrength` scales their tilt before the normal is remapped onto the
  XZ plane for Fresnel and reflection.
- **Refraction/transparency** (adapted from Nursia's `Water.fx`): the pixel shader samples
  `ScreenMap` (the opaque scene copied before the water pass) at the water pixel's screen UV and
  multiplies it by `cWaterTint`.
- **Murkiness** (Nursia's `MurkinessStart`/`MurkinessFactor` parameters): deeper water absorbs
  the refracted scene and fades into the opaque deep-water color `cWaterColor`
  (`murkiness = 1 - saturate(exp((waterDepth - cMurkinessStart) * -(cMurkinessFactor / 10)))`,
  `refractColor = lerp(refractColor, cWaterColor, murkiness)`). The defaults (`WaterTint` =
  0.85/0.93/0.97, `WaterColor` = 0.06/0.25/0.33, `MurkinessStart` = 1 m, `MurkinessFactor` = 8)
  keep the lakebed visible in the shallows and fade deep water to an opaque Skyrim-style blue;
  setting `MurkinessFactor` to 0 disables the fade (fully clear water).
- **Fresnel**: Schlick Fresnel (`0.02 + 0.98 * (1 - N·V)^5`) blends the refracted/murky color
  toward the reflected sky at grazing angles.
- **Shoreline transition** (adapted from Nursia's `Water.fx`): the vertex shader stores the
  clip-space position (`PosCopy`) and the screen-space UV pre-multiplied by clip `w`
  (`ScreenPos`); the pixel shader divides by the interpolated `w`, which keeps the lookups exact
  across the large water plane. It samples `SceneDepthMap` (projected terrain depth) and
  linearizes both the terrain distance (`Edge(sceneDepth)`) and the water surface distance
  (`Edge(PosCopy.z / PosCopy.w)`) with `cNearPlane`/`cFarPlane`. Their difference is the
  view-space water depth; the shader outputs
  `alpha = clamp(waterDepth / cEdgeFactor, 0, 1)`, so water fades in smoothly over
  `cEdgeFactor` metres of depth near the shore instead of ending at a hard edge. `WaterEffect`
  sets `BaseEffect.BlendState = BlendState.NonPremultiplied`, which blends the straight-alpha
  output as `src * alpha + dst * (1 - alpha)` so the terrain beneath shows through in shallow
  water.

`WaterEffect` inherits `BaseEffect`, caches its `EffectParameter` references, exposes
`SunDirection`, `SunColor`, `WaterTint`, `WaterColor`, `MurkinessStart`, `MurkinessFactor`,
`SkyHorizonColor`, `SkyZenithColor`, `EdgeFactor`, `Time`, `WaveStrength`, `NormalTiling`,
`SpecularPower`, `SetSceneDepth(texture)`, and `SetScreenMap(texture)`. It loads and binds the
normal-map texture (`NormalMap` / `Assets/Textures/water_normal.png`) and updates `cWorld`,
`cViewProjection`, `cCameraPosition`, `cNearPlane`, and `cFarPlane` when the camera or world
transform changes.

## Timing

`UnboundRealmsGame.Draw` passes `gameTime.TotalGameTime.TotalSeconds` to `Scene.Draw(camera,
elapsedSeconds)`, which sets `WaterEffect.Time` each frame to animate the ripples.
