# Prompt 12 — Retour de force : réglage au volant et test d'effet

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre :
  - section « Réglage au volant » de contrat-options.md : quatre valeurs ajoutées à la fin de `ControlActionKind` et à `ControlCatalog` ; `FfbTuner` (interne) ; distribution dans `RunSideAction` ; notices ; l'action `FfbSettings` annonce le réglage sélectionné au lieu d'émettre `ToggleFfbPanel` ;
  - `HostControls` : `FeedbackStatus`, `FeedbackOutputs`, `SelectFeedbackOutput`, `StartFeedbackTest`, `StopFeedbackTest`, `IsFeedbackTestRunning` (contrat-controles.md) ; le test exige aujourd'hui l'état d'édition du service (`ForceFeedbackRuntime` ~92-105) : `HostControls` le lève le temps du test.
  - Changement de profil (`SelectProfile`) → `OptionCatalog.Revision` incrémenté, états `controls.*` et `ffb.*` recalculés.
  - Résultat attendu : en roulant, les boutons affectés changent le réglage FFB sélectionné, la valeur s'affiche au HUD (notice), elle est persistée dans le profil. Le panneau de réglages FFB de Godot ne s'ouvre plus (son code est retiré au prompt 21) ; le HUD de télémétrie reste.
  - Comportements touchés : profils existants (les nouvelles actions sont sans liaison), liste des actions de l'écran des commandes, `RacingGameRoot` (`ToggleFfbPanel` ~364 n'arrive plus).
- Fichiers de départ : `src/RacingGame.Host/Options/` (`FfbTuner.cs` à créer), `ControlsService.Driving.cs` (~81-101), `GameHost.Compose.cs` (~137, ~211-216), `GameHost.cs` (`RaiseNotice` ~305), `src/RacingGame.Controls/ControlCatalog.cs` (~8-12, ~60-90), `ForceFeedbackRuntime.cs` (~88-105, ~234-264), `src/RacingGame.Host/Controls/HostControls.cs`, `src/RacingGame.Client/ControlsUi/ControlsScreen.Feedback.cs` (~41-72, ~156-177).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=options : réglage|contrôles : test|contrôles : ffb|options : catalogue|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : ces scénarios verts ; empreinte inchangée.
