# Contrat — inventaire des clés de `materials_look.json` lues par Godot

Lu par les prompts 02 à 10. Hypothèses du 6 décembre 2026, à remplacer au prompt 01 par la liste mesurée (une ligne par clé, y compris D, R et O) ; les colonnes « Unreal » et « Classe finale » sont à remplir. Circuits : D Daytona, I Imola, L Long Beach, R Road Atlanta, S Sebring.

| Clé | Circuits | Site Godot | Classe | Lot | Unreal : équivalent (fichier, fonction) |
|---|---|---|---|---|---|
| `opaque` | D L | `SurfaceFamilies.ReadOpaque` ~48 ; `ApplyOpaque` | P | 03 | à mesurer |
| `road` | D R | `SurfaceFamilies.ReadRoad` ~71 ; `StageMaterials.Road.cs` ~62 | P | 03 | à mesurer |
| `fullDetail` | I L R | `StageMaterials.Detail.cs` `ReadFullDetail` ~44 | P | 03 | à mesurer |
| `soil.match` | D R | `StageMaterials.Grass.cs` `ApplySoilLook` ~139 | P | 03 | à mesurer |
| `grass.matte` | D I R | `StageMaterials.Grass.cs` `ApplyMatte` ~175 | P | 03 | à mesurer |
| `water[]` | L | `StageMaterials.Water.cs` `ReadWater` ~193 | P | 03 | à mesurer |
| `walls.match`, `walls.posters` | D I L R | `StageMaterials.Walls.cs` `ReadWalls` ~23 | P | 04 | à mesurer |
| `streaks.match` | L S | `SurfaceFamilies.ReadStreaks` ~160 | P | 04 | à mesurer |
| `underpassCasters` | I L R | `Assembly/WorldEnvironmentBuilder.cs` ~163 | P | 04 | à mesurer |
| `hiddenNodes` | D R | `SurfaceFamilies.ReadHiddenNodes` ~101 ; `ApplyHiddenNodes` | P | 04 | à mesurer |
| `flagNodes` | D L R S | `SurfaceFamilies.ReadFlagNodes` ~123 ; `ApplyFlags` | P | 04 | à mesurer |
| `grass.style`, `grass.tint`, `grass.maxLuma`, `grass.backlight` | tous ; I R | `StageMaterials.Grass.cs` ~111, ~195, ~214 | V | 05 | à mesurer |
| `soil.overrides` | D I R | `StageMaterials.Grass.cs` ~160-165 | V | 05 | à mesurer |
| `walls.{albedoMax,jointSpacing,top,wear}` | D I L R | `StageMaterials.Walls.cs` ~33-38 | V | 05 | à mesurer |
| `streaks.strength` | L S | `SurfaceFamilies.ReadStreaks` ~166 | V | 05 | à mesurer |
| `familiesMinQuality` | tous | `SurfaceFamilies.ReadFamiliesMinQuality` ~137 ; `Families.cs` ~98 | V | 05 | à mesurer |
| `roadLook` | D I R | `StageMaterials.Road.cs` `ReadRoadLook` ~106 | V | 06 | à mesurer |
| `multilayer` | D L R | `StageMaterials.cs` `ReadMultilayerOverrides` ~220 | V | 06 | à mesurer |
| `slabs` | S | `StageMaterials.Slabs.cs` ~25 | V | 06 | à mesurer |
| `fountainJets` | L | `StageMaterials.Water.cs` `ReadFountainJets` ~201 | V | 06 | à mesurer |
| `lights` | L | `WorldEnvironmentBuilder.cs` ~156 | V | 06 | à mesurer |
| `vegetation.alphaFloor` | D I L R | `VegetationField.Look.cs` `ReadAlphaFloor` ~11 | V | 06 | à mesurer |
| `vegetation.haut` | L | `VegetationField.Look.cs` ~42-56 | R | — | sans objet (LOD propres à Godot) |
| `families`, `look`, `underpasses`, `grass.names` | tous | déjà dans la description | D | — | `rg_ground_import.py`, `rg_grass.py` |
| `road_materials.json` (genres), `materials.json` (multicouches) | tous | `StageMaterials.Road.cs` ~30, `StageMaterials.cs` ~200 | O | — | `rg_ground_import.py` |

Section « Lectures hors table » : à remplir au prompt 01 (autres lectures de `materials_look.json` ou de `PackageDirectory` dans `Track/`, `Assembly/`, `Vehicle/` ; fichier, ligne).
Section « Noms de nœuds » : à remplir au prompt 01 (noms de nœuds de `hiddenNodes` et `flagNodes` par circuit, caractères assainis par l'import, oui ou non).
