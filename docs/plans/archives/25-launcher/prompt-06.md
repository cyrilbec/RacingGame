# Prompt 06 — Requête de session, verrou et lancement

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-session.md](contrat-session.md).

- Objectif et périmètre : côté hôte seulement, sections « Requête », « Verrou », « Réglages d'un moteur » (lecture seule) et « Lancement » du contrat :
  - `SessionRequest` (JSON par un contexte source-generated de `Host`, `AtomicJsonFile`), `LoadLast`, `TryFromCommandLine`, `OptionCatalog.BuildRequest` (dont `Opponents` depuis `session.opponents` et `session.opponentVehicle`) et écriture de `session-request.json` à chaque `Set` d'une option `session.*` ou `weather.*` ;
  - `UserDataLock` (`TryAcquire`, `IsHeld` sans ouvrir le fichier absent, `IsAnyHeld`) ; `HostOptions.OwnsUserData` pris par `GameHost.Create`, rendu par `Dispose` et sur tout chemin d'échec de la création ;
  - `HostUserData.IsReadOnly` et `Update` (verrou relu toutes les 0,5 s ; `Flush` au passage en lecture seule, `Reload` au retour) ; `OptionCatalog.IsReadOnly` ;
  - `EngineLaunch` et `EngineSession` (constructeur interne à démarreur simulé).
  - Le client Godot n'est pas modifié (prompt 15).
- Fichiers de départ : `src/RacingGame.Host/Session/` (surfaces du prompt 01), `HostOptions.cs`, `GameHost.cs` (`Create`, `Dispose` ~286), `Options/OptionCatalog.cs`, `src/RacingGame.Client/Gameplay/ReplayLauncher.cs` (~20-31, modèle d'argument pour `TryFromCommandLine`).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture`.
- Critère de sortie : tous les « options : » verts sauf `réglage au volant` (prompt 12).
