# Prompt 02 — Godot applique la grille publiée

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-grille-murs.md](contrat-grille-murs.md).

- Objectif : Godot ne lit plus `route.json` et ne calcule plus la grille ; il crée sa texture depuis `StageSceneInfo.WallGround` (Acquis du prompt 01).
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/StageMaterials.Walls.cs` (constantes l.14-16, `ReadWalls` l.21, `WallGround` l.32-76) ; appelant `ApplyFamilies` dans `Track/StageMaterials.Families.cs` l.~97 (faire passer le `WallGroundInfo?` de la scène au lieu de `packageDirectory` si ce dernier ne sert plus qu'à ça).
- À faire : supprimer `WallGroundCellMeters`, `WallGroundReachMeters`, `WallGroundUnknown`, la lecture de fichier, `using System.Text.Json` et `FileAccess` s'ils ne servent plus ; nouvelle `WallGround(WallGroundInfo? grid)` : `null` → `(null, Vector4.Zero)` ; sinon octets de `AltitudesMeters` (`Buffer.BlockCopy`), `Image.CreateFromData(Width, Height, false, Image.Format.Rf, data)`, rectangle du contrat. Paramètres de shader inchangés (`wall_ground`, `wall_ground_rect`).
- Résultat attendu : image identique au bit à l'ancienne (même algorithme, prouvé au prompt 01) ; rien d'autre ne change.
- Itération : `RG_ONLY=frontière|architecture|murs : grille`. Fin : headless complet. Pas de Godot dans ce prompt (dernier prompt seulement).
- Critère de sortie : plus aucun `route.json` ni `JsonDocument` dans `StageMaterials.Walls.cs` ; contrôles verts.
