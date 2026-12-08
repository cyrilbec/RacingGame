# Chantier « ia-course-rapide » — index

Orchestrateur : Haiku, thinking low

Objectif : des adversaires IA réalistes (données précalculées, force 80-100 %, traits humains, conduite en peloton, dégâts complets) et une course rapide en N tours (menu dédié du launcher, départ aux feux, classement, résultats dans Godot et Unreal).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 96-ia-course-rapide

## Règles communes

- Pratique sans course et `AiDriver` sans persona ni trafic : résultats identiques au bit près à `main`.
- Couple de référence des scénarios et de l'essai : `mercedes_amg_gt3` / `sebring`.
- Prompt qui touche `Session`, `Host` ou le pas d'un pilote : banc `adversaires : coût` en fin de prompt (`AVERT` signalé, `FAIL` = échec).
- Données `content/stages/*/ai/*.json` : écrites seulement par `--ai-precompute`, jamais à la main ; le prompt 03 exige le plan 97 fusionné (tour optimal).
- Validation : règle de `AGENTS.md` ; `RG_ONLY` par prompt, headless complet et Godot + Unreal au prompt 18.

## Contrats figés

- [contrat-donnees-ia.md](contrat-donnees-ia.md) : fichier `ai/<vehicule>.json`, `AiTrackData`, empreinte, loi de force.
- [contrat-pilote.md](contrat-pilote.md) : `DriverRandom`, `DriverPersona`, bruit par tour.
- [contrat-course.md](contrat-course.md) : `RaceSettings`, grille, feux, `RaceTracker`, `RaceStatus`.
- [contrat-trafic.md](contrat-trafic.md) : `TrafficSnapshot`, couche tactique `RaceCraft`.
- [contrat-vue-course.md](contrat-vue-course.md) : `RaceView` (FrameView 19), `RaceInfo`, présentation.
- [contrat-course-rapide.md](contrat-course-rapide.md) : requête v2, option globale, contrat et page du launcher.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Données IA : format, lecture, empreinte](prompt-01.md) — À faire — vague 1, parallélisable avec 02
- [Prompt 02 — Pilote humain : traits, aléa, bruit par tour](prompt-02.md) — À faire — vague 1, parallélisable avec 01
- [Prompt 03 — Précalcul et calibrage de la force](prompt-03.md) — À faire — dépend de 01, 02
- [Prompt 04 — Adversaires pilotés en jeu et force globale](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Dégâts complets des adversaires](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Contrôle de course : grille, feux, tours, classement](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Vue du trafic pour les pilotes](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Scénarios de course IA (écrits d'abord)](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Course IA : couloirs, suivi, départ](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Course IA : dépassement et défense](prompt-10.md) — À faire — dépend de 09 — essai en jeu
- [Prompt 11 — Vue de course au contrat client](prompt-11.md) — À faire — dépend de 06
- [Prompt 12 — Contrat launcher et lancement de course rapide](prompt-12.md) — À faire — dépend de 11
- [Prompt 13 — Page « Course rapide » du launcher](prompt-13.md) — À faire — dépend de 12 — essai en jeu
- [Prompt 14 — HUD de course et résultats (Godot)](prompt-14.md) — À faire — dépend de 11 — essai en jeu
- [Prompt 15 — HUD de course et résultats (Unreal)](prompt-15.md) — À faire — dépend de 11 — essai en jeu
- [Prompt 16 — Banc et plafond d'adversaires](prompt-16.md) — À faire — dépend de 10, 13
- [Prompt 17 — Revue](prompt-17.md) — À faire — dépend de 16
- [Prompt 18 — Finalisation](prompt-18.md) — À faire — dépend de 17
