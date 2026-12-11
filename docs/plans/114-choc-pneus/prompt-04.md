# Prompt 04 — Option launcher « barrières de pneus déformables »

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-option.md](contrat-option.md).

- Objectif et périmètre : option `simulation.tireBarriers`, réglage, setter, transport jusqu'à `TireBarrierManifest.Load`, filtrage des objets `tireBarrier`, scénario `TireBarrierOptionOff`, `ExpectedIds`.
- Fichiers de départ : `src/RacingGame.Host/Options/OptionCatalog.Simulation.cs` (option `simulation.tracksidePhysics` du plan 113 comme modèle), `src/RacingGame.Frontend/Settings/SimulationSettings.cs`, `src/RacingGame.Host/ControlsService.cs` (`SetTracksidePhysics`), `src/RacingGame.Session/StagePackage.cs` (~100) et le chemin du paramètre `TracksidePhysics` jusqu'à lui (suivre ses usages), `src/RacingGame.Session/TireBarrierManifest.cs` (`Load` 13-154, famille ~46, `Split` 235-255), `src/RacingGame.Physics.Headless/OptionsScenarios.cs` (~23), `BitHasher` (`SolverFingerprintScenarios.cs:~332`, usage type `AdversairesScenarios.cs:108-132`).
- Ne pas modifier `ChocPneusScenarios.cs`, `TireBarrierScenarios.cs`, `TireBarrierHysteresisScenarios.cs`, `OptionsScenarios.cs` hors `ExpectedIds`, ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=TireBarrier|ChocPneus|Options`.
- Critère de sortie : ces scénarios verts, `TireBarrierOptionOff` compris ; Acquis : identifiant, membre de réglage, setter, nom du paramètre de `Load`.
