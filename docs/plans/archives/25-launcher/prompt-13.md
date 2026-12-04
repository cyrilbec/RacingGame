# Prompt 13 — Lectures de présentation et télémétrie FFB

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : section « Lectures de présentation » du contrat. D'abord les scénarios « contrôles : télémétrie FFB » et « contrôles : présentation » (vus rouges), puis :
  - champs de `FrameView` (`Transmission`, bloc `Ffb`, et les lectures du tableau qui manquent) par la procédure « Ajouter un champ à FrameView » du README de `Host`, `rg_frame_view.h` régénéré ;
  - `HostBuffers.GearDiagnostic`, `FfbStatus`, `FfbTelemetry`, `FfbTelemetryCount` ; `HostFfbPoint` rempli depuis `ForceFeedbackHistory.CopyLatest` quand le HUD de télémétrie est visible, toutes les 0,05 s ;
  - client Godot : `RacingGameRoot.Presentation.cs` lit ces champs au lieu de `ControlsService` (sa ligne de `frontiere-acces.txt` retirée) ; `ForceFeedbackGraph` et la partie télémétrie de `ForceFeedbackPanel` lisent `HostBuffers` et `FrameView` (ligne `ForceFeedbackGraph.cs|ForceFeedback` retirée). `ForceFeedbackPanel` garde sa partie réglages jusqu'au prompt 21.
  - Résultat attendu : HUD de télémétrie FFB, HUD d'entrées et libellé de transmission identiques à avant.
  - Aucune allocation par `Tick`.
- Fichiers de départ : `src/RacingGame.Host/ControlsService.cs` (~98-123), `ControlsService.Driving.cs` (~11-49), `HostBuffers.cs`, `FrameView.cs`, `FrameViewBuilder.cs`, `GameHost.Tick.cs`, `src/RacingGame.ForceFeedback/ForceFeedbackTelemetry.cs` (~3-37), `src/RacingGame.Client/RacingGameRoot.Presentation.cs`, `Controls/ControlsHost.cs` (~25-46, ~112-118), `Gameplay/ForceFeedbackGraph.cs`, `Gameplay/ForceFeedbackPanel.cs` (~12, ~84-129, ~241, ~280), `src/RacingGame.Physics.Headless/ControlsHostScenarios.cs`.
- Scénarios : ceux des autres prompts intouchables ; les deux écrits ici suivent le tableau du contrat.
- Scénarios d'itération : `RG_ONLY=contrôles|frontière|natif : en-tête|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : « contrôles : » tous verts ; « frontière : champs consommés » vert.
