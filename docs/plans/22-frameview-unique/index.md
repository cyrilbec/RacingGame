# Chantier « FrameView unique » — index

Orchestrateur : Haiku, thinking low

Objectif : le client ne dépend que de `RacingGame.Host` : données par image par `FrameView` et `HostBuffers`, chargement par `SessionInfo`, entrées par `HostCommands`, `HostEvents`, `HostControls`. Verrou à cliquet, puis client factice headless.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 22-frameview-unique

## Règles communes

- Démarrer après le merge du plan 21 (pluie simulée) dans `main`, puis `git rebase main` sur `feature/frameview-unique`.
- Solveur `RacingGame.Physics` (code, empreinte) intouché ; `fingerprints/solver.json` jamais régénéré. Déplacement = transcription fidèle ; un écart se signale.
- Un domaine migre dans l'ordre : scénario « frontière : équivalence … » (ancien calcul transcrit), publication par l'hôte, client migré, ligne retirée de `frontiere-acces.txt`, accès de `GameHost` passé `internal`.
- Scénarios préfixés « frontière : ». Le cliquet ne fait que décroître.
- Validation : `RG_ONLY` puis headless complet à chaque prompt ; Godot au dernier.

## Contrats figés

- [contrat-frontiere.md](contrat-frontiere.md) : règle, trois surfaces, cliquet, scénarios.
- [contrat-frameview.md](contrat-frameview.md) : disposition de `FrameView` v2 et `HostBuffers`.
- [contrat-chargement.md](contrat-chargement.md) : `SessionInfo`, `HostContent`.
- [contrat-entrees.md](contrat-entrees.md) : `HostCommands`, `HostEvents`, `HostControls`.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Contrat v2 : relever et figer](prompt-01.md) — À faire
- [Prompt 02 — Verrou à cliquet « frontière »](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — FrameView v2 : disposition](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Chargement : véhicule](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Chargement : piste, contenu, assemblage](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Caisse, roues et mouvement](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Pneus : HUD, déformation, émissions](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Tableau de bord, chrono, HUD de conduite](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Dégâts, essuie-glaces, feux](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Météo : aspect, pluie, état de piste](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Gomme, eau et traces : textures prêtes](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Caméra et rejeu : état publié](prompt-12.md) — À faire — dépend de 11
- [Prompt 13 — Entrées : actions, événements, fenêtre](prompt-13.md) — À faire — dépend de 12
- [Prompt 14 — Contrôles : profils, périphériques, liaisons](prompt-14.md) — À faire — dépend de 13
- [Prompt 15 — Contrôles : calibration et retour de force](prompt-15.md) — À faire — dépend de 14 — essai matériel
- [Prompt 16 — Réglages, menus, rejeu au démarrage](prompt-16.md) — À faire — dépend de 15
- [Prompt 17 — Backends de plateforme hors du client](prompt-17.md) — À faire — dépend de 16
- [Prompt 18 — Client factice et verrou strict](prompt-18.md) — À faire — dépend de 17
- [Prompt 19 — Règles et documentation](prompt-19.md) — À faire — dépend de 18
- [Prompt 20 — Revue du diff](prompt-20.md) — À faire — dépend de 19
- [Prompt 21 — Finalisation](prompt-21.md) — À faire — dépend de 20 — essai en jeu
