# Prompt 08 — Tableau de bord, chrono, HUD de conduite

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : remplir `Dashboard`, `Stage`, `Inputs` ; les écrans de tableau de bord, les voyants, le HUD de conduite et la rangée d'entrées ne lisent plus `DashboardSignals`, `StageStatus` ni `InputHud`.
  - Tests d'abord : « frontière : équivalence tableau de bord » : les 29 valeurs et le masque de `Dashboard` égalent `DashboardSignals` ; `DashboardSignalId` jumelle `DashboardSignal` (mêmes noms et valeurs, comparés par réflexion) ; `Stage` égale `StageStatus` (dont meilleur temps, progression, portes) ; `Inputs` égale `ControlsService.InputHud` pour une suite de commandes scriptée.
  - Les signaux `lapDeltaSeconds` et `stageState`, aujourd'hui écrits par le client dans `DashboardSignals` (`RacingGameRoot.cs` ~264), sont écrits par l'hôte avant publication. `DashboardSignalIds.TryGetIndex(string name, out int index)` (dans `RacingGame.Host`) traduit les identifiants de chaîne de `vehicle.json` pour les voyants.
  - Migrer `DashboardScreen.cs`, `GenericDashboardScreen.cs`, `AmgDashboardScreen.cs`, `Gt3DashboardScreen.cs`, `LapTimerDashboardScreen.cs` (parties signaux et chrono), `VehicleDashboardLights.cs` (~76-92), `VehicleView.Dashboard.cs`, `VehicleView.Wheels.cs` (~195 `RainLight`), `MinimalHud.cs` (carburant, `LowFuel`, vitesse, rapport, chrono ~283-347), `RacingGameRoot.cs` (~255-270).
- Fichiers de départ : `src/RacingGame.Client/Vehicle/DashboardScreen.cs`, `VehicleDashboardLights.cs`, `src/RacingGame.Client/Gameplay/MinimalHud.cs`, `RacingGameRoot.cs`, `src/RacingGame.Physics/Dashboard/DashboardSignals.cs`, `src/RacingGame.Host/FrameViewBuilder.cs`.
- Cliquet : retirer les lignes des fichiers migrés.
- Scénarios d'itération : `RG_ONLY=frontière|host` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, empreinte inchangée.
