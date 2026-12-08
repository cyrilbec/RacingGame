---
name: fusionner
description: Fusionne la branche du worktree de la session Claude Code en cours dans main, pousse main vers racinggame-github, puis met à jour la branche main locale si elle existe. Usage : /fusionner [<chantier>|<branche>|<chemin>].
disable-model-invocation: true
---

# Fusionner, pousser, resynchroniser main

Déclenché par l'utilisateur seulement : la commande vaut autorisation de fusionner et de pousser `main` vers `racinggame-github`, rien d'autre (ni autre branche, ni `--force`, ni suppression distante).

Source, même logique que `/ouvrir-vscode` :

1. Argument absent : le worktree de la session courante (racine git du dossier de travail). Si la session tourne dans le dépôt principal alors qu'un worktree `feature/<chantier>` est actif, prendre celui-ci, et le dire.
2. Argument `<chantier>` (ex. `vent-vegetation`) : la branche `feature/<chantier>` et son worktree (`git worktree list` : emplacement `RacingGame-slotN`).
3. Argument `<branche>` ou `<chemin>` : celui donné.
4. Aucun candidat, ou plusieurs : demander lequel, avec la liste de `git worktree list`.

Branche source `main` ou HEAD détaché : s'arrêter et le dire.

## 1. Préparer la source

- `git status --short` dans le dossier de la source. Modifications non commitées : les lister puis commiter celles qui relèvent du travail en cours, chemins explicites (`git add <chemins>`, jamais `-A`), message `type(portée): sujet` ; fichiers douteux (secrets, `.env`, binaires, `artifacts/`) : ne pas les prendre, les signaler.
- `git fetch racinggame-github`.
- Le plan de la branche (`docs/plans/`) attend un essai en jeu non confirmé par l'utilisateur dans la conversation : le rappeler en une ligne et s'arrêter ; une confirmation de l'utilisateur lève l'arrêt.

## 2. Fusionner sans toucher aux dossiers de travail

Fusion dans un worktree jetable sur le `main` distant, pour ne dépendre ni d'un `main` local périmé ni d'un arbre sale :

```powershell
git worktree add --detach ../RacingGame-fusion racinggame-github/main
git -C ../RacingGame-fusion merge --no-ff <branche> -m "merge: <sujet de la branche>"
```

- Conflit : `git -C ../RacingGame-fusion merge --abort`, retirer le worktree, lister les fichiers en conflit et s'arrêter. Aucune résolution sans l'utilisateur.
- Fusion déjà faite (rien à fusionner) : le dire et passer à l'étape 4.
- Contrôle léger avant de pousser, seulement si le diff touche des plans : `python -I tools/check_plans.py` dans le worktree jetable. Pas de suite headless ni `verify-quick` sans demande.

## 3. Pousser

```powershell
git -C ../RacingGame-fusion push racinggame-github HEAD:main
```

Jamais `--force`. Refus (non fast-forward) : `fetch`, une seule nouvelle tentative de fusion ; encore refusé : s'arrêter avec le message. Puis `./tools/worktree-remove.ps1 -Path ../RacingGame-fusion`.

## 4. Mettre à jour `main` local

Seulement si `git show-ref --verify refs/heads/main` réussit :

- `main` n'est extrait dans aucun worktree (`git worktree list --porcelain`) : `git fetch racinggame-github main:main` (refuse tout ce qui n'est pas un fast-forward).
- `main` est extrait dans un worktree propre : `git -C <chemin> merge --ff-only racinggame-github/main`.
- Worktree de `main` sale, ou `main` local qui a divergé : ne rien modifier, le signaler avec la cause.

`main` local absent : ne pas le créer.

La fusion touche `content/` ou les scripts d'import (`tools/unreal/`) : le noter dans « reste à faire » (import Godot et `prepare.ps1` dans le dépôt principal, source des caches des worktrees : `docs/regles-agents.md`, « Worktrees et caches d'import »).

## 5. Compte rendu

5 lignes : branche fusionnée ; commit de fusion ; push ; état de `main` local ; reste à faire. Proposer sans le faire : supprimer la branche locale fusionnée, après avoir libéré son emplacement (`./tools/worktree-slot.ps1 -Release <chemin>`). Branche d'import de circuit (`feature/import-<id>`) : utiliser `/import-circuit --retour <id> réussi`, qui range le circuit avant de fusionner.
