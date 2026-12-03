# Prompt 07 — Requête de session, verrou passé et lancement

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-session.md](contrat-session.md).

- Objectif et périmètre : côté hôte seulement : `SessionRequest` (JSON par un contexte source-generated de `Host`, `AtomicJsonFile`), `UserDataLock`, verrou réel de `OptionCatalog` (`Open(…, owner: true)`, `TryTakeOwnership` avec essais toutes les 50 ms pendant 2 s, `ReleaseOwnership` = `Flush` puis libération), `EngineLaunch` (`{session}`, `{content}`, `{link}`), `OptionCatalog.BuildRequest` (dont `Opponents` depuis `session.opponents` et `session.opponentVehicle`) et écriture de `session-request.json`. Le client Godot n'est pas modifié (prompt 13).
- Fichiers de départ : `src/RacingGame.Host/HostOptions.cs`, `src/RacingGame.Host/Options/OptionCatalog.cs`, `src/RacingGame.Host/Session/`, `src/RacingGame.Client/Gameplay/ReplayLauncher.cs` (~20-31, modèle d'argument pour `TryFromCommandLine`).
- Ne pas modifier les fichiers de scénarios ni leurs valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options|frontière`.
- Critère de sortie : tous les « options : » verts, dont `verrou passé`.
