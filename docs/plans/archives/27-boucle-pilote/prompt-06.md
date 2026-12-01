# Prompt 06 — Garde de finitude et défaut publié

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-defaut.md](contrat-defaut.md).

- **Objectif et périmètre** : sections « Session » et « Hôte » du contrat. Le client n'est pas touché (prompt 07).
- **Fichiers de départ** :
  - `src/RacingGame.Session/PhysicsSession.cs` : `AdvanceCore` l.190-248, `solver.Step` l.204 ;
  - `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` : `VehicleState` l.18-19, `VehicleFrame` l.55 ;
  - `src/RacingGame.Session/RealtimePhysicsLoop.cs` : `_failure` l.18, `TakeFailure` l.147, `catch` l.250-254 ;
  - `src/RacingGame.Host/HostEvents.cs` : enum ~l.36, `Enqueue*` l.77-83 ;
  - `src/RacingGame.Host/FrameView.cs` l.72-100 et `FrameViewBuilder.cs` (`Fill` l.30, `Version` l.37) ;
  - `src/RacingGame.Host/GameHost.Tick.cs` ~l.63-115 et `GameHost.cs` `ReportFailure` l.249-252 ;
  - `src/RacingGame.Host/README.md` l.19-27 ; `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` l.139-~180.
- **Scénario nouveau** `défaut de simulation : NaN injecté`, dans `SimulationFaultScenarios.cs` :
  - modèle de pneu factice (modèle : `TireForceModelScenarios.cs`, `CountingModel` l.50, `Launch` l.80-84) qui rend `NaN` à partir du 500ᵉ appel ;
  - boucle temps réel avec ce solveur, et `SteeringTorqueSample` lu par un `ForceFeedbackProcessor` ;
  - attendu : `HasFailed` vrai ; `SimulationFaultException.Tick` dans les 5 pas suivant la première sortie non finie ; aucune publication non finie ; couple FFB nul en moins de 35 ms.
- **Scénario nouveau** `défaut de simulation : publié par l'hôte` : `GameHost` headless avec la fabrique de simulation des options (chercher `SimulationFactory` dans `src/RacingGame.Host/HostOptions.cs` et `GameHost.Compose.cs`). Attendu : un seul `HostEvent` `SimulationFault` ; `view.Health.Faulted == 1`.
- Le champ `Health` est déclaré lu par le client dans `FrontiereClientScenarios` (`ReadElsewhere` ~l.172) jusqu'au prompt 07, qui le lit réellement.
- **Scénarios d'itération** : `RG_ONLY=défaut de simulation|frontière|Empreinte du solveur|Session` ; fin de prompt : headless complet.
- **Critère de sortie** : scénarios verts ; empreintes inchangées ; `FrameView.CurrentVersion == 3`.
