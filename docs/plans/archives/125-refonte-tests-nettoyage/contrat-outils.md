# Contrat — modes outils déplacés vers DevTools

Lu par les prompts 04, 05, 06 et 08. Les noms des drapeaux, leurs arguments et leurs variables (`CAL_*`) sont inchangés. Seul l'exécutable change.

| Prompt | Drapeaux | Point d'entrée actuel | Nature | Appelants à mettre à jour |
|---|---|---|---|---|
| 04 | `--write-session` | `SessionWriter.Run` | pur | `tools/godot/hitch-lap.ps1`, `tools/godot/verify_vehicle.gd` |
| 04 | `--ffb-replay` | `FfbReplay.Run` | pur | `.claude/skills/auto-plan/preuves.md`, `docs/force-feedback.md` |
| 04 | `--ffb-benchmark cpu\|realtime` | `FfbPhysicsBenchmark.Run`, `FfbRealtimeCadenceBenchmark.Run` | pur | docs qui le citent |
| 04 | `--road-frames` | `RoadFramesTool.Export` | pur | `tools/content/assetto_corsa/import-ac-track.ps1`, `tools/content/build-trackside.ps1`, `tools/content/bake-road-uv.ps1`, `tools/content/trackside/build_kerbs.py`, `.claude/skills/import-circuit/` |
| 04 | `--bank-report` | `BankReportTool.Report` | pur | docs |
| 04 | `--ai-diagnose` | `OptimalLapDiagnosis.Run` | pur | docs |
| 04 | `--lap` | `LapDriver.Report` (`LapDriver` est déjà dans Harness) | pur | docs |
| 05 | `--build-rubber-map`, `--car-laps`, `--spread`, `--seed` | `RubberBaselineTool.Build` | mêlé | `import-ac-track.ps1` |
| 05 | `--build-drainage-map` | `DrainageMapTool.Build` | mêlé | `import-ac-track.ps1` |
| 05 | `--replay-info`, `--ai-lap`, `--record`, `--ai-mode` | `ReplayScenarios.Info`, `ReplayScenarios.RecordAiLap`, `ReplayScenarios.RecordOptimalLap` | mêlé | `tools/verify.ps1`, `tools/content/assetto_corsa/validate-ac-track.ps1`, `tools/godot/hitch-lap.ps1`, `.claude/skills/auto-plan/preuves.md` |
| 05 | `--export-mltp` | `MltpExport.Run` | mêlé | `tools/ai/` s'il le cite |
| 05 | `--check-vehicle` | `VehicleContractScenarios.Check` | mêlé | `tools/content/validate_vehicle_schema.py`, `content/vehicles/README.md` |
| 05 | `--chassis metrics\|queries\|cpu` | `ChassisContactScenarios.Measure` | mêlé | docs |
| 06 | `--calibrate` (`CAL_BALANCE`, `CAL_TRAIL`, `CAL_*_DEBUG`, `CAL_TRAIL_CLOSED`, `CAL_TRAIL_VARIANTS`) | `CalibrationScenarios.Report`, `ReportBalance`, `ReportTrailBrake` | mêlé | `docs/vehicle-calibration.md` |
| 06 | `--calibrate-real`, `--group`, `--wetness-ref-mm` | `HandlingBenchScenarios.Report` | mêlé | docs |
| 06 | `--limit`, `--limit-wet` | `LimitBenchScenarios.Report`, `LimitBenchScenarios.ReportWet` | mêlé | docs |
| 06 | `--offtrack-calibration` | `SoilScenarios.ReportCalibration`, `OffTrackGripScenarios.ReportCalibration` | mêlé | `tools/content/surfaces/calibrate_offtrack.py` |
| 06 | `--damage-report` | `DamageScenarios.Report` | mêlé | `docs/degats.md` |
| 06 | `--calibration-report` (nouveau) | voir le contrat de calibrage | — | — |

Les fichiers `.cs` cités par chaîne dans `tools/content/assetto_corsa/register_stage.py` et `audit_stage.py` suivent leur fichier s'il est déplacé.

Pour trouver les appelants restants d'un drapeau : `rg -l -- "<drapeau>" tools .claude docs content src README.md AGENTS.md`, en excluant `docs/plans/archives`. Un appelant de doc se corrige au même prompt que son drapeau.

Lancement de contrôle, une fois par drapeau déplacé :
- les modes **en lecture seule** se lancent sur des données du dépôt : `--replay-info` sur un fichier de `src/RacingGame.Physics.Headless/replays/`, `--bank-report sebring`, `--road-frames sebring <scratchpad>/rf.json`, `--check-vehicle 2024_porsche_992_gt3_r` ;
- les modes **qui écrivent dans `content/`** ne se lancent pas (`--build-rubber-map`, `--build-drainage-map`, `--write-session` dans le dossier utilisateur Godot) : seule leur analyse d'arguments est vérifiée, par un argument manquant qui doit rendre le code 2.
