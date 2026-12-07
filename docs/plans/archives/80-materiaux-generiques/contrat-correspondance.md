# Contrat — correspondance des anciennes clés (migration)

Lu par les prompts 01 et 02. Source des formes : `src/RacingGame.Frontend/Scene/StageRoles.cs` (l.15-108), `StageValues.cs` (l.35-73) ; application Godot : `src/clients/RacingGame.Client.Godot/Track/StageMaterials.*.cs`.

| Ancienne clé | Spéciales | Nouvelle forme |
|---|---|---|
| `opaque` | daytona, long_beach | `MaterialOverride { Match, AlphaMode = Opaque }` |
| `matte` (grass.matte) | imola, road_atlanta, daytona | `MaterialOverride { Match, RoughnessFactor = 1, SpecularFactor = 0 }` (valeurs lues dans `StageMaterials.Grass.cs:148`) |
| `posters` (walls.posters) | imola, road_atlanta, daytona, long_beach | `MaterialOverride { Match, Anisotropic = true }` |
| `underpassCasters` | imola, road_atlanta, long_beach | `MaterialOverride { Match, Shadows = TwoSided }` (`WorldEnvironmentBuilder.cs:134`) |
| `streaks` + `streakStrength` | sebring (0,3), long_beach (0,22) | `SurfaceLayer { Streaks, Match, Strength }` |
| `slabs` | sebring | `SurfaceLayer { SlabTint, Tint, Cells }` |
| `walls` | imola, road_atlanta, daytona, long_beach | `SurfaceLayer { WallBlocks, Match, … }` |
| `soilOverrides` | imola, road_atlanta, daytona | un `SurfaceLayer { SoilDetail }` par entrée |
| `roadLook` | imola, road_atlanta, daytona | un `SurfaceLayer { RoadTone }` par entrée |
| `familiesMinQuality` | les 5 | `MinQuality` des calques de famille |
| `grass` | les 5 | `GroundLook` |
| `vegetationAlphaFloor` | imola, long_beach (+ à vérifier) | `VegetationLook.AlphaCutoffFloor` |
| `water` | long_beach | `WaterSurface` par entrée |
| `flagNodes` | sebring, daytona, road_atlanta, long_beach | `NodeBehavior { WindSway }` |
| `fullDetail` | imola, road_atlanta, long_beach | `NodeBehavior { KeepFullDetail }` |
| `fountainJets` | long_beach | `Emitter { WaterJet }` par jet |
| `lights` | long_beach | `PunctualLight { Point }` par lumière |
