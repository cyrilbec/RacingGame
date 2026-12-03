# Prompt 11 — Retour de force et lectures de présentation par l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md), [contrat-options.md](contrat-options.md).

- Objectif et périmètre : test d'effet de `HostControls` ; groupe `ffb` du catalogue branché sur le profil actif de `HostControls` (changement de profil → `Revision`) ; `HostBuffers.FfbTelemetry` et `FfbTelemetryCount` ; champs de `FrameView` pour chaque lecture de présentation relevée au prompt 02 (procédure « Ajouter un champ à FrameView », `rg_frame_view.h` régénéré).
  - Client Godot : `RacingGameRoot.Presentation.cs` lit ces champs au lieu de `ControlsService` (sa ligne de `frontiere-acces.txt` retirée) ; `ForceFeedbackGraph` lit `HostBuffers.FfbTelemetry` (ligne retirée). `ForceFeedbackPanel` garde sa partie réglages jusqu'au prompt 20.
  - Résultat attendu : HUD de télémétrie FFB et HUD d'entrées identiques à avant.
- Fichiers de départ : `src/RacingGame.Host/ControlsService.cs` (~106-123, ~325-377), `ControlsService.Driving.cs`, `HostBuffers.cs`, `FrameView.cs`, `FrameViewBuilder.cs`, `src/RacingGame.Client/RacingGameRoot.Presentation.cs`, `Gameplay/ForceFeedbackGraph.cs`, `Gameplay/ForceFeedbackPanel.cs` (~12).
- Ne pas modifier les fichiers de scénarios ni leurs valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=contrôles|options : catalogue|frontière|natif : en-tête|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : « contrôles : » tous verts ; « frontière : champs consommés » vert.
