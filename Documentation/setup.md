# Setup

## Prerequisites

- .NET SDK 10.0+ (project targets `net10.0`; SDK 11 is installed locally)
- Windows Desktop (MonoGame DesktopGL). Cross-platform-capable via DesktopGL.
- Blender (for asset generation, installed locally)
- `myra-export` (global .NET tool, installed locally) for exporting Myra UI `.xmmp` forms

## Repository Layout

```
UnboundRealmsSharp.slnx        Solution (slnx format)
dotnet-tools.json              Local dotnet tools manifest (efscriptgen)
AccidentalNoiseLibrary/        Noise/fractal library project (MIT)
UnboundRealmsSharp/            Game project
  Assets/Textures/             Textures (loaded via XNAssets)
  Assets/Models/               3D models (glTF via DigitalRiseModel)
  Assets/Audio/                Audio
  Assets/Fonts/                Fonts (FontStashSharp via Myra/XNAssets)
  Effects/                     Shaders (efscriptgen)
UnboundRealmsSharp.Tests/      xUnit tests
Documentation/                 Detailed docs
```

Non-shader assets are copied to the build output (`CopyToOutputDirectory=PreserveNewest`).
There is no MonoGame Content Pipeline (MGCB) usage: assets are loaded at runtime through
XNAssets / DigitalRiseModel.

## Packages

| Package | Version | Role |
|---|---|---|
| MonoGame.Framework.DesktopGL | 3.8.6.1 | Engine |
| DigitalRiseModel.MonoGame | 0.8.0 | Runtime 3D model loading/rendering |
| Myra | 1.6.8 | UI |
| XNAssets.MonoGame | 0.8.9 (transitive) | Runtime asset loading |
| efscriptgen | 0.7.6 (local tool) | Shader generation |
| AccidentalNoiseLibrary | separate project (MIT source) | Wrapped world-generation and terrain splat noise |

## Commands

```bash
dotnet tool restore                # restore efscriptgen local tool
dotnet efscriptgen UnboundRealmsSharp/Effects
UnboundRealmsSharp\Effects\MonoGameOGL\compile_all.bat
cd UnboundRealmsSharp\Ui && myra-export MainMenu.xmmp && myra-export NewWorld.xmmp && myra-export LoadWorld.xmmp && myra-export DebugOverlay.xmmp
cd ..\..
dotnet build UnboundRealmsSharp.slnx
dotnet test UnboundRealmsSharp.Tests/UnboundRealmsSharp.Tests.csproj
dotnet run --project UnboundRealmsSharp
dotnet run --project UnboundRealmsSharp -- --terrain
dotnet run --project UnboundRealmsSharp -- --terrain --draw-bounding-spheres
dotnet run --project UnboundRealmsSharp -- --terrain --wireframe
dotnet run --project UnboundRealmsSharp -- --terrain --show-terrain-lods
dotnet run --project UnboundRealmsSharp -- --terrain --depth-buffer
dotnet run --project UnboundRealmsSharp -- --terrain --screen-buffer
```

Command line arguments: running without arguments opens the main menu (see
[interface.md](interface.md)); `--world <name>` skips the menu and loads a saved world;
`--camera x,y,z[,yaw,pitch]` opens directly in the 3D world view at the given camera position
(degrees for yaw/pitch; requires `--world`); `--terrain` is a development/CLI shortcut that
generates the default 4 km world and starts directly in the 3D terrain view;
`--draw-bounding-spheres`
enables `DebugSettings.DrawBoundingSphere` (wireframe bounding spheres drawn after each rendered
mesh); `--wireframe` enables `DebugSettings.Wireframe` (meshes drawn in wireframe fill mode);
`--show-terrain-lods` enables `DebugSettings.ShowTerrainLods` (terrain patches tinted by LOD
level); `--depth-buffer` sets `DebugSettings.RenderType = DebugRenderType.DepthBuffer` (shows the
captured scene depth buffer); `--screen-buffer` sets `DebugRenderType.ScreenBuffer` (shows the
off-screen opaque scene screen buffer before the water pass). Debug switches match the
corresponding debug overlay controls.

`mgfxc` (MonoGame effect compiler, installed locally as `dotnet-mgfxc`) must be on `PATH` to
compile effects. Compiled `.efb` files go to `Effects/MonoGameOGL/bin/` and are copied to the
build output by the project file.

Run `dotnet efscriptgen --help` for shader generator options.

## Test Suite

`UnboundRealmsSharp.Tests` (xUnit) covers: parameter validation and seeded noise/random
determinism, wrapped world generation (wrapped height/heat/moisture continuity, tile bands,
river digging, biomes, water body, map tile classification, stage reporting), contiguous region
partitioning and naming styles, lake/river/region naming, map label generation, chunk
layout/lookup/shared borders, full-pipeline world determinism, and JSON world save/load
round-trips.
