# Prompt 05 — Chargement : piste, contenu, assemblage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-chargement.md](contrat-chargement.md).

- Objectif et périmètre : `SessionInfo.Stage`, `SessionInfo.Conditions`, `SessionInfo.Cockpit` et `HostContent` ; le client n'importe plus `IContentStore`, `EngineCoordinates`, `StageSetup`, `StageCatalog`, `VehicleCatalog`.
  - Tests d'abord : « frontière : équivalence chargement piste » : longueur de parcours, points de contrôle, grille de gomme et d'eau, maillage de collision pour la superposition de gomme (comptes de sommets et d'indices, premier et dernier sommet), météo programmée, composé de pneu égalent la lecture actuelle de `StageSetup` et `ReplayConditions`.
  - `HostContent` (lecture d'octets, listage, dossier utilisateur) et `HostEngine` : le client Godot fournit `GodotContentStore` derrière `HostContent` ; l'hôte l'adapte à `IContentStore` ; `HostOptions` n'expose plus `IContentStore` ni `EngineCoordinates`.
  - Migrer `RubberOverlay.cs` (lecture de `Stage` ~35-42), `RacingGameRoot.cs` (`Stage`, `Rubber`, `StageId`), `WetTrackVerifier.cs`, `RubberOverlayVerifier`, `GodotContentStore`.
- Fichiers de départ : `src/RacingGame.Client/Track/RubberOverlay.cs`, `RacingGameRoot.cs` (~82-105, 165-167), `src/RacingGame.Client/Assembly/GodotContentStore.cs`, `src/RacingGame.Host/HostOptions.cs`, `GameHost.cs`.
- Cliquet : retirer les lignes des fichiers migrés ; passer `internal` les membres de `GameHost` sans lecteur restant (`Stage`, `Rubber`, `Conditions` pour la partie chargement).
- Scénarios d'itération : `RG_ONLY=frontière|host` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, empreinte inchangée, rejeu et circuit par défaut se chargent comme avant.
