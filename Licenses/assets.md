# Assets and Licenses

Tracks every game asset used in Unbound Realms, its source, and its license.
All assets must have a license compatible with this project's MIT license, or be
created by the project itself.

| Asset | Type | Location | Source (created / URL) | License |
|---|---|---|---|---|
| `terrain_grass.png`, `terrain_rock.png`, `terrain_snow.png`, `terrain_sand.png` | Textures (128×128) | `UnboundRealmsSharp/Assets/Textures/` | Agent-generated procedural periodic patterns (sine/cosine FBM; `.NET` System.Drawing) | MIT |
| `water_lake_normal.png` | Normal map texture (512×512) | `UnboundRealmsSharp/Assets/Textures/` | Agent-generated tileable periodic value-noise FBM with gentle directional swells, central-difference normals (`.NET` System.Drawing via PowerShell) | MIT |
| `water_ocean_normal.png` | Normal map texture (512×512) | `UnboundRealmsSharp/Assets/Textures/` | Agent-generated tileable periodic value-noise FBM with stronger directional wind swells and larger wavelength, central-difference normals (`.NET` System.Drawing via PowerShell) | MIT |
| `Terrain.fx` | Shader | `UnboundRealmsSharp/Effects/Terrain.fx` | Agent-authored HLSL | MIT |
