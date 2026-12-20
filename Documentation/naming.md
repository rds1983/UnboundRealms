# Naming

Procedural names use a high-fantasy, Skyrim-like style (think holds such as Eastmarch,
Whiterun, Windhelm; lakes such as Lake Honrich; rivers such as White River).

## NameGenerator

`NameGenerator` (`UnboundRealmsSharp/World/NameGenerator.cs`) is constructed with an `int seed`
and uses `WorldRandom`, so the same seed and call order reproduce the same names.

Name styles:

- **Region names** are single capitalized words:
  - root + suffix (e.g. `Falmarch`),
  - prefix + suffix (e.g. `Whiterun`-style),
  - or two roots combined (`Falstorm`).
- **Lake names** are `Lake <coined name>`, where the coined name is root + vowel ending,
  root + suffix, or two roots (e.g. `Lake Kaldmere`).
- **River names** are either `<prefix> River` (e.g. `White River`) or
  `<coined name> River`.

Names are letters-only, start with an uppercase letter, and uniqueness is enforced per category
across calls (a `HashSet` per region/lake/river prevents duplicates from repeated draws).

API:

- `NextRegionName()`, `NextLakeName()`, `NextRiverName()` — draw one unique name.
- `GenerateRegionNames(count)`, `GenerateLakeNames(count)`, `GenerateRiverNames(count)` — draw
  a list of `count` unique names (`count >= 0`).

Name pools live as static lists inside `NameGenerator`: roots, prefixes, region suffixes,
name endings, and name suffixes. Add to these pools to broaden the generated vocabulary.

## Lake and River Naming

`WorldNaming.Assign(WorldMap)` runs on the shared `WorldMap` and assigns names:

- **Lakes** — every `WaterBody` of kind `Lake` receives a name on `WaterBody.Name` (read
  `body.Name` / `body.HasName`). Wrapped-generated worlds contain only the Ocean body, so this
  path applies to saved/synthetic maps with lakes.
- **Rivers** — labels each 8-connected component of river tiles as one river system
  (`0..WorldMap.RiverCount-1`), storing the id in `Tile.RiverId` and the name in
  `WorldMap.RiverNames`; read with `GetRiverName(id)`, `GetRiverNameAt(x, y)`,
  `HasRiverName(id)`.

Names are drawn from one `NameGenerator(parameters.Seed)` per world (regions first, then lakes,
then river systems in row-major discovery order), so the same seed and map produce the same
names.

## Region Naming

`WorldNaming.Assign` names every `Region` (`0..WorldMap.RegionCount-1`) via
`NameGenerator.NextRegionName(style)` and stores the result on the region as `Region.Name`
(also available as `Tile.Region.Name`).

The naming style is a local `RegionTheme` value — not stored on `Region` or persisted in saves —
chosen from the region's tile composition:

| `RegionTheme` | Condition | Name pools |
|---|---|---|
| `Frozen` | ≥50% snow/ice tiles | cold prefixes (`Frost`, `Snow`, `Winter`, …) / suffixes (`hold`, `fell`, `helm`, `reach`, `march`, …) |
| `Arid` | ≥50% desert tiles | dry prefixes (`Sun`, `Dust`, `Amber`, …) / suffixes (`waste`, `dunes`, `mesa`, …) |
| `Woodland` | ≥35% forest tiles | forest prefixes (`Green`, `Oak`, `Pine`, …) / suffixes (`wood`, `glen`, `vale`, …) |
| `Mixed` | otherwise | general high-fantasy pools |

This keeps frozen regions from receiving woodland names such as “Highwood”.

