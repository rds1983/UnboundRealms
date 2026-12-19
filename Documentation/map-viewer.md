# Map Viewer

This milestone makes the app runnable: it generates a world at startup and displays it as a
color-coded 2D map using a custom Myra widget.

## Pipeline

`WorldGenerator.Generate(WorldParameters)` (`UnboundRealmsSharp/World/WorldGenerator.cs`)
runs the generation pipeline and returns a `GeneratedWorld`:

1. `HeightmapGenerator` -> normalized `Heightmap`.
2. `BiomeClassifier` -> `BiomeMap` (ocean, ice, snow, tundra, forest, desert).
3. `RiverNetworkGenerator` -> `RiverMap` (D8 flow accumulation + river cells).
4. `LakeGenerator` -> `LakeResult` (priority-flood lakes + carved `Heightmap`).
5. `WaterfallGenerator` -> `WaterfallMap` (river cells with steep downhill slopes).
6. `IceMaskGenerator` -> `IceMap` (frozen sea and lake cells at cold latitudes).
7. `MapTileClassifier` -> `MapTileMap` (visual tile classification for the map viewer).

## Map Tile Classification

`MapTileClassifier` maps each sample to a `MapTileType`, checked in this order:

1. **Lake** — lake cell; **Ice** instead when frozen by the ice mask (or `Snow` biome when no
   ice mask is supplied).
2. **River** — river cell; **Waterfall** when a waterfall map is supplied and marks it.
3. **Water** — height <= `WaterLevel`:
   - **Ice** when frozen by the ice mask (or `Ice` biome when no mask is supplied);
   - **DeepWater** when height < `WaterLevel - 0.12`;
   - otherwise **Water**.
4. **Land**:
   - **Snow** when biome is `Snow`;
   - **Mountain** when normalized altitude above water >= 0.62;
   - **Hill** when normalized altitude >= 0.32;
   - otherwise by biome: **Forest**, **Desert**, **Tundra**, and **Grassland** fallback.

## Palette

`MapTilePalette` (`UnboundRealmsSharp/Ui/MapTilePalette.cs`) defines the colors:

| Tile | RGB |
|---|---|
| DeepWater | 20, 46, 86 |
| Water | 42, 110, 168 |
| Ice | 207, 235, 247 |
| Lake | 68, 150, 200 |
| River | 94, 178, 230 |
| Waterfall | 236, 249, 255 |
| Snow | 240, 246, 250 |
| Mountain | 124, 118, 112 |
| Hill | 124, 134, 88 |
| Forest | 54, 108, 58 |
| Grassland | 98, 146, 78 |
| Tundra | 144, 142, 110 |
| Desert | 216, 194, 130 |

## UI

- `WorldMapTextureBuilder` converts a `MapTileMap` into a `Texture2D` (one pixel per sample).
- `WorldMapWidget` is a custom `Myra.Graphics2D.UI.Widget` (overrides `InternalMeasure` and
  `InternalRender`); it sets Myra `Background`/`Border` properties and draws the map texture
  centered as a square using nearest-neighbor filtering.
- `WorldMapLegend` is a Myra `VerticalStackPanel` overlay showing the title (seed, size) and
  color swatches with tile counts.
- `UnboundRealmsGame` hosts the widgets in a Myra `Desktop` with a `Panel` root.

Run with defaults (seed 1234, 16x16 chunks, 1900x1200 window):

```bash
dotnet run --project UnboundRealmsSharp
```

![World map viewer](Images/map-viewer.png)
