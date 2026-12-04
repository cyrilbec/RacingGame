# Prompt 11 — Commandes dans l'hôte : capture, calibration, assistant

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : section « Capture » du contrat et les membres `BeginCapture`, `BeginCalibration`, `StartWizard`, `Capture`, `ChooseCandidate`, `ConfirmMeasure`, `ResolveConflict`, `CancelCapture`, `BeginIdentification`, `NotifyKeyPress`, `SetFocused` de `HostControls`.
  - `Controls/CaptureSession.cs` (interne) : la machine d'états de `ControlsScreen.Capture.cs` portée sans type Godot, avancée par `HostUserData.Update(deltaSeconds)` : mêmes phases, délais (0,55 s), seuils (`InputCapture.Observe`), médiane, points de mesure, annulations d'office.
  - Différence voulue avec l'écran : la validation se fait à la fin de chaque capture ; conflit → phase `Conflict`, `ResolveConflict(true)` écrit les deux changements en une fois. L'assistant (ordre de `ControlsScreen.Bindings.cs` ~239-265) remplace d'office.
  - `Prompt` : textes de consigne de l'écran d'origine, repris tels quels.
  - Aucune allocation dans `Update` hors changement de phase.
- Fichiers de départ : `src/RacingGame.Host/Controls/` (prompt 10), `src/RacingGame.Client/ControlsUi/ControlsScreen.Capture.cs` (~8-399), `ControlsScreen.Bindings.cs` (~239-265, ~334), `ControlsScreen.cs` (~170-179), `src/RacingGame.Controls/InputCapture.cs` (~45-51), `AxisCalibration.cs` (~6-7), `BindingResolver.cs` (~33), `ControlDevices.cs` (`DeviceMatcher` ~66-99), `SimulatedControlBackend.cs`.
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=contrôles : capture|contrôles : conflit|contrôles : calibration|contrôles : profils|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : ces scénarios verts ; 500 lignes par fichier.
