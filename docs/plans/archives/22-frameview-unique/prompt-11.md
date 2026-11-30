# Prompt 11 — Gomme, eau et traces : textures prêtes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md), [contrat-chargement.md](contrat-chargement.md).

- Objectif et périmètre : `HostBuffers.RubberTexture` et `WaterTexture` contiennent les textures finales ; le client n'appelle plus `RubberOverlayGeometry` et ne lit plus `Water`, `Buffers.RubberBytes`.
  - Tests d'abord : « frontière : équivalence gomme et eau » : pour un instantané de gomme et d'eau fixé (grille et valeurs relevées sur la spéciale par défaut), les octets des textures publiées égalent la sortie actuelle de `RubberOverlayGeometry.FoldRubber` et `FoldWater` octet par octet ; le maillage de `SessionInfo.Stage` égale celui de `RubberOverlayGeometry.Build` (comptes, premier et dernier sommet, somme des indices).
  - `Build` (aujourd'hui dans une `Task` du client) s'exécute dans l'hôte au `Start`, hors du thread du moteur ; le résultat est publié dans `SessionInfo.Stage` quand il est prêt (drapeau `OverlayReady` lu par le client). `FoldRubber` et `FoldWater` s'exécutent dans `Tick` quand `RubberRevision` ou `WaterRevision` change ; tableaux préalloués, 0 octet par `Tick`, aucun verrou.
  - `RubberTextureInfo` (largeur, hauteur, format) fixé par le relevé du prompt 01.
  - Migrer `RubberOverlay.cs` (~35-186 : charge la texture, pose les uniformes), `SkidMarkRenderer` si lu hors `HostBuffers.SkidPoints`, `RacingGameRoot.cs` (~165-167, 248-249).
- Fichiers de départ : `src/RacingGame.Client/Track/RubberOverlay.cs`, `src/RacingGame.Frontend/Track/RubberOverlayGeometry.cs` (~10), `src/RacingGame.Host/HostBuffers.cs`, `GameHost.Tick.cs`.
- Cliquet : retirer les lignes des fichiers migrés ; passer `internal` `Buffers` brut, `Water`, `Rubber`.
- Scénarios d'itération : `RG_ONLY=frontière|host|gomme` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, empreinte inchangée ; aucun nouveau verrou (grep `lock (` dans `src/RacingGame.Host` : même compte qu'avant).
