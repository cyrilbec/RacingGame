# Prompt 10 — Commandes dans l'hôte : périphériques, profils, liaisons, calibration

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : `HostControls` sauf test d'effet et télémétrie (prompt 11) : `Open`, propriété du verrou partagée avec le catalogue, `Update`, `Devices`, `GetSample`, statuts, profils, `Actions`, `GetBindings`, capture (logique de `ControlsScreen.Capture.cs` et `ControlsScreen.Bindings.cs` déplacée dans `Host`, sans Godot), `ClearBinding`, calibration. `HostControls.Open` crée son propre `ControlsService` (DirectInput sur la fenêtre donnée, `KeyboardPoller` pour la capture clavier).
  - L'écran Godot reste en place jusqu'au prompt 20 ; ses règles ne sont pas dupliquées : la logique déplacée est appelée par `HostControls` et, si besoin, par l'écran Godot.
  - Aucune allocation dans `Update` hors changement d'état (échantillons dans des tableaux préalloués).
- Fichiers de départ : `src/RacingGame.Host/ControlsService.cs` (~102-122, ~254-280, ~369), `src/RacingGame.Client/ControlsUi/ControlsScreen.Capture.cs`, `ControlsScreen.Bindings.cs`, `ControlsScreen.Devices.cs`, `src/RacingGame.Controls/` (`InputCapture.cs`, `BindingResolver.cs`, `AxisCalibration.cs`, `ProfileStore.cs`, `ControlCatalog.cs`).
- Ne pas modifier les fichiers de scénarios ni leurs valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=contrôles : profils|contrôles : capture|contrôles : calibration|contrôles : équivalence|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : ces scénarios verts ; 500 lignes par fichier.
