# Prompt 06 — Rendu de la gomme sur la piste

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-physique.md](contrat-physique.md).

**But.** Assombrir la trajectoire et afficher les billes sur tous les circuits, sans toucher aux matériaux importés.

**Principe.** Une surcouche transparente construite au chargement à partir des triangles physiques `Asphalt` et `Curb` de `ImportedTrack.Triangles`, qui sont les mêmes surfaces que la route visible. Chaque sommet reçoit `(station, offset)` via `stage.Course.Road.Project` dans `UV` ; les triangles qui chevauchent la ligne de départ (saut de station) sont dépliés.

**Fichiers.** Nouveaux : `src/RacingGame.Client/Track/RubberOverlay.cs`, `RubberOverlay.gdshader`, `tools/verify_rubber_overlay.gd`. Modifiés : `RacingGameRoot.cs` (création après chargement du circuit), `tools/verify.ps1`.

**Travail.**
1. Construction du maillage sur un thread d'arrière-plan (projection de chaque sommet unique), puis ajout à la scène. Décalage de 0,01 m le long de la normale.
2. Texture `RG8` de `StationCells × LateralCells` mise à jour quand `TrackRubberState.Latest.Version` change (au plus 4 fois par seconde). Si `StationCells > 16384`, replier en plusieurs colonnes et faire le calcul inverse dans le shader.
3. Shader transparent, `depth_draw_never` : gomme → albédo sombre avec alpha `0,55 · rubber`, rugosité réduite ; billes → texture de granulés procédurale (bruit), alpha `0,8 · marbles`, rugosité élevée ; sous la pluie (uniforme `wetness`, 0..1), la gomme devient plus brillante. Le plan 15-pluie ajoutera une texture d'eau à cette surcouche : garder la construction du maillage et les UV route réutilisables.
4. Sans `TrackRubberState` : pas de surcouche.

**Vérification.** `verify_rubber_overlay.gd` : charge Imola avec une grille synthétique (bande de gomme au centre, billes sur un bord), vérifie le nombre de triangles de la surcouche (> 0, = triangles Asphalt+Curb), l'absence d'erreur, et enregistre deux captures (virage et vibreur) dans `artifacts/gomme-piste/`. Contrôler visuellement l'absence de scintillement (z-fighting) et le décalage éventuel entre route physique et route visible ; le signaler s'il existe.

**Doc.** Section « Gomme visible » dans le README client du dossier `Track` ; `docs/integration-circuit-toolkit.md` : rien à faire par circuit, rendu automatique.

---
