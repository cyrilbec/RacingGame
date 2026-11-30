# Prompt 02 — Runtime dans Controls, matériel injecté

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-materiel.md](contrat-materiel.md).

- Objectif et périmètre : déplacer `CadenceTimer` dans `Session`, créer `IForceFeedbackHardware` et sa fabrique, déplacer `ForceFeedbackRuntime` et `UnavailableForceFeedbackOutput` dans `RacingGame.Controls`, adapter `DirectInputWheelService`, `ControlsService` et les appelants. **Comportement identique** : même ordre des opérations, mêmes threads, mêmes textes. Pas de catalogue de processeurs ici (prompt 03).
- Fichiers de départ : `src/RacingGame.Controls.DirectInput/ForceFeedbackRuntime.cs` (constructeur ~l.37-56, `RunWithoutNativeDevice` ~l.99, `Tick` ~l.141, `Preview` ~l.212, `FinishTest` ~l.244, `SelectOutput` ~l.252, `UnavailableForceFeedbackOutput` ~l.296) ; `src/RacingGame.Controls.DirectInput/WindowsWheelPlatform.cs` (`CadenceTimer` ~l.22-53, `DllImport` ~l.64-70) ; `src/RacingGame.Controls.DirectInput/DirectInputWheelService.cs` (classe ~l.13, constructeur ~l.57, `SelectOutput` ~l.104, `Run` ~l.230-255) ; `src/RacingGame.Host/ControlsService.cs` (~l.91, ~l.105, ~l.394) et `ControlsService.Driving.cs` ~l.32 (`HasDirectInput`) ; client : `src/RacingGame.Client/Controls/ControlsHost.cs`, `src/RacingGame.Client/Gameplay/ForceFeedbackPanel.cs`, `ControlsScreen.Feedback.cs` (usings et membres renommés seulement) ; headless : `DirectInputRuntimeScenarios.cs` (~l.18, ~l.90 : nouveau constructeur, `null` pour le matériel).
- Règles d'architecture : `RacingGame.Controls` dépend déjà de `Session` et `ForceFeedback` ; aucune référence de projet ajoutée. Le code natif reste dans `Session` et `Controls.DirectInput` (scénario « architecture »).
- Ne pas modifier les valeurs ni les seuils des scénarios FFB et runtime ; seul l'appel au constructeur change dans `DirectInputRuntimeScenarios`. Un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=runtime DirectInput|traitement, rejeu et cycle de vie|architecture|Fréquence FFB temps réel` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : `ForceFeedbackRuntime.cs` absent de `Controls.DirectInput` ; aucun `using RacingGame.Controls.DirectInput` dans le runtime ; scénarios verts ; build du client Godot compilé (`dotnet build src/RacingGame.Client -c Release`, code de retour seul).
