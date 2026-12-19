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
