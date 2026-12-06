# Contrat — description de scène (Frontend et Host)

Lu par les prompts 01 à 04 et 06. Un prompt peut ajouter un membre, pas en renommer. Repère ISO 8855 et unités SI, unité en suffixe. Un fichier de contenu écrit en repère Godot se convertit à la lecture par `EngineCoordinates` (préréglage Godot), jamais à la main.

## `RacingGame.Frontend.Scene` (nouveau dossier `src/RacingGame.Frontend/Scene/`)

| Type | Origine (transcription fidèle, mêmes formules, même ordre) | Membres |
|---|---|---|
| `enum SurfaceFamily` | Godot `Track/SurfaceFamilies.cs` ~9 | mêmes noms, même ordre (10 valeurs) |
| `sealed class SurfaceFamilyRules` | `SurfaceFamilies.Read*`, `Classify` ~209 | `static SurfaceFamilyRules Read(IContentStore store, string stageId)` ; `SurfaceFamily Classify(string materialName)` |
| `readonly record struct StageLookSettings` | `Assembly/StageLook.cs` `Load` ~18 | un champ par clé lue (exposure, ssaoIntensity, contactShadows, shadowAtlasHaut…), mêmes bornes ; `static StageLookSettings Read(IContentStore, string stageId)` |
| `readonly record struct Underpass` | `WorldEnvironmentBuilder.AddUnderpasses` ~136 | champs du record Godot, positions en mètres ISO ; `static Underpass[] Read(IContentStore, string stageId)` |
| `static class ScatterHash` | `GrassBlades.Hash` ~454, `RoadScatter.Hash` ~477, `HashChunk` ~454 | `uint Hash(...)` (signature de Godot), `ulong HashChunk(ReadOnlySpan<byte>)` ; LCG 1103515245, masque 0xFFFFFF ; FNV 1099511628211 |
| `sealed record GrassLayout` | constantes de `GrassBlades.cs` | `ChunkMeters` 6, `RadiusMeters` 80, `MarginMeters` 3, `ShadowMeters` 5, `FullDensityMeters` 9, `SparseDensityMeters` 40, `FarDensity` 0,25, `PointsPerSide` 48, `BladesPerTuft` 8, `Step` 16 ; `static readonly GrassLayout Default` |
| `readonly record struct PlantInstance` + `static class VegetationLayout` | `VegetationField.TryAttach` ~67 (choix d'espèce et de variante, pose) | `PlantInstance(string Species, int Variant, Vector3 PositionMeters, float YawRad, float Scale)` ; `static PlantInstance[] Read(IContentStore, string stageId)` |
| `readonly record struct TracksideInstance` + `static class TracksideLayout` | `TracksideField` (cellules 25 m, LOD 30 et 90 m, `ReadLodMeters`) | `TracksideInstance(string Asset, Vector3 PositionMeters, float YawRad, float Scale, int Cell)` ; `float NearLodMeters`, `FarLodMeters` |
| `readonly record struct Ribbon` + `static class RibbonLayout` | `RoadRibbons.TryAttach` ~29 (`ribbons.json`) | type (manhole, crosswalk, joint, patch, stain), points en mètres ; constantes `CellMeters` 100, `LiftMeters` 0,002, `MinJointMeshMeters` 0,12 |
| `static class VergeMap` | `Track/VergeField.cs` `Build` ~64 | `byte[] Build(ReadOnlySpan<float> triangles, …)` (paramètres de Godot) |
| `sealed class StageSceneDescription` | agrégat | `Families` (nom de matériau → `SurfaceFamily`), `Look`, `Underpasses`, `Grass`, `Plants`, `Trackside`, `Ribbons` ; `static StageSceneDescription Describe(IContentStore store, string stageId)` |
| `sealed class TscnReader` | `RacingTscn::Read` (Unreal, RacingTscn.cpp ~32) et `VehicleModelNormalizer.gd` (`_attach_steering_wheel` ~104) | `static TscnScene Read(string text)` : nœuds (nom, parent, transformation, groupes) |
| `sealed class VehicleSceneDescription` | `Vehicle/VehiclePackageLoader.cs` (`ReadSurfaceSettings` ~24, rôles, peinture) + `TscnReader` | `DriverEyeMeters` (`Vector3`, nœud `DriverEye`), `SteeringPivotMeters`, `WheelNodes[4]`, `Groups`, `PaintRoles`, `SurfaceSettings` ; `static VehicleSceneDescription Describe(IContentStore, string vehicleId)` |

## `RacingGame.Host`

- `StageSceneInfo` et `VehicleSceneInfo` : copies en types de `Host` (structs et tableaux, `System.Numerics` admis), remplies une fois à la composition.
- `SessionInfo.StageScene` et `VehicleInfo.Scene` : nouveaux membres, lus une fois après la création, comme le reste de `SessionInfo`.
- Aucun type de `Frontend` dans une signature publique (« frontière : surface de l'hôte »).
