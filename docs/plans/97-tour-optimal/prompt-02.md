# Prompt 02 — Export piste, voiture et essais d'identification

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-export.md](contrat-export.md).

- Objectif : commande headless `--export-mltp` qui écrit `track.json`, `vehicle.json` et `ident.json` conformes au contrat.
- Fichiers de départ : `src/RacingGame.AI/DrivableCorridor.cs`, `src/RacingGame.AI/TrackLimits.cs` (`CarHalfWidthMeters`), `src/RacingGame.Physics/Contracts/VehicleSpecs.cs` (masse ~14, CdG ~32, aéro ~65), `src/RacingGame.Physics.Headless/CalibrationScenarios.cs` (`MeasureEnvelope` ~387 : modèle des essais en ligne droite), télémétrie par roue : `src/RacingGame.Physics/Contracts/PhysicsTelemetry.cs`. Code dans `src/RacingGame.Physics.Headless/MltpExport.cs` (+ `MltpIdentificationRuns.cs` si > 500 lignes ; règle non appliquée au headless mais garder lisible).
- Essais : pneus partis des couvertures (`TireStartConditions.Optimal(in specs, 20f)`) puis montée en charge (`MltpIdentificationRuns.Warm`), puis chaque essai sur l'ovale ou une piste plane synthétique ; skidpad par rampe de braquage de 0,5 °/s au volant à vitesse régulée.
- Scénarios (`src/RacingGame.Physics.Headless/MltpExportScenarios.cs`) : « optimal : export piste » (Imola : nœuds = `DrivableCorridor.Count`, courbure intégrée ≈ 2π sur la boucle à 1 % près, `left > right`) ; « optimal : export identification » (GT3 R : appui croissant avec v², skidpad avec un maximum de `Fy/Fz` par essieu, `ggv` cohérent avec `MeasureEnvelope` à 2 %).
- Scénarios d'itération : `RG_ONLY=optimal : export`.
- Reprise (après le plan 98) : `--export-mltp`, `MltpExport.cs`, `MltpIdentificationRuns.cs` et `MltpExportScenarios.cs` existent ; `Warm` part des couvertures et « optimal : export identification » exige `reachedOptimal`. Relancer, corriger seulement ce que le plan 98 a cassé ; noter les températures de `warmup`.
- Critère de sortie : scénarios verts ; export de GT3 R / Imola et Mercedes / Sebring dans `artifacts/optimal/`, durée de l'export notée.
