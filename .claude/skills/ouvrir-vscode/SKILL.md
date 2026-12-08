---
name: ouvrir-vscode
description: Ouvre VS Code dans le worktree de la session Claude Code en cours (ou dans un worktree donné). Usage : /ouvrir-vscode [<chantier>|<chemin>].
---

# Ouvrir VS Code dans le worktree

Objectif : ouvrir tout de suite l'arbre de travail sur lequel la session travaille, sans chercher le chemin.

## Choix du dossier

1. Argument absent : le worktree de la session courante = la racine git du dossier de travail de la session (`git rev-parse --show-toplevel`). Si la session tourne dans le dépôt principal alors qu'un worktree de plan est actif, prendre le worktree de la branche `feature/<chantier>` en cours (voir `git worktree list`), et le dire.
2. Argument `<chantier>` (ex. `vent-vegetation`) : le worktree de la branche `feature/<chantier>` dans `git worktree list` (emplacement `RacingGame-slotN`).
3. Argument `<chemin>` : ce chemin, s'il existe.
4. Aucun candidat, ou plusieurs : demander lequel, avec la liste de `git worktree list`.

## Ouverture

Lancer VS Code détaché, sans attendre, sur le dossier choisi :

```powershell
Start-Process -FilePath "code" -ArgumentList "<dossier absolu>"
```

Pas de build, pas de commit, pas de modification de fichier.

## Compte rendu

Une ligne : le dossier ouvert et sa branche (`git -C <dossier> branch --show-current`).
