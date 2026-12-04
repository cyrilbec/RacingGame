# Chantier « long-beach » — index

Orchestrateur : Haiku, thinking low

Objectif : Long Beach, tracé IMSA, jouable au niveau de Sebring (tour propre, murs, arbres 3D, matériaux).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 48-long-beach

## Règles communes

- Branche issue de `feature/daytona` : le plan 47 doit être terminé avant le prompt 01, qui fusionne son état final.
- Le mod `C:\Projets\RacingGame-ressources\ac_tracks\long_beach_2024` est en lecture seule ; GLB et textures vont au magasin, jamais dans git.
- Worktree neuf : `./tools/content/sync-assets.ps1` avant tout contrôle ; Godot : `RACINGGAME_GODOT` = console du dépôt principal (`C:\Projets\RacingGame\Godot_exe\`).
- Aucun changement de physique ni de FFB : Imola, Sebring et Daytona restent identiques au bit.
- Validation : chaque prompt se limite à ses contrôles ciblés ; suite complète et Godot au prompt 06.

## Contrats figés

- [contrat-import.md](contrat-import.md) : identité, carte des surfaces, commande d'import, résultat attendu, contrôle de `physics_road_surface.kn5`.
- [contrat-arbres.md](contrat-arbres.md) : liste CSP, inventaire, règle de choix R1/R2, production.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Base, surfaces et listes de circuits](prompt-01.md) — À faire
- [Prompt 02 — Import de Long Beach](prompt-02.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 03 — Inventaire des arbres](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Arbres 3D](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Matériaux et planche de rendu](prompt-05.md) — À faire — dépend de 04 — essai en jeu
- [Prompt 06 — Finalisation](prompt-06.md) — À faire — dépend de 05 — essai en jeu
