# Chantier « unreal-sols-vegetation » — index

Orchestrateur : Haiku, thinking low

Objectif : donner au décor Unreal des sols à couches qui se mouillent, de l'herbe en brins près de la caméra et les arbres de Sebring en Nanite, placés depuis `vegetation.json`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 52-unreal-sols-vegetation

## Règles communes

- Une seule instance d'Unreal à la fois ; indépendant des plans 49 à 51, sauf la fusion du code du plan 46.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `build.ps1`, `build-materials.ps1`, `import-content.ps1` et les planches du prompt ; suite complète et `verify-quick.ps1 -Client all` au prompt 06.
- Rien sous `Content/` n'est commité. Un PNG ne s'ouvre que pour un « contrôle à l'œil ».

## Contrats figés

- [contrat-sols.md](contrat-sols.md) : humidité globale, maîtres de sol, re-parentage, arbres, herbe.

## Acquis
- Prompt 01 : MPC_RgWeather (OffRoadWetness) et MF_RgWetGround générés ; ARacingEnvironment::Tick écrit look.off_road_wetness et journalise RG_ENV mouille (0,129 → 0,990 sous pluie).
- Prompt 01 : rugosité bornée après le facteur (contrat, appliqué) alors que Godot borne avant ; MF_RgWetGround à brancher au prompt 02.
- Prompt 02 : maîtres M_RgMultilayer, M_RgGroundSimple, M_RgFoliage ; re-parentage par rg_ground_import.py avant build_map, textures dans /Game/Imported/Stages/<id>/SolTextures ; lancer build-materials avant import-content ; Content contient Imola et Sebring (/Game/Maps/Sebring).
- Prompt 02 : bac à gravier d'Imola plus clair sous pluie (0,71→0,76) par le spéculaire importé ; multicouches de route sans détail d'asphalte ni film mouillé Godot ; GRAVELY* et CHAIRSANDMISC_1 classés sols comme Godot, imola_a à imola_d non classés.
- Prompt 02 : comparer sec et pluie par zones (exposition auto) ; planches p02-sebring et p02-imola_2024 en 1280×720 ; hachures sur l'herbe de Sebring en vue rasant à vérifier en jeu.
- Prompt 03 : ARacingVegetation et rg_vegetation_import.py (LOD0 Nanite, PreserveArea, WPO coupé au-delà de 60 m, M_RgBark) ; 3099 arbres, 5 essences, écarts de placement 0,000 cm ; les 15 GLB d'arbres, non versionnés, sont copiés du dépôt principal dans le worktree.
- Prompt 03 : gpu_ms Sebring sec, Haut, 1280×720 (p02 → p03) : depart 4,26 → 4,42 ; aerien 4,44 → 5,11 ; arbres 4,93 → 5,23 ; arbres-loin 4,79 → 5,13.
- Prompt 03 : build-materials affiche encore « Failed to compile M_RgMultilayer » (CollectionParameter None) avant une recompilation réussie.
- Prompt 04 : herbe = acteur RgGrass rempli à l'import, densité 0/0,5/1/1,5 par préréglage ; Sebring jusqu'à environ 404 000 touffes et 1 085 composants, reconstruction au saut de caméra jusqu'à 101 ms CPU (RG_GRASS saut) ; planches tags p52-04-<spéciale> en 1280×720 ; quelques brins débordent sur la bordure béton (rasant Sebring).
- Prompt 04 : gpu_ms Haut sec : Imola depart 4,60 → 4,74, rasant 4,44 → 4,75, ligne 4,40 → 5,12 ; Sebring rasant 4,64 → 5,86, aerien 5,11 → 6,51, arbres-loin 5,13 → 6,49.
- Prompt 04 : en commandlet EditorStaticMeshLibrary est sans effet : réglages de la touffe par pipeline Interchange ; configure_stage_mesh (antérieur) l'utilise, à vérifier ; pas de dégâts d'herbe comme dans Godot.
- Prompt 05 : gpu_ms Sebring sec 1280×720 (aerien / arbres / arbres-loin ; depart) : Bas 3,19 / 3,08 / 3,05 ; 2,61 — Moyen 5,02 / 4,89 / 4,93 ; 3,82 — Haut 6,53 / 6,31 / 6,48 ; 4,46 — Ultra 10,99 / 11,82 / 11,62 ; 7,64.
- Prompt 05 : pas d'InstanceEndCullDistance : Haut aerien +27,8 % sur le prompt 03, sous le seuil de 30 % (mesure incluant l'herbe) ; planches Bas, Moyen, Ultra non contrôlées à l'œil.
- Prompt 06 : finalisé sans suite headless ni verify-quick (dérogation) ; README Unreal à jour (Sebring importé) ; capture Sebring Haut 1280×720 tag p52-06 (35 fichiers, 141 s, sans échec).

## Prompts

- [Prompt 01 — Humidité globale du sol](prompt-01.md) — Fait
- [Prompt 02 — Maîtres de sol et re-parentage](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Arbres de Sebring](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Herbe en brins](prompt-04.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 05 — Coût et préréglages](prompt-05.md) — Fait — dépend de 03, 04
- [Prompt 06 — Finalisation](prompt-06.md) — Fait — dépend de 05 — essais en jeu (tour de Sebring : LOD, herbe)
