# Prompt 13 — Godot : démarrage sans menu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-session.md](contrat-session.md), [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : le jeu Godot n'a plus de menu. Scène principale (`project.godot` `run/main_scene` ~14) = scène de course (`Main.tscn`) : elle démarre la `SessionRequest` de `--session`, sinon la dernière partie (`OptionCatalog.Open(content, owner: true).BuildRequest()`), puis `ApplyTo` → hôte. `--link <nom>` → `HostOptions.LinkName`. Mode d'affichage appliqué au démarrage (`HostSettings.DisplayMode` → `DisplayServer.WindowSetMode`, jamais `ExclusiveFullscreen`) ; qualité comme aujourd'hui (`--quality` prioritaire).
  - `Assembly/SessionSetup.cs` : nœud sans interface pour les scripts de vérification : `SetOption(string id, Variant value)` (nombre, booléen ou id de choix, via le catalogue), `GetOptionValue(string id)`, `StartSession()` (requête → scène de course). Seul point du client qui écrit dans le catalogue.
  - `VehicleSelectionMenu` reste dans le dépôt pour les scripts jusqu'au prompt 14, mais n'est plus atteignable en jeu.
  - Comportements touchés : `RacingGameRoot.EnterWithPackages` (~60), `Prepare` (~73-111), `ReadOpponentIds` (~295, prioritaire), `--replay` (prioritaire, inchangé).
  - Résultat attendu : F5 dans l'éditeur ou console sans argument → dernière partie ; `-- --session x.json` → la requête ; Échap : pause autonome.
- Fichiers de départ : `src/RacingGame.Client/project.godot`, `RacingGameRoot.cs`, `Main.tscn`, `Vehicle/VehicleSelectionMenu.cs` (`StartStage` ~308, modèle de démarrage), `Gameplay/ReplayLauncher.cs` (~20-31), `Assembly/RenderQualitySettings.cs`.
- Scénarios d'itération : `RG_ONLY=options|lien|frontière` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : essai en jeu (commandes dans le compte rendu) : sans argument puis avec `--session` (Mercedes-AMG GT3, Sebring, 2 adversaires), plein écran sans bordure, Échap, Maj+Échap.
