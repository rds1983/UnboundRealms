# Map Viewer

The app starts at the main menu (see [interface.md](interface.md)); after creating or loading a
world it displays the world as a color-coded 2D map using a custom Myra widget.

## Pipeline

`WorldGenerator.Generate(WorldParameters)` (`UnboundRealms/World/WorldGenerator.cs`)
creates a `WorldMap` and runs each pass on it:

1. `WorldGenerator` **Climate maps** — samples wrapped 4D height and moisture noise plus a
   latitude-based temperature map (cold poles, warm equator).
2. `WorldGenerator` **Tiles** — normalizes the maps and classifies height/moisture/heat
   types (see [world-generation.md](world-generation.md)).
3. `WorldGenerator` **Biomes** — assigns climate biomes from the
   moisture/heat biome table.
4. `WorldGenerator` **Water bodies** — creates one Ocean body at `WaterLevel` for all
   DeepWater/ShallowWater tiles, including frozen water.
5. `MapTileClassifier.Classify(map)` — sets `Tile.MapTile`.
6. `RegionPartitioner.Generate(map)` — creates `Region` objects and sets `Tile.Region` for
   contiguous land regions.
7. `WorldNaming.Assign(map)` — sets `Region.Name` (deriving a naming style locally from the
   region's tile composition) and names lakes when present (`WaterBody.Name`; ponds stay
   unnamed). Wrapped-generated worlds contain ocean, not lakes.

## Map Tile Classification

`MapTileClassifier` maps each tile to `Tile.MapTile` (`MapTileType`), checked in this order:

1. **Frozen water** — `Tile.Height <= WaterLevel` and
   `Tile.Temperature < Constants.FreezingTemperature` maps to **Ice**.
2. **Water bodies** — `WaterBodyKind.Lake` and `WaterBodyKind.Pond` map to **Lake**;
   otherwise water is **DeepWater** when `Height < WaterLevel * 0.5`, else **Water**.
3. **Land**:
   - **Snow** when `Tile.Biome` is `Ice`;
   - **Mountain** when normalized altitude above water >= 0.62;
   - **Hill** when normalized altitude >= 0.32;
   - otherwise by biome: forest/woodland variants → **Forest**, **Desert**, **Tundra**,
     **Grassland** (Savanna → **Grassland**), fallback **Grassland**.

## Palette

`MapTilePalette` (`UnboundRealms/Ui/MapTilePalette.cs`) defines the colors:

| Tile | RGB |
|---|---|
| DeepWater | 20, 46, 86 |
| Water | 42, 110, 168 |
| Ice | 207, 235, 247 |
| Lake | 68, 150, 200 |
| Snow | 240, 246, 250 |
| Mountain | 124, 118, 112 |
| Hill | 124, 134, 88 |
| Forest | 54, 108, 58 |
| Grassland | 98, 146, 78 |
| Tundra | 144, 142, 110 |
| Desert | 216, 194, 130 |

## Labels

`MapLabelGenerator.Generate(WorldMap)` produces `WorldMapLabel` entries for names on the map:

- **Regions** — every named region (minimum 1 tile).
- **Lakes** — named `WaterBodyKind.Lake` bodies with at least `MapLabelGenerator.MinLakeSize`
  (24) tiles; ponds and the ocean are not labeled (wrapped-generated worlds have no lakes, so
  this category appears only for loaded/synthetic maps with lakes).

Each label is anchored at the tile of its feature closest to the feature's tile centroid. Labels
are ordered by kind (regions, lakes) and by descending tile count within each kind.

`WorldMapWidget` draws labels with `RenderContext.DrawString` using Myra's built-in
`DefaultAssets.DebugFontSystem` font (16 px regions, 11 px lakes):

- Regions are drawn uppercase in pale gold; lakes in light cyan, each with a dark drop shadow
  for readability.
- Labels are placed near their anchor tile with a simple overlap check and fallback offset
  positions; any label that still cannot fit without overlapping earlier labels is skipped.
- Tile coordinates convert to screen pixels via the map texture destination rectangle.

## UI

- `WorldMapTextureBuilder.Build(map)` converts a `WorldMap` into a `Texture2D` (using `UR.GraphicsDevice`)
  (one pixel per tile using `Tile.MapTile`).
- `WorldMapWidget` is a custom `Myra.Graphics2D.UI.Widget` (overrides `InternalMeasure` and
  `InternalRender`); it sets Myra `Background`/`Border` properties, draws the map texture
  centered as a square using nearest-neighbor filtering, then draws region/lake labels.
- `WorldMapLayout` computes the centered square map destination and converts clicks inside it to
  tile coordinates. `WorldMapWidget.OnTouchDown` raises `TileClicked(tileX, tileY)`;
  `UnboundRealmsGame` spawns the camera at the tile's 3D surface and switches to the terrain
  view. `M` returns from terrain to the map, and the Myra desktop only receives input while the
  map view is active.
- `WorldMapLegend` is a Myra `VerticalStackPanel` overlay showing the title (seed and tile
  dimensions) and color swatches with `WorldMap.Count(...)` tile counts.
- `UnboundRealmsGame` hosts the widgets in a Myra `Desktop` with a `Panel` root.

Run with defaults (main menu; create/load a world, 1900x1200 window; `--terrain` quick-starts the
default 4 km world in the 3D view):

```bash
dotnet run --project UnboundRealms
dotnet run --project UnboundRealms -- --terrain
```

See [interface.md](interface.md) for the main menu, create/load screens, and world save files.

![World map viewer](Images/map-viewer.png)
