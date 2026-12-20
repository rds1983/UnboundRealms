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

`WaterEffect` inherits `BaseEffect`, caches its `EffectParameter` references, exposes
`SunDirection`, `SunColor`, `AmbientColor`, `WaterColor`, `SkyHorizonColor`, `SkyZenithColor`,
`Time`, `WaveStrength`, and `SpecularPower`, and updates `cWorld`, `cViewProjection`, and
`cCameraPosition` when the camera or world transform changes.

## Timing

`UnboundRealmsGame.Draw` passes `gameTime.TotalGameTime.TotalSeconds` to `Scene.Draw(camera,
elapsedSeconds)`, which sets `WaterEffect.Time` each frame to animate the ripples.
