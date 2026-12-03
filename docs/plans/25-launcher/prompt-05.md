# Prompt 05 — Dossier utilisateur et contenu hors moteur

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-session.md](contrat-session.md).

- Objectif et périmètre : implémenter `HostPaths` et `UserDataMigration` ; le client Godot utilise `HostPaths.UserDataDirectory(HostEngine.Godot)` (`%APPDATA%\RacingGame\godot`) et lit les données par `DirectoryHostContent` sur la racine de contenu (en développement : le dossier du projet Godot, jusqu'au prompt 23). Visuel inchangé (`res://`). Hôte natif : prompt 21.
  - Résultat attendu : premier lancement Godot → fichiers de `user://` copiés, réglages conservés ; ensuite le jeu n'écrit plus dans `user://` ni à la racine `%APPDATA%\RacingGame`.
  - Comportements touchés : chargement des manifestes, des banques FMOD (`TryGetDiskPath`), du paquet de spéciale ; import des `.cfg`.
- Fichiers de départ : `src/RacingGame.Host/HostContent.cs` (`DirectoryHostContent` ~55), `src/RacingGame.Client/Assembly/GodotContentStore.cs`, `Assembly/LegacySettingsImporter.cs` (`SettingsDirectory` ~32, `Run` ~42), `Controls/ControlsHost.cs` (~60), `RacingGameRoot.cs` (`Prepare` ~73-111).
- Ne pas modifier les fichiers de scénarios ni leurs valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options : dossier|options : contenu|frontend : réglages|frontière` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : ces scénarios verts.
