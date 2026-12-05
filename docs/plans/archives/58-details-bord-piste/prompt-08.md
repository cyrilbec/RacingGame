# Prompt 08 — Affichage Godot des objets

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-objets.md](contrat-objets.md).

- Objectif : `Track/TracksideField.cs` (`TryAttach(visual, packageDirectory)`, sans `trackside.json` : aucun effet), appelé par `StageCatalog.LoadVisual` après `VegetationField.TryAttach`. Jonction `trackside` ajoutée à `tools/content/link-content.ps1`, `$junctions` de `tools/content/sync-assets.ps1` et `.gitignore`.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/StageCatalog.cs` (`LoadVisual`), `VegetationField.cs` (lecture JSON et `LoadModel` ~65-200, calques de rendu), `tools/godot/verify_vegetation.gd`, son appel dans `tools/verify.ps1` ou `tools/verify-quick.ps1`.
- Client : aucune lecture hors de `RacingGame.Host` (seuls les chemins de paquet déjà utilisés).
- Ligne de journal : `TRACKSIDE <id> instances=<n> noeuds=<m>`.
- Contrôle : nouveau `tools/godot/verify_trackside.gd` (nombre d'instances = `trackside.json`, aucun nœud sans fichier), branché comme `verify_vegetation.gd` ; `RG_ONLY=frontière|architecture`.
- Capture `-Tag bord-objets -Compare bord-avant` : objets posés au sol, orientés vers la piste, aucun doublon avec un original. Corriger l'axe ou le lacet si besoin.
- Critère de sortie : contrôles verts, planche décrite en une phrase, nœuds créés dans « Acquis ».
