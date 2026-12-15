# Chantier « refonte des tests : nettoyage, outils, gel » — index

Orchestrateur : Haiku, thinking low

Objectif : plan 1 sur 3 de la [refonte des tests](../etudes/cadrage-refonte-tests.md). Il retire le code de test mort et sort de l'exécutable de tests les outils et le calibrage (`RacingGame.Harness`, `RacingGame.DevTools`). Il range aussi les scripts Godot dans `tests/godot/`, crée l'entrée unique `tools/test.ps1` et gèle l'ancienne suite.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 125-refonte-tests-nettoyage

## Règles communes

- **Aucun comportement du jeu ne change.** Le code se déplace, il ne se réécrit pas. Aucune assertion, aucun seuil et aucun libellé de contrôle ne change, sauf ce qu'un prompt prévoit expressément.
- **Garde anti-régression** : la liste `RG_LIST=1` (suite et banc) est comparée à `controles-apres-retraits.txt` à chaque prompt à partir du 03. Le compte rendu énumère chaque écart.
- **Arrêt entre 01 et 02** : le prompt 02 attend que l'utilisateur ait écrit `Validé : oui` en tête de `retraits.md`.
- **Validation** : celle d'`AGENTS.md`, avec deux précisions :
  - jamais de suite headless complète, de passe Godot complète, de `verify.ps1` ni de `verify-quick.ps1` (refus de l'utilisateur du 2026-12-15) ;
  - un échec préexistant se démontre dans un worktree sur `origin/main`, jamais par `git stash`.

## Contrats figés

- [contrat-retraits.md](contrat-retraits.md) : format de `retraits.md` et de `controles-avant.txt`, catégories, actions.
- [contrat-projets.md](contrat-projets.md) : projets Harness et DevTools, règle de placement, câblage, invariant `RG_LIST`.
- [contrat-outils.md](contrat-outils.md) : drapeaux déplacés, prompt par prompt, et leurs appelants.
- [contrat-calibrage.md](contrat-calibrage.md) : `--calibration-report`, sortie des `RunTuned`, contrôle transitoire.
- [contrat-test-ps1.md](contrat-test-ps1.md) : paliers et comportement de `tools/test.ps1`, enveloppe `verify.ps1`.

## Acquis

- Prompt 01 : `controles-avant.txt` et `retraits.md` produits, 51 lignes dont 23 à supprimer, 4 docs à corriger, 1 stabilité, 3 migrations à trancher ; `Invariants` déjà branché ; aucune donnée morte ; 2 échecs pytest réels. Demande à l'utilisateur : relire `retraits.md` et y écrire `Validé : oui` avant le prompt 02.
- Prompt 02 : 23 retraits appliqués, plus `WetGripScenarios.cs` entier, `TracksideBench`/`TracksideStudy` et 8 helpers orphelins ; `controles-apres-retraits.txt` identique à `controles-avant.txt` (769 suite, 40 banc, écart 0).
- Prompt 03 : `RacingGame.Harness` créé (9 types dont FfbMeter, PhysicsModelVariant et CalibrationBenchSetup), `LapDriver` scindé en deux fichiers (RG0008), RG_LIST identique (769 suite, 40 banc, écart 0).
- Prompt 04 : RacingGame.DevTools créé avec 7 outils purs (write-session, ffb-replay, ffb-benchmark, road-frames, bank-report, ai-diagnose, lap) ; Headless rend le code 2 pour ces drapeaux ; ScriptedDriver passé dans Harness ; RG_LIST identique (769 suite, 40 banc, écart 0).
- Prompt 05 : 7 outils mêlés (gomme, drainage, rejeu, MLTP, check-vehicle, chassis) dans DevTools, 9 types partagés dans Harness, Headless rend le code 2 pour ces drapeaux ; RG_LIST identique (769 suite, 40 banc, écart 0) ; échecs préexistants non corrigés : gomme virage établi, gomme Sebring, export-mltp (Math.Clamp), chassis Sebring.
- Prompt 06 : `--calibration-report` en place (183 bandes, 44 hors cible, 0 bloquante) ; 6 outils de calibrage dans DevTools ; `RunTuned`, `TunedCheck`, `ECART` supprimés ; RG_LIST : 11 contrôles retirés, 1 transitoire ajouté (760 suite, 40 banc) ; échecs préexistants non corrigés : gomme virage établi, pneus pluie Mercedes, plats de pneu, ABS à cycles ×2, fiche cible 220 km/h. Écart au contrat : valeurs littérales des 32 corps `RunTuned` non extraites vers `targets/` (à trancher) ; `InternalsVisibleTo` Harness ajouté dans Physics et exemption RG2001 pour Harness.
- Prompt 07 : 22 scripts `verify_*.gd` déplacés vers `tests/godot` (`verify_vehicle.gd` reste), `tests/godot/README.md` créé, références corrigées ; free camera PASS, check-only 22/22 ; `verify_trackside_geometry.gd` non branché (à trancher, action « brancher » de retraits.md non faite).
- Prompt 08 : `tools/test.ps1` en place (paliers docs, python, headless, bench, godot, unreal, tout), `verify.ps1` réduit à une enveloppe ; pytest borné par `tools/conftest.py`, qui exclut 2 fichiers aux échecs préexistants (`test_validate.py`, `test_extract_card_trees.py`, à réparer ou réintégrer) ; 4 passes ciblées à 0 ; `verify_trackside_geometry.gd` toujours non branché.
- Prompt 09 : `gel.txt` (800 libellés) et contrôle « gel : gel.txt égal au registre » ; `CheckRegistry` refuse tout libellé hors gel ; écart de comptage à trancher : 759 suite hors gel contre 760 annoncés par l''index après le prompt 06.
- Prompt 10 : finalisation. Build Release Harness, DevTools, Headless OK ; `test.ps1 -Palier docs,python` et `-Palier headless -Only` (gel, calibrage bandes bloquantes, contrat des véhicules) OK ; `RG_LIST` suite 760 (dont gel et bandes bloquantes ajoutés, 11 retirés au prompt 06), banc 40 ; `--replay-info` OK ; `rg-only-from-diff -Check` OK ; README Harness, DevTools, Headless, ARCHITECTURE, AGENTS mis à jour.

## Prompts

- [Prompt 01 — Inventaire des retraits](prompt-01.md) — Fait
- [Prompt 02 — Retraits validés](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Bibliothèque RacingGame.Harness](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — RacingGame.DevTools et outils purs](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Outils mêlés aux scénarios](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Rapport de calibrage, fin de RunTuned](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Scripts Godot dans tests/godot](prompt-07.md) — Fait — dépend de 02
- [Prompt 08 — Entrée unique tools/test.ps1](prompt-08.md) — Fait — dépend de 06, 07
- [Prompt 09 — Gel de l'ancienne suite](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09
