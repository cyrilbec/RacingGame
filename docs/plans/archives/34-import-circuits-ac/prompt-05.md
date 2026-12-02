# Prompt 05 — Rangement des textures de circuit hors git

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-commande.md](contrat-commande.md).

- Objectif : section « Rangement » du contrat. Les textures `materials/*.png|*.jpg` d'un circuit importé ne sont plus suivies par git et sont rangées et reliées par `sync-assets.ps1`, comme les `.glb`.
- Fichiers de départ : `.gitignore` (bloc « Ressources lourdes ») ; `tools/sync-assets.ps1` (`$extensions` et `$extraFiles` en tête, candidats de `-Collect` ~l.80-89, boucle qui relie le magasin à l'arbre plus bas : la lire pour vérifier que les nouveaux fichiers y passent). Ne rien lire d'autre.
- Essai : créer `src/RacingGame.Client/stages/_essai/materials/a.png` (copie de n'importe quel PNG) et `src/RacingGame.Client/stages/_essai/b.png` ; `git status --short` doit montrer `b.png` mais pas `a.png`. Lancer `tools/sync-assets.ps1 -WhatIf` s'il existe, sinon vérifier la sélection des candidats par lecture ; ne pas lancer `-Collect` (refusé dans un worktree). Supprimer `_essai` ensuite.
- Validation : `./tools/verify-quick.ps1 -HeadlessOnly`.
- Critère de sortie : règle par chemin en place dans les deux fichiers ; aucune autre image de `src/` touchée (`git status` propre hors fichiers modifiés).
