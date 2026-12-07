# Contrat — rôles et valeurs de la description de scène

Lu par les prompts 02 à 10. JSON version 1 inchangée : champs ajoutés seulement, `rg_content_describe_stage` et `RG_API_VERSION` inchangés. Un prompt peut ajouter un membre ou une clé, pas en renommer ; seul le prompt 01 retire des lignes (classes R, O). Repère ISO 8855 et mètres pour toute position ; un fichier de contenu en repère Godot se convertit par `SceneJson.ToIso` (comme `Underpass.Read`).

## Frontend (`src/RacingGame.Frontend/Scene/`, nouveaux fichiers `StageRoles.cs` et `StageValues.cs`)

| Type | Membres |
|---|---|
| `sealed record StageRoles` | `Opaque`, `Road`, `FullDetail`, `SoilLook`, `Matte`, `Walls`, `Posters`, `Streaks`, `UnderpassCasters`, `HiddenNodes`, `FlagNodes` : `IReadOnlyList<string>` ; `Water` : `IReadOnlyList<WaterMaterial>` ; `static StageRoles Empty` ; `internal static StageRoles Read(IContentStore store, string stageId, GlbInfo glb)` |
| `readonly record struct WaterMaterial(string Material, string Kind)` | `Kind` : `sea`, `pool` ou `fountain` |
| `sealed record StageValues` | `Grass` (`GrassLook`), `SoilOverrides` (`IReadOnlyList<SoilOverride>`), `Walls` (`WallValues?`), `StreakStrength` (`float?`), `FamiliesMinQuality` (`string?`) ; lot 06 : `RoadLook`, `Multilayer` (`IReadOnlyList<MaterialTuning>`), `Slabs` (`SlabValues?`), `FountainJets`, `Lights`, `VegetationAlphaFloor` (`float?`) ; `static StageValues Empty` ; `internal static StageValues Read(IContentStore store, string stageId)` |
| `StageSceneDescription` | `Roles` (`StageRoles`, défaut `Empty`), `Values` (`StageValues`, défaut `Empty`), remplis par `Describe` ; les membres existants ne changent pas |

## Règles de rôle (identiques à Godot, transcription fidèle)

- Matériaux : noms distincts du GLB de la spéciale (`GlbInfo.MaterialNames`), ordre du fichier, testés par `Regex.IsMatch` ; options de Godot (`CultureInvariant` n'a pas d'effet sans `(?i)`, les motifs portent leur `(?i)`). Clé absente, vide ou expression invalide : liste vide (Godot : aucun effet).
- Nœuds (`HiddenNodes`, `FlagNodes`) : noms des nœuds du GLB qui portent un maillage (`GlbInfo.HasMesh`), premier nom en cas de doublon, ordre du fichier ; `GlbInfo` gagne `MeshNodeNames()`.
- Correspondance de nom seule : « opaque seulement », « déjà converti », « qualité atteinte » restent des conditions de rendu du client.
- Table des clés : `roles.opaque` ← `opaque` ; `road` ← `road` ; `fullDetail` ← `fullDetail` ; `soilLook` ← `soil.match` ; `matte` ← `grass.matte` ; `water` ← `water[].match` et `kind` ; `walls` ← `walls.match` ; `posters` ← `walls.posters` ; `streaks` ← `streaks.match` ; `underpassCasters` ← `underpassCasters` ; `hiddenNodes` ← `hiddenNodes` ; `flagNodes` ← `flagNodes`.

## Règles de valeur (bornes et défauts : ceux du code Godot cité, relus au prompt)

- `values.grass` : `style` (int, 0 si absent), `tint` (0 à 0,5, 0 si absent), `maxLuma`, `backlight` (0 si absents).
- `values.soilOverrides` : liste `{ material, tile?, relief?, pebble?, tintScale? }` (bornes de `ApplySoilLook` ~160-165, champ absent : null, non appliqué).
- `values.walls` : `{ albedoMax, jointSpacing, top, wear }` (défauts 0, 3, 1,05, 1 ; null sans `walls.match`).
- `values.streakStrength` (null sans `streaks`), `values.familiesMinQuality` (null si absente).
- Lot 06 : `roadLook` et `multilayer` en `{ material, values : { clé : [nombres] } }` (scalaire = 1 élément, booléen 0 ou 1, `layerTile` = 4) ; `slabs` `{ tint, cells : { matériau : [u, v] } }` ; `fountainJets` `{ at, height, lean }` ; `lights` `{ position, color, range, energy }` (positions en ISO) ; `vegetationAlphaFloor`.

## Host et JSON

- `StageSceneInfo.Roles` (`StageRolesInfo`) et `.Values` (`StageValuesInfo`) : copies en types de `Host`, propriétés `init` à valeur par défaut vide (aucun constructeur existant ne change) ; copie dans `SessionInfoBuilder.StageScene`.
- `StageSceneJson` gagne `Roles` et `Values` (records dans `SceneDescriptionJson.cs`, contexte AOT) : clés camelCase égales aux noms ci-dessus (`roles.opaque`, `roles.hiddenNodes`, `values.grass`, `values.soilOverrides`…). Clés de premier niveau lues par le scénario C : `roles` : `opaque`, `road`, `fullDetail`, `soilLook`, `matte`, `water`, `walls`, `posters`, `streaks`, `underpassCasters`, `hiddenNodes`, `flagNodes` ; `values` : `grass`, `soilOverrides`, `walls`, `streakStrength`, `familiesMinQuality`, `roadLook`, `multilayer`, `slabs`, `fountainJets`, `lights`, `vegetationAlphaFloor`.
- Python : `tools/unreal/rg_scene.py` `describe_stage(id)` renvoie ces clés telles quelles (aucune lecture de `materials_look.json`).
