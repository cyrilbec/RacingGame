# Prompt 02 — Scénarios « pause : », « contrôles : », entrées et surfaces vides

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md), [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : tests d'abord, comme le prompt 01. Déclarer les types publics des deux contrats : `HostKeys` (constantes complètes), `HostPointerEvent`, `GameHost.NotifyPointer`, `HostPauseState`, `GameHost.PauseState`, `GameHost.ResumeCountdown` (`float`), `HostEventKind.QuitRequested = 4`, `HostControls` et tous ses types, `HostFfbPoint`, `HostOptions.SimulatedControls`, `HostSimulatedControls`, `GameHost.SimulatedControls` ; corps `throw new NotImplementedException()`. Écrire dans `src/RacingGame.Physics.Headless/` : `PauseScenarios.cs` (« pause : »), `InputFrontierScenarios.cs` (« frontière : clavier de l'hôte », « frontière : rejeu », « frontière : caméra libre »), `ControlsHostScenarios.cs` (« contrôles : »), enregistrés dans `Program.cs`, d'après les tableaux des deux contrats.
  - Les scénarios lisent `GameHost.PauseState` et `ResumeCountdown`, pas `FrameView` (champs créés au prompt 08). `contrôles : présentation` et `contrôles : télémétrie FFB` sont écrits au prompt 13, avec leurs champs.
  - `frontière : clavier de l'hôte` : la partie « surface » échoue tant que le prompt 07 n'est pas fait, c'est attendu.
  - « contrôles : » : `SimulatedControlBackend` (aucun matériel), dossiers temporaires (`RACINGGAME_USERDATA`), `HostUserData.Open` avec une fenêtre nulle.
  - Rejeu des scénarios : replay produit par le harnais existant (modèle des scénarios de rejeu de `Program.cs`).
  - `tools/rg-only-map.txt` : `src/RacingGame.Host/Controls/**` → `contrôles :|frontière|architecture` ; `PauseArbiter.cs`, `InputRouter.cs`, `HostKeys.cs` → `pause :|frontière|architecture`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Program.cs`, `GameHostScenarios.cs`, `RealtimeLoopScenarios.cs` (~66, pause), `NativeHostScenarios.cs` (« natif : touches », valeurs des 62 éléments), `src/RacingGame.Host/HostEvents.cs` (~38), `HostOptions.cs`, `GameHost.cs` (~237-252), `src/RacingGame.Controls/SimulatedControlBackend.cs`, `src/RacingGame.Host.Native/NativeKeys.cs`.
- Scénarios d'itération : `RG_ONLY=pause|contrôles|frontière|architecture`.
- Critère de sortie : build vert ; nouveaux scénarios rouges seulement par `NotImplementedException` (ou membre encore présent pour la surface) ; empreinte inchangée.
