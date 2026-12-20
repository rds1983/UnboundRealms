# Libraries and Licenses

All third-party libraries used by Unbound Realms, with their licenses.
All must be compatible with this project's MIT license (`LICENSE` at repo root).

## Direct Dependencies

| Library | Version | License | License URL |
|---|---|---|---|
| MonoGame.Framework.DesktopGL | 3.8.6.1 | MS-PL | https://licenses.nuget.org/MS-PL |
| DigitalRiseModel.MonoGame | 0.8.0 | MIT | https://github.com/rds1983/DigitalRiseModel/blob/master/LICENSE |
| Myra | 1.6.8 | MIT | https://licenses.nuget.org/MIT |
| efscriptgen (dotnet tool) | 0.7.6 | MIT | https://licenses.nuget.org/MIT |
| Udun.FastNoiseLite | 1.0.1 | MIT | https://licenses.nuget.org/MIT |

## Adapted Source Code

| Project | File(s) | License | License URL | Notes |
|---|---|---|---|---|
| GPlayEngine (https://github.com/fredakilla/GPlayEngine) | `src/graphics/Terrain.h/.cpp`, `TerrainPatch.h/.cpp`, `HeightField.h/.cpp` | Apache-2.0 (original copyright (c) 2015 Sean Taylor / GamePlay3D; modifications copyright (C) 2018 fredakilla) | https://www.apache.org/licenses/LICENSE-2.0 | Terrain patch/LOD/skirt architecture and heightfield sampling adapted into `UnboundRealmsSharp/Rendering/Landscape/Terrain*.cs`; modified to use `WorldMap` heights, indexed triangle lists, our renderer, and our shader. |
| Nursia (https://github.com/rds1983/Nursia) | `SceneGraph/LevelOfDetailNode.cs` | MIT (Copyright (c) 2024 Nursia3D) | https://github.com/rds1983/Nursia/blob/master/LICENSE | Screen-space-size LOD selection (`CalculateScreenSpaceSize`) adapted into `TerrainPatch.SelectLod`. |
| Nursia (https://github.com/rds1983/Nursia) | `Effects/Water.fx`, `Effects/Depth.fx` | MIT (Copyright (c) 2024 Nursia3D) | https://github.com/rds1983/Nursia/blob/master/LICENSE | Projected-depth scene capture, water shoreline transition (`Edge` depth linearization with near/far planes, `ScreenPos` pre-multiplied by clip w, `alpha = clamp(waterDepth / cEdgeFactor, 0, 1)`, straight-alpha blending), screen-map refraction (`ScreenMap` scene-color lookup tinted by `cWaterTint`), and depth-based murkiness (`MurkinessStart`/`MurkinessFactor` fade toward the deep water color) adapted into `UnboundRealmsSharp/Effects/Water.fx`, `Depth.fx`, `Blit.fx`, and `WaterEffect`. |
| WorldGeneratorFinal (https://github.com/jongallant/WorldGeneratorFinal) | `Assets/Scripts/Generator.cs`, `WrappingWorldGenerator.cs`, `Tile.cs`, `River.cs`, `MapData.cs`, `MathHelper.cs` | MIT (Copyright (c) [2017] jgallant.com) | https://github.com/jongallant/WorldGeneratorFinal/blob/master/License.txt | Wrapped world generation (4D toroidal height/heat/moisture maps, tile height/heat/moisture loading, river tracing/groups/digging, river moisture adjustment, climate biome table) adapted into `UnboundRealmsSharp/World/WrappedWorldGenerator.cs` for our `WorldMap`/`Tile` model. |

## Vendored Source Code

| Library | Location | License | License URL | Notes |
|---|---|---|---|---|
| AccidentalNoiseLibrary (https://github.com/TinkerWorX/AccidentalNoiseLibrary) | `UnboundRealmsSharp/ThirdParty/AccidentalNoiseLibrary/` | MIT (Copyright (c) 2016 Nikolaj Mariager) | https://github.com/TinkerWorX/AccidentalNoiseLibrary/blob/master/LICENSE | Coherent noise/fractal modules used for the wrapped 4D height, heat, and moisture maps; vendored source with an allocation-free 4D simplex hash/gradient lookup path. |

## Transitive Dependencies

| Library | Version | License | License URL |
|---|---|---|---|
| XNAssets.MonoGame | 0.8.9 | MIT | https://licenses.nuget.org/MIT |
| XNAssets.FontStashSharp.MonoGame | 0.8.9 | MIT | https://licenses.nuget.org/MIT |
| AssetManagementBase | 0.7.3 | MIT | https://licenses.nuget.org/MIT |
| FontStashSharp.Base | 1.2.9 | Zlib | https://licenses.nuget.org/Zlib |
| FontStashSharp.MonoGame | 1.6.2 | Zlib | https://licenses.nuget.org/Zlib |
| FontStashSharp.Rasterizers.StbTrueTypeSharp | 1.2.9 | Zlib | https://licenses.nuget.org/Zlib |
| Cyotek.Drawing.BitmapFont | 2.0.4 | MIT | https://licenses.nuget.org/MIT |
| glTF2Loader | 2.0.0 | BSD-2-Clause | https://licenses.nuget.org/BSD-2-Clause |
| MonoGame.Library.OpenAL | 1.24.3.4 | BSD-3-Clause (portions) | https://aka.ms/deprecateLicenseUrl |
| MonoGame.Library.SDL | 2.32.10.2 | Zlib | https://aka.ms/deprecateLicenseUrl |
| NVorbis | 0.10.4 | MIT | https://aka.ms/deprecateLicenseUrl |
| StbImageSharp | 2.30.16 | Unlicense OR MIT | https://licenses.nuget.org/Unlicense%20OR%20MIT |
| StbTrueTypeSharp | 1.26.13 | Unlicense OR MIT | https://licenses.nuget.org/Unlicense%20OR%20MIT |
| System.Memory | 4.5.3 | MIT | https://github.com/dotnet/corefx/blob/master/LICENSE.TXT |
| System.Text.Json | 9.0.5 | MIT | https://licenses.nuget.org/MIT |
| System.ValueTuple | 4.5.0 | MIT | https://github.com/dotnet/corefx/blob/master/LICENSE.TXT |

## Test Dependencies

| Library | Version | License |
|---|---|---|
| xunit | 2.9.3 | Apache-2.0 |
| xunit.runner.visualstudio | 3.1.5 | Apache-2.0 |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT |
| coverlet.collector | 6.0.4 | MIT |
