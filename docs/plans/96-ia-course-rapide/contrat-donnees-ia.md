# Contrat — données précalculées de l'IA

Lu par les prompts 01, 03, 04. Un prompt peut ajouter un champ, pas en renommer.

## Fichier

`content/stages/<stageId>/ai/<vehicleId>.json`, un par couple voiture/circuit en boucle, JSON indenté (2 espaces), culture invariante.

```json
{
  "schemaVersion": 1,
  "vehicleId": "mercedes_amg_gt3",
  "stageId": "sebring",
  "algorithmRevision": 1,
  "solverRevision": 0,
  "sourceHash": "<64 hex minuscules>",
  "capability": { "accelerationMps2": [..], "decelerationMps2": [..], "lateralBaseG": 0, "lateralPerSpeedSqG": 0, "maxSpeedMps": 0 },
  "corridor": { "spacingMeters": 5, "limits": "Curbs", "nodeCount": 0 },
  "lineOffsetsMeters": [..],
  "speedScale": [..],
  "pace": 0,
  "targetSpeedMps": [..], "steerFeedforwardRad": [..], "longitudinalFeedforward": [..],
  "referenceLapSeconds": 0,
  "strength": [ { "strength": 0.80, "speedFactor": 0, "lapSeconds": 0 }, … 0.85, 0.90, 0.95, 1.00 ]
}
```

## Types (`src/RacingGame.AI/AiTrackData.cs`, `AiTrackDataFile.cs`)

- `public sealed record AiStrengthPoint(float Strength, float SpeedFactor, float LapSeconds)`.
- `public sealed record AiTrackData` : `VehicleId`, `StageId`, `int AlgorithmRevision`, `int SolverRevision`, `string SourceHash`, `DriverCapability Capability`, `float CorridorSpacingMeters`, `TrackLimits Limits`, `int NodeCount`, `IReadOnlyList<float> LineOffsetsMeters`, `IReadOnlyList<float> SpeedScale`, `float Pace`, `OptimalTrajectory Trajectory` (anticipations et vitesses par nœud, type du plan 97), `float ReferenceLapSeconds`, `IReadOnlyList<AiStrengthPoint> Strength` (5 points, forces croissantes).
  - `public const int CurrentAlgorithmRevision = 1;` (s'incrémente quand le pilote, la loi de force ou la recherche changent les chronos).
  - `float SpeedFactorAt(float strength)` : force bornée à [0,80 ; 1,00], interpolation linéaire entre points.
- `public static class AiTrackDataFile` :
  - `string PathFor(string contentRoot, string stageId, string vehicleId)`.
  - `string SourceHash(ReadOnlySpan<byte> vehicleJson, ReadOnlySpan<byte> stageJson, int algorithmRevision)` : SHA-256 de `vehicleJson ‖ 0x00 ‖ stageJson ‖ 0x00 ‖ algorithmRevision` (int32 petit-boutiste), hexadécimal minuscule. `vehicle.json` = `content/vehicles/<id>/vehicle.json`, `stage.json` = `content/stages/<id>/stage.json`, octets bruts du fichier.
  - `void Save(string path, AiTrackData data)` (écriture atomique : fichier temporaire puis remplacement).
  - `AiTrackDataStatus TryLoad(string contentRoot, string stageId, string vehicleId, out AiTrackData? data)` ; `enum AiTrackDataStatus { Ok, Missing, Stale, Invalid, SolverChanged }`. `Stale` : empreinte ou `algorithmRevision` différents ; `SolverChanged` : seul `solverRevision` ≠ `SolverRevision.Current` (données rendues quand même) ; `Invalid` : schéma, tailles (`lineOffsetsMeters` et `speedScale` = `nodeCount`), 5 points de force croissants.
- `RacingLine AiTrackData.CreateLine(StageSetup stage)` : `DrivableCorridor(stage, TrackLimits→CorridorOptions avec CorridorSpacingMeters)` ; `Count` ≠ `NodeCount` → `InvalidOperationException` (données à régénérer).

## Source

Ligne, vitesses, anticipations, capacité et `ReferenceLapSeconds` (= `lapSeconds`) viennent de `content/stages/<stageId>/ai/<vehicleId>.optimal.json` (plan 97, `OptimalTrajectoryFile`), jamais d'un nouveau calcul d'`OptimalLapSearch`. Le fichier `.json` du plan 96 n'ajoute que la table de force.

## Loi de force (`src/RacingGame.AI/StrengthLaw.cs`)

`public static class StrengthLaw { public const float Min = .80f, Max = 1f, Gain = .35f, DefaultStrength = .90f; public static float LapRatio(float s) => 1f + Gain * (1f - Clamp(s)); }` ; temps visé `T(s) = ReferenceLapSeconds · LapRatio(s)`. Points calibrés : 0,80 ; 0,85 ; 0,90 ; 0,95 ; 1,00.
