# Prompt 03 — Dossier utilisateur et contenu hors moteur

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-session.md](contrat-session.md).

- Objectif et périmètre : implémenter `HostPaths` et `UserDataMigration` ; le client Godot utilise `%APPDATA%\RacingGame` et lit les données par `DirectoryHostContent` sur la racine de contenu. Visuel inchangé (`res://`).
  - Résultat attendu : premier lancement Godot → fichiers de `user://` copiés, réglages conservés ; ensuite le jeu n'écrit plus dans `user://`.
  - Comportements touchés : chargement des manifestes, des banques FMOD (`TryGetDiskPath`), du paquet de spéciale (`stages/<id>/`) ; import des `.cfg`.
- Fichiers de départ : `src/RacingGame.Host/HostContent.cs` (`DirectoryHostContent` ~56), `src/RacingGame.Client/Assembly/GodotContentStore.cs`, `src/RacingGame.Client/Assembly/LegacySettingsImporter.cs` (`SettingsDirectory` ~30, `Run` ~40), `src/RacingGame.Client/Controls/ControlsHost.cs` (~60), `src/RacingGame.Client/RacingGameRoot.cs` (`Prepare` ~69-90, `Content` ~76).
- Ne pas modifier `OptionsScenarios.cs` ni ses valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options : dossier|options : contenu|frontend : réglages|frontière` ; fin de prompt : headless complet (autres « options : » encore rouges), build du client.
- Critère de sortie : `dossier utilisateur`, `contenu hors moteur`, `frontend : réglages` et frontière verts.
