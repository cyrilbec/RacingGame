# Chantier « oiseaux-ambiance » — index

Orchestrateur : Haiku, thinking low

Objectif : des oiseaux crédibles (posés, apeurés par les voitures, de retour) dans Godot et Unreal, à coût faible et totalement désactivables ; Sebring d'abord, puis tous les circuits.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 64-oiseaux-ambiance

## Règles communes

- Vague 1 (02, 04 à 09) : tous ces sous-agents dans un seul message, 03 dès que 02 est `Fait` ; vague 2 (14 à 18) : de même. Chacun travaille où le dit [contrat-parallele.md](contrat-parallele.md).
- « Oiseaux : Aucun » : coût nul ; le solveur reste identique au bit, oiseaux actifs ou non.
- Fichiers lus par `RacingGame.Frontend` seul, comportement et choix du niveau de détail dans `RacingGame.Host` ; les clients dessinent d'après la description de scène et l'image, mêmes champs pour Godot et Unreal. Aucun son dans ce plan.
- Rendu jugé à l'œil par l'utilisateur : ni planches ni captures.
- Aucune copie vers le dossier des ressources partagé avant la finalisation.

## Contrats figés

- [contrat-parallele.md](contrat-parallele.md) : sous-worktrees, propriétaires de fichiers, commits.
- [contrat-donnees.md](contrat-donnees.md) : espèces, `wildlife.json`, modèles, circuits.
- [contrat-frontiere.md](contrat-frontiere.md) : prélèvement, types de l'hôte, export C, désactivation, option.
- [contrat-comportement.md](contrat-comportement.md) : API et formules.
- [contrat-rendu.md](contrat-rendu.md) : déformations et affichage.

## Acquis

- Prompt 01 : socle commité (FrameView v17, API 23, rg_host_birds, rg_bird, BirdWorld coquille internal, WildlifeData.TryLoad(IContentStore, stageId), WildlifeTrafficQueue, HostBirdDensity).
- Prompt 01 : en vague 1 aucune table de frontière à toucher (exceptions marquées BirdPlanTag, retirées au 10) ; « host : frameview » échoue déjà sur WeatherLookView (préexistant).
- Prompt 04 : `PhysicsSession.WildlifeTraffic` (null tant que `ConfigureWildlifeTraffic()` non appelé) reçoit un `WildlifeTrafficSample` au Reset puis à 20 Hz (joueur indice 0, puis adversaires) ; solveur identique au bit, 0 allocation, scénarios « trafic : … » dans WildlifeTrafficScenarios.cs.
- Prompt 02 : `BirdScenarios.cs` donne 11 scénarios `RG_ONLY=oiseaux` en échec sur la coquille (critère du prompt), plus le banc `oiseaux : coût par image`.
- Prompt 02 : définitions de test en code (white_ibis, groupe de 12 centré en (0, 15, 0), site alternatif en (60, 45, 0)) ; oiseaux lus à l'indice de leur point, échantillons à 20 Hz.
- Prompt 07 : BirdField (MultiMesh par espèce, ombre du seul groupe ground lod0, déformations d'ailes et de tête dans Bird.gdshader) ; créé seulement si StageScene.Birds.Species n'est pas vide ; jeu d'essai BirdFieldProbe. `.gitignore` (prompt 01) ignore `Wildlife/` du client Godot : à ancrer au prompt 10.
- Prompt 09 : option « Oiseaux » (wildlife.birds, groupe « Faune », None/Few/Normal, défaut Normal, persistée dans wildlife-settings.json, champ SessionRequest.Birds) ; scénario « options : oiseaux » vert. `SessionRequest.Birds` non relié à HostOptions (ApplyTo) : à faire au prompt 10.
- Prompt 06 : `build-wildlife.ps1` produit `<id>.glb` (ground_lod0/1, fly_lod0/1 ; 216/48/256/56 triangles), `rig.json` et `SOURCES.md` pour white_ibis, cattle_egret, grackle, turkey_vulture, et `check_glb.py` les contrôle ; une espèce nouvelle = un fichier `species/<id>.py`. Aspect non regardé (à l'œil, utilisateur).
- Prompt 05 : `place_birds.py --stage <id|dossier> --recipe <json>` (générique, graine déterministe) ; recette `sebring.json` ; `test_place_birds.py` (10 tests OK). Sebring : 17 groupes, 246 oiseaux. Réserve : cimes d'arbres non vérifiées au sol.
- Prompt 08 : RacingWildlife (ISM par espèce/Mesh/Lod, 3 floats par instance, ombre du seul groupe) + Birds dans FRacingHostApi + rg_wildlife.py (import GLB, matériaux WPO, acteur posé) ; build et test Wildlife verts ; import réel non exercé, faute de GLB dans le worktree au moment du rapport.
- Prompt 03 : BirdWorld en 4 partiels `Host/Wildlife` (menace, plans de Bézier + orbite, pose pure du temps), 0 octet alloué ; banc `--bench` à 4,2 µs par image, sans AVERT. Scénario déterminisme sans alternate (décision utilisateur).
- Prompt 10 : vague 1 fusionnée (4 branches, sous-worktrees retirés) ; `BirdPublisher` (Lod 40 m / 250 m, rapaces 1 500 m) ; `GameHost.Compose` n'alloue rien sans `wildlife.json` ou en densité None ; `HostOptions.Birds` null = réglage utilisateur ; `SessionRequest.Birds` relié dans `ApplyTo`.
- Prompt 10 : dossier client Godot renommé `Birds/` (le nom `Wildlife` entrait en collision avec la jonction `wildlife`). Session factice Camera sur Sebring, seule à écrire BirdCount.
- Prompt 10 : `host : frameview` (WeatherLookView) reste en échec, préexistant. Essai Unreal (import des GLB, axes du prompt 08) non fait. `docs/plans/64…/{contrat-parallele,prompt-07,prompt-11}.md` citent encore `Client.Godot/Wildlife/` : à mettre à jour au prompt 20.
- Prompt 11 : preuves Godot Sebring vertes (`verify_wildlife.gd --wildlife-normal|--wildlife-none` : 16 groupes, 4 espèces, 14 instances au départ ; None : ni nœud ni modèle). Coût Normal contre None indétectable dans le bruit : `Tick` ≈ 0,94 à 1,14 ms des deux côtés, +30 draw calls en poursuite, +136 en cockpit. `GrassBlades` ≈ 0,34 à 0,65 ms. Reste : job `wildlife-sebring-test` dans `tools/verify.ps1` (à ajouter par l'utilisateur, refusé par le contrôle automatique) ; passage sur un tour complet.
- Prompt 12 : revue conforme aux contrats ; import Unreal corrigé (`included_offsets` / `PositionIncludedOffsets.EXCLUDE_OFFSETS` dans `rg_wildlife.py`), import Sebring vérifié (4 espèces, 16 composants, axes OK) ; « oiseaux : désactivés » ne dépend plus de la charge (Scatter exclu de la comparaison de vue). `prepare.ps1` non terminé (essai écarté).
- Prompt 13 : essai en jeu sauté (décision de l'utilisateur) ; aucun résultat d'essai, rendu et retour de force à juger par l'utilisateur hors plan.
- Prompt 16 : Road Atlanta, recette `road_atlanta.json` (seed 6402, 8 corneilles et 7 étourneaux au sol, 4 rapaces en survol) ; `wildlife.json` : 15 groupes, 238 oiseaux ; sortie déterministe.
- Prompt 14 : sept espèces (western_gull, rock_pigeon, american_crow, red_tailed_hawk, starling, hooded_crow, common_buzzard) construites par `build-wildlife.ps1`, dans les budgets, 11 GLB conformes ; GLB ignorés par git, régénérés. Aspect à juger à l'œil.
- Prompt 17 : Daytona, 14 groupes, 226 oiseaux (+2 survols) ; `nearM` 35 et arbres à moins de 45 m propres au circuit (Daytona n'a pas d'arbre de 6 m à moins de 23 m de l'axe).
- Prompt 18 : Imola, recette `imola_2024.json` (sans perchoir d'arbre : espèces « ground » seulement), 15 groupes, 271 oiseaux (+2 survols de buses), sortie déterministe.
- Prompt 15 : Long Beach en perchoirs seuls (grackle sur washingtonia ≥ 15 m, à 40 m au plus), 16 groupes, 216 oiseaux, déterministe. Sol hors chaussée absent du terrain (asphalte et bordure seuls). Écart : `contrat-donnees.md` ne liste aucune espèce perchée pour Long Beach : à aligner.
- Prompt 19 : main fusionné (FrameView version 18 avec BirdCount et Sky) ; scénario « oiseaux : circuits » vert sur les cinq circuits ; vent vert ; `verify_wildlife.gd` et `prepare.ps1` non lancés (consigne). Long Beach = grackle seul (écart à `contrat-donnees.md`).
- Prompt 21 : skill import-circuit : `prompt-09` « Oiseaux » dans `modele-plan`, index et SKILL.md mis à jour ; le prompt 09 cite le tableau de `contrat-donnees.md` comme source facultative (ce contrat sera archivé).
- Prompt 01 : régression à corriger au prompt 10 : `host : gamehost` attend Version 15, la valeur est 17 (GameHostScenarios.cs).

## Prompts

- [Prompt 01 — Socle : données, types et frontière](prompt-01.md) — Fait
- [Prompt 02 — Scénarios du comportement](prompt-02.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 03 — Comportement des oiseaux](prompt-03.md) — Fait — dépend de 02 — vague 1, parallélisable
- [Prompt 04 — Prélèvement des voitures dans la session](prompt-04.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 05 — Perchoirs de Sebring](prompt-05.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 06 — Modèles Blender des oiseaux de Sebring](prompt-06.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 07 — Rendu Godot](prompt-07.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 08 — Rendu Unreal](prompt-08.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 09 — Option « Oiseaux » du launcher](prompt-09.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 10 — Intégration de la vague 1](prompt-10.md) — Fait — dépend de 03, 04, 05, 06, 07, 08, 09
- [Prompt 11 — Preuves Godot et coût](prompt-11.md) — Fait — dépend de 10
- [Prompt 12 — Revue, Unreal et préparation de l'essai](prompt-12.md) — Fait — dépend de 11
- [Prompt 13 — Essai en jeu de Sebring et retouches](prompt-13.md) — Fait — essai en jeu sauté (décision de l'utilisateur, pas d'essai réalisé) — dépend de 12 — essai en jeu
- [Prompt 14 — Modèles des autres espèces](prompt-14.md) — Fait — dépend de 13 — vague 2, parallélisable
- [Prompt 15 — Perchoirs de Long Beach](prompt-15.md) — Fait — perchoirs seuls sur les palmiers, sans groupe au sol — dépend de 13 — vague 2, parallélisable
- [Prompt 16 — Perchoirs de Road Atlanta](prompt-16.md) — Fait — dépend de 13 — vague 2, parallélisable
- [Prompt 17 — Perchoirs de Daytona](prompt-17.md) — Fait — dépend de 13 — vague 2, parallélisable
- [Prompt 18 — Perchoirs de Imola](prompt-18.md) — Fait — dépend de 13 — vague 2, parallélisable
- [Prompt 19 — Généralisation : intégration et vent](prompt-19.md) — Fait — dépend de 14, 15, 16, 17, 18
- [Prompt 21 — Skill import-circuit : oiseaux des circuits importés](prompt-21.md) — Fait — dépend de 05, 09, 19
- [Prompt 20 — Finalisation et essai en jeu](prompt-20.md) — Fait — dépend de 19, 21 — essai en jeu (archivage en attente de validations vertes)
