# Contrat — inventaire des clés de `materials_look.json` lues par Godot

Lu par les prompts 02 à 10. Liste mesurée au prompt 01 (6 décembre 2026) : une ligne par clé, y compris D, R et O. Circuits : D Daytona, I Imola, L Long Beach, R Road Atlanta, S Sebring.

| Clé | Circuits | Site Godot | Classe | Lot | Unreal : équivalent (fichier, fonction) |
|---|---|---|---|---|---|
| `opaque` | D L | `SurfaceFamilies.ReadOpaque` ~48 ; `ApplyOpaque` | P | 03 | aucun (matériaux glTF MASK/BLEND de `import_content.py`) : `[moteur]` |
| `road` | D R | `SurfaceFamilies.ReadRoad` ~71 ; `StageMaterials.Road.cs` ~62 | P | 03 | aucun (`rg_ground_import.classify` classe la route par `families`) : `[moteur]` |
| `fullDetail` | I L R | `StageMaterials.Detail.cs` `ReadFullDetail` ~44 | P | 03 | aucun : `[moteur]` |
| `soil.match` | D R | `StageMaterials.Grass.cs` `ApplySoilLook` ~139 | P | 03 | `rg_ground_import.py` `classify` (`soilMaterials` déjà publié) ; rôle `soilLook` lu pour contrôle |
| `grass.matte` | D I R | `StageMaterials.Grass.cs` `ApplyMatte` ~175 | P | 03 | aucun : `[moteur]` |
| `water[]` | L | `StageMaterials.Water.cs` `ReadWater` ~193 | P | 03 | aucun : `[moteur]` |
| `walls.match`, `walls.posters` | D I L R | `StageMaterials.Walls.cs` `ReadWalls` ~23 | P | 04 | aucun : `[moteur]` |
| `streaks.match` | L S | `SurfaceFamilies.ReadStreaks` ~160 | P | 04 | aucun : `[moteur]` |
| `underpassCasters` | I L R | `Assembly/WorldEnvironmentBuilder.cs` ~163 | P | 04 | aucun (ombres double face) : `[moteur]` |
| `hiddenNodes` | D R | `SurfaceFamilies.ReadHiddenNodes` ~101 ; `ApplyHiddenNodes` | P | 04 | `import_content.py` (pose des nœuds, ~538) : nœud non posé |
| `flagNodes` | D L R S | `SurfaceFamilies.ReadFlagNodes` ~123 ; `ApplyFlags` | P | 04 | aucun (drapeaux animés) : `[moteur]` |
| `grass.style`, `grass.tint`, `grass.maxLuma`, `grass.backlight` | tous ; I R | `StageMaterials.Grass.cs` ~111, ~195, ~214 | V | 05 | `rg_grass.py` ~432 `Tint` pour `tint` ; autres : `[moteur]` |
| `soil.overrides` | D I R | `StageMaterials.Grass.cs` ~160-165 | V | 05 | aucun : `[moteur]` |
| `walls.{albedoMax,jointSpacing,top,wear}` | D I L R | `StageMaterials.Walls.cs` ~33-38 | V | 05 | aucun : `[moteur]` |
| `streaks.strength` | L S | `SurfaceFamilies.ReadStreaks` ~166 | V | 05 | aucun : `[moteur]` |
| `familiesMinQuality` | tous | `SurfaceFamilies.ReadFamiliesMinQuality` ~137 ; `Families.cs` ~98 | V | 05 | aucun (préréglage de qualité propre à Godot) : `[moteur]` |
| `roadLook` | D I R | `StageMaterials.Road.cs` `ReadRoadLook` ~106 | V | 06 | `rg_ground_import.py` ~201 `RoughnessFactor` (roughness) ; albedo : `[moteur]` |
| `multilayer` | D L R | `StageMaterials.cs` `ReadMultilayerOverrides` ~220 | V | 06 | `rg_ground_import.py` `fill_multilayer` ~165-171 (`LayerTile`, `DetailStrength`, `RoughnessBase`) |
| `slabs` | S | `StageMaterials.Slabs.cs` ~25 | V | 06 | aucun : `[moteur]` |
| `fountainJets` | L | `StageMaterials.Water.cs` `ReadFountainJets` ~201 | V | 06 | aucun : `[moteur]` |
| `lights` | L | `WorldEnvironmentBuilder.cs` ~156 | V | 06 | aucun : `[moteur]` |
| `vegetation.alphaFloor` | D I L R | `VegetationField.Look.cs` `ReadAlphaFloor` ~11 | V | 06 | aucun (`rg_vegetation_import.py`) : `[moteur]` |
| `vegetation.haut` (`lodMeters`, `shadowLod`) | L | `VegetationField.Look.cs` ~42-56 | R | — | sans objet : LOD et ombres des arbres propres à Godot (Nanite côté Unreal) |
| `look` (`exposure`, `ssaoIntensity`, `contactShadows`, `shadowAtlasHaut`) | tous | `Assembly/StageLook.cs` | D | — | déjà publiée (`StageLookSettings`) |
| `families`, `underpasses`, `grass.names` | tous | déjà dans la description | D | — | `rg_ground_import.py`, `rg_grass.py` |
| `version` | tous | — | O | — | sans objet |
| `road_materials.json` (genres), `materials.json` (multicouches) | tous | `StageMaterials.Road.cs` ~30, `StageMaterials.cs` ~200 | O | — | `rg_ground_import.py` |

Compte : P 11 (lot 03 : 6, lot 04 : 6 ; 12 rôles dont `walls` et `posters`), V 12 clés (lot 05 : 5 champs, lot 06 : 6), R 1, D 3, O 2. Aucune clé ne dépasse 8 champs par lot.

Section « Lectures hors table » : `Assembly/WorldEnvironmentBuilder.cs` ~141 (`underpasses`, `lights`, `underpassCasters`, rangés dans les lots 04 et 06) ; `Assembly/StageLook.cs` (clé `look`, D : lue via la description, vérifier au prompt 08 qu'elle ne relit plus le fichier) ; `StageMaterials.Detail.cs` ~42 ; `StageMaterials.Slabs.cs` ~16 ; `StageMaterials.Road.cs` ~108 ; `StageMaterials.Walls.cs` ~25 ; `StageMaterials.Water.cs` ~214 ; `StageMaterials.Grass.cs` ~118, ~197, ~216 ; `StageMaterials.cs` ~222 (`multilayer` ; `materials.json` reste O) ; `VegetationField.Look.cs` ~13, ~47. Aucune lecture dans `Vehicle/`.

Section « Noms de nœuds » : l'import assainit `. : / @ " %` dans les noms de nœuds (Godot). Noms du GLB avec `.` retenus : Road Atlanta `hiddenNodes` TREESHADOWS.001, .002 ; `flagNodes` ballon_string_flags.002, .003 ; Long Beach `flagNodes` 99 noms `flag-<couleur>.NNN` et `Flag-N.NNN` ; Sebring `flagNodes` 31 noms avec espaces et `.NNN` ; Daytona `hiddenNodes` 252 noms. Décision (voir `index.md`) : l'hôte classe sur les noms du GLB (contrat) ; le client Godot teste l'appartenance au nom du GLB ou à sa forme assainie (`. : / @ " %` remplacés par `_`), sans contourner la règle de l'hôte.
