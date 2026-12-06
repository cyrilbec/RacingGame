# Contrat — vocabulaire générique de la description de spéciale

Lu par les prompts 01 à 07. Types dans `src/RacingGame.Host.Contract` (données et énumérations seulement) ; JSON `materials_look.json` v2 (clé `"version": 2`) ; noms JSON en camelCase des noms C#. Remplace les 18 clés ; `roles.road`, `roles.soilLook`, `roles.hiddenNodes`, `values.multilayer` restent.

| Type C# | Champs | Remplace |
|---|---|---|
| `MaterialOverride` | `Match` (liste de noms de matériaux) ; `AlphaMode?` (`GltfAlphaMode` : `Opaque`, `Mask`, `Blend`) ; `AlphaCutoff?` ; `RoughnessFactor?` ; `SpecularFactor?` ; `DoubleSided?` ; `Shadows?` (`ShadowMode` : `Default`, `TwoSided`, `Off`) ; `Anisotropic?` (bool) | `opaque`, `matte`, `posters`, `underpassCasters` |
| `SurfaceLayer` | `Kind` (`SurfaceLayerKind` : `Streaks`, `SlabTint`, `WallBlocks`, `SoilDetail`, `RoadTone`) ; `Match` ; `MinQuality` (`HostRenderQuality`) ; paramètres par type ci-dessous | `streaks`, `streakStrength`, `slabs`, `walls`, `soilOverrides`, `roadLook`, `familiesMinQuality` |
| `GroundLook` | `Style` (`GroundStyle`, valeurs actuelles de `grass.style`) ; `Tint` ; `MaxLuma` ; `Backlight` | `grass` |
| `VegetationLook` | `AlphaCutoffFloor` | `vegetationAlphaFloor` |
| `WaterSurface` | `Kind` (`WaterKind` : `Sea`, `Pool`, `Fountain`) ; `Match` | `water` |
| `NodeBehavior` | `Kind` (`NodeBehaviorKind` : `WindSway`, `KeepFullDetail`) ; `Nodes` ; `Amplitude?`, `Frequency?` (vent, valeurs par défaut du shader de drapeau de Godot) | `flagNodes`, `fullDetail` |
| `Emitter` | `Kind` (`EmitterKind` : `WaterJet`) ; `At` (ISO) ; `Height` ; `Lean` | `fountainJets` |
| `PunctualLight` | `Kind` (`LightKind` : `Point`) ; `Position` (ISO) ; `Color` ; `Range` ; `Energy` ; `CastsShadows` | `lights` |

Paramètres de `SurfaceLayer` : `Streaks` {`Strength`} ; `SlabTint` {`Tint`, `Cells` (u, v)} ; `WallBlocks` {`AlbedoMax`, `JointSpacing`, `Top`, `Wear`} ; `SoilDetail` {`Tile`, `Relief`, `Pebble`, `TintScale`} ; `RoadTone` {`Albedo`, `Roughness`}. `MinQuality` reçoit la valeur de `familiesMinQuality` pour les calques issus des familles.

`StageLook` (dans `StageSceneInfo`) : `Materials`, `Layers`, `Ground`, `Vegetation`, `Water`, `Nodes`, `Emitters`, `Lights`.

Unreal : `tools/unreal/rg_vocab.py` généré depuis les énumérations (comme `rg_frame_view.h`) ; `HANDLERS = {("SurfaceLayerKind", "Streaks"): fn, …}` dans l'import ; chaque gestionnaire journalise `applied <Enum>.<Valeur> <nombre>`.
