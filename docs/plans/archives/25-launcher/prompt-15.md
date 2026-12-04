# Prompt 15 — Godot : démarrage sans menu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-session.md](contrat-session.md), [contrat-options.md](contrat-options.md), [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : le jeu Godot n'a plus de menu. Scène principale (`project.godot` `run/main_scene` ~14) = scène de course (`Main.tscn`) : elle démarre la `SessionRequest` de `--session`, sinon `SessionRequest.LoadLast(content)`, puis `ApplyTo` → hôte, avec `OwnsUserData = true`. Le client ne crée plus de `ControlsService` : `GameHost` le compose (l'écran provisoire F1 lit `GameHost.Controls` ; `--controls-simulator` → `HostOptions.SimulatedControls`). Mode d'affichage au démarrage (`HostSettings.DisplayMode` → `DisplayServer.WindowSetMode`, jamais `ExclusiveFullscreen`) ; qualité comme aujourd'hui (`--quality` prioritaire). Verrou déjà tenu : message d'erreur à l'écran puis sortie.
  - `Assembly/SessionSetup.cs` : nœud sans interface pour les scripts : `SetOption(string id, Variant value)`, `GetOptionValue(string id)`, `StartSession()`, `StartReplay(string path)`, `Status` (texte de la dernière erreur de démarrage). Seul point du client qui lit le catalogue (`HostUserData.Open`).
  - `VehicleSelectionMenu` reste dans le dépôt pour les scripts jusqu'au prompt 16, mais n'est plus atteignable en jeu. Bandeau de défaut : « Simulation arrêtée — Maj+Échap : quitter ».
  - Comportements touchés : `RacingGameRoot.EnterWithPackages` (~61-71), `Prepare` (~74-96), `ReadOpponentIds` (~302, prioritaire), `--replay` (prioritaire, inchangé), création du `ControlsService` (`ControlsHost.cs` ~58-67).
- Fichiers de départ : `src/RacingGame.Client/project.godot`, `RacingGameRoot.cs`, `Main.tscn`, `Vehicle/VehicleSelectionMenu.cs` (`StartStage` ~308-337, `StartReplay` ~277, modèles), `Gameplay/ReplayLauncher.cs` (~20-31), `Assembly/RenderQualitySettings.cs`, `Controls/ControlsHost.cs`.
- Scénarios d'itération : `RG_ONLY=options|pause|frontière` ; fin de prompt : mêmes scénarios, build du client.
- Porte d'essai (règle commune) : sans argument (dernière partie) puis `-- --session x.json` (Mercedes-AMG GT3, Sebring, 2 adversaires) ; plein écran sans bordure ; son moteur et vibreurs ; bouton du volant affecté à « Réglage FFB + » par l'écran F1, valeur affichée au HUD en roulant et sentie au volant ; Échap, décompte, reprise (couple qui remonte) ; Maj+Échap.
- Critère de sortie : essai confirmé par l'utilisateur ; scénarios verts.
