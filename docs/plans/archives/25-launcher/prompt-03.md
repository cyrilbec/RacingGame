# Prompt 03 — Dossier utilisateur et contenu hors moteur

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-session.md](contrat-session.md).

- Objectif et périmètre : section « Dossiers » du contrat : `HostPaths`, `UserDataMigration` (`CopyMissing`, `SeedControls`) ; le client Godot utilise `HostPaths.UserDataDirectory(HostEngine.Godot)` (`%APPDATA%\RacingGame\godot`) et lit les données par `DirectoryHostContent` sur la racine de contenu (le dossier du projet Godot, jusqu'au plan 45). Visuel inchangé (`res://`).
  - Résultat attendu : premier lancement Godot → fichiers de `user://` copiés, réglages conservés ; ensuite le jeu n'écrit plus dans `user://` (sauf `render_quality.cfg`, traité au prompt 04).
  - Comportements touchés : chargement des manifestes, des banques FMOD (`TryGetDiskPath`), du paquet de spéciale ; import des `.cfg` ; rejeux écrits dans `<dossier>/replays`.
  - `tools/verify.ps1` : `userData` d'un essai (~45) = `$env:APPDATA\RacingGame\godot` ; les scripts qui lisent ou préparent ce dossier suivent.
- Fichiers de départ : `src/RacingGame.Host/Session/` (surface du prompt 01), `HostContent.cs` (`DirectoryHostContent` ~55), `src/RacingGame.Client/Assembly/GodotContentStore.cs` (~16), `Assembly/LegacySettingsImporter.cs` (`SettingsDirectory` ~32, `Run` ~42-51), `Controls/ControlsHost.cs` (~60), `RacingGameRoot.cs` (`Prepare` ~74-96), `tools/verify.ps1` (`Invoke-GodotTest` ~41-66, `New-GodotJob` ~79-88).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=options : dossier|options : commandes|options : contenu|frontend : réglages|frontière` ; fin de prompt : mêmes scénarios, build du client, `tools/verify_vehicle.gd` une fois.
- Critère de sortie : ces scénarios verts.
