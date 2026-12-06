# Chantier « daytona-finition » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-06)

- Besoin : porter Daytona (importé au plan 47, tracé `sportscar`) à la qualité graphique maximale, sur le modèle des plans 61 (Long Beach) et 62 (Road Atlanta).
- Symptôme (utilisateur) : les quatre zones font « mod brut » : murs, grillages et pneus ; tribunes, public et infield ; sols, herbe et chaussée ; vibreurs et végétation. Aucune ne passe avant les autres.
- Réussi si : (mesure) 3440×1440, RTX 5060 Ti, préréglage Haut, chaque vue mesurée ≤ 16,7 ms de GPU (standard des plans 61 et 62) ; murs de pneus instanciés ; dents sur les vibreurs avec le scénario « dents : daytona » ; (essai) un seul essai de l'utilisateur à la fin, qu'il mène lui-même.
- Priorité : qualité visuelle sous le budget en Haut ; Ultra sans limite.
- Hors périmètre : client Unreal ; ciel, heure, météo, nuit ; tri-ovale et autres layouts ; autres circuits ; audio ; physique des sols hors vibreurs ; `tirePatchFollowsSlope` et dévers.
- Lancement : après la fusion des plans 61 et 62 dans `main` (décision utilisateur). Un seul essai, à la fin.
- Rangement (demande utilisateur, 2026-12-06) : à la fin, les fichiers lourds de `content/stages/daytona` (GLB, textures) sont rangés au magasin depuis le dépôt principal pour pouvoir supprimer le worktree ; c'est une étape obligatoire du prompt 15.

## Faits établis (2026-12-06)

- GLB : 552 Mo, 5,75 M triangles, 585 matériaux, 572 images, 1067 maillages (en-tête glTF). Boucle `sportscar` de 5 729 m annoncés, anti-horaire ; arrivée à 5 736 m ; virages relevés jusqu'à 31° de dévers.
- Plus lourds (triangles) : `barr_dayt_poles_diff` 1,08 M (19 %), `GRASS_FIELD_01` 0,95 M, `barr_dayt_guardrail_001_white_diff` 0,24 M, `co_tire_002_diff` 0,23 M, `barr_twall_new_001_diff` 0,22 M, `barr_dayt_guardrail_001_diff` 0,20 M, `veh_rv_a_001_diff` 0,19 M, `obj_dayt_light_spot_001_diff` 0,18 M, `obj_dayt_light_pole_005_diff` 0,13 M, `barr_dayt_rope_diff` 0,11 M, `obj_dayt_speaker_pole_002_diff` 0,11 M.
- Matériaux : chaussée `road_dayt_*` (`rumble*`, `concrete`, `roadline*`, `roaddetail`), sols `shldr_dayt_*`, `terr_dayt_lake*`, `ac_ml_0` à `5`, `GRASS_FIELD_01` ; murs `barr_dayt_*`, `barr_twall_new_001`, `barr_jersey_default_001_diff4`, `co_twall_belt`, `co_tire_002` ; tribunes et bâtiments `bldg_dayt_*` (`grandstand*`, `rising_grandstand*`, `infield*`, `pit*`, `hotel`, `museum`, `airport`, `medcenter`) ; mobilier `obj_dayt_*` (roue Ferris, mâts, haut-parleurs, tunnel) ; paddock `rceday_*` ; véhicules `veh_*` (camping-cars, camions) ; drapeaux `FLAGS_LIT1-3`, `USA_Flag` ; cartes d'arbres `veg_dayt_treewall_*`, `veg_nurb_x_*`, palmiers `veg_x_tree_palm_*`.
- Nœuds : `SKIDS-` (214, déjà masqués), `BBgrass-`, `1GRASS-`, `1KERB_beton`, `marshalls`, `RUNOFFEDGE`, `barr_twall_stack_1x3`, `obj_dayt_turn_arrow_001`.
- `materials_look.json` : `hiddenNodes`, `opaque`, trois familles (`pneus`, `metal`, `beton`). `vegetation.json` : 711 arbres, 6 matériaux remplacés. Ni `kerbs.json`, `trackside.json`, `ribbons.json`, `dressing.json` ; ni lot ni clé `trackside` dans la recette (`recipes/daytona.json` : `visualKeepPhysical`, `followSlope`, `vegetation`).
- Floride : palmiers autorisés (`washingtonia`, `sabal`, `saw_palmetto`, `slash_pine`, `scrub`) ; pas de chênes de Géorgie hors besoin.
- Outils des plans 61 et 62 (`inventory_glb.py`, clés `walls`, `multilayer`, `underpasses`, `rural`, `kerbs.material` liste, `dressing/<id>_patches.json`) : présents dans `main` seulement après leur fusion ; le prompt 01 revérifie les noms.

- Public d'AC (demande du 2026-12-06, tribunes vides) : `rt_daytona_crowds.kn5` = 18 plans invisibles sans texture (`null.dds`), AC fournit ses sprites ; AC absent de la machine. Réimport avec une option `showHidden` essayé puis abandonné (cartes transparentes, aucun gain) ; le public vient du prompt 11 (`rows`, personnages 3D), positionné d'après ces plans. L'étape `arbres` de l'import Daytona échoue d'ailleurs sur `roadCheck: ac_ml_1` (médiane 21,7 m ≥ 8 m) avec le GLB actuel : écart préexistant, à corriger si Daytona est réimporté.

## Options

| Sujet | Retenu | Écarté |
|---|---|---|
| Départ | après fusion des plans 61 et 62 | tout de suite : outils communs pas encore essayés |
| Vibreurs | dents à l'image et à la physique, 6 mm, pas 0,30 m | image seule |
| Poteaux (1,08 M) | instanciation `fence`/`pole` après relevé | laisser le mod (19 % du GLB) |
| Herbe 3D du mod (0,95 M) | relevé puis décision bornée au prompt 06 : distance, remplacement par l'herbe du client | la garder sans mesure |
| Parallélisme | un worktree, un propriétaire par fichier, fragments, une intégration | un worktree par prompt (GLB de 552 Mo copié chaque fois) |

## Pré-mortem

- Outils des 61 et 62 changés par leurs essais : le prompt 01 revérifie les noms du contrat.
- Écritures simultanées : propriétaires de fichiers ; erreurs vues à l'intégration seulement.
- Listes `families` de fragments qui s'écrasent (vu au 61) : un fragment ne donne que des règles à ajouter.
- Rendu jugé sans captures : défauts découverts à l'essai final.
- Dévers de 31° : repères de route et dents jugés sur le banking, scénario « dents : daytona » avec relevé GLB/contact.
- Poteaux, herbe 3D ou piles de pneus de forme irrégulière : conservés et comptés, gain annoncé.
- GLB de 552 Mo : chaîne et import longs ; un seul processus Godot ou `dotnet` à la fois.
- Fichiers lourds oubliés dans le worktree : prompt 15, rangement obligatoire et `sync-assets -Check`.

## Décisions

- 2026-12-06 : quatre zones, essai unique de l'utilisateur à la fin, départ après fusion de 61 et 62.
- Consignes reprises du 62 : exécution parallèle, ni suite headless complète ni `verify-quick`, aucune prise d'écran regardée, `gpu_ms` au prompt 14 seulement.
- Revue repliée dans le prompt 14 (Sonnet medium) : données de vibreurs, pas de solveur.

## Droits

Le mod reste à son auteur (`attribution.json`, Reboot Team, licence à vérifier) ; GLB et textures au magasin, hors git ; aucune marque réelle ajoutée (les bannières et logos du mod existent déjà : texture gardée, rien de nouveau).
