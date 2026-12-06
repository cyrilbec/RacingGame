# Chantier « imola-finition » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-06)

- Besoin : porter Imola 2024 (`imola_2024`) à la qualité graphique maximale, sur le modèle des plans 61 (Long Beach), 62 (Road Atlanta) et 65 (Daytona).
- Symptôme : circuit issu d'un modèle Sketchfab (« layout » : surtout piste, vibreurs, murs), sans aucun des fichiers de finition des quatre autres circuits (`kerbs.json`, `trackside.json`, `dressing.json`, `vegetation.json`, lot, recette).
- Zones demandées (utilisateur, 2026-12-06) : murs, pneus, glissières ; vibreurs à dents ; sols, herbe, chaussée ; tribunes, public, paddock, végétation. Aucune ne passe avant les autres.
- Réussi si : (mesure) 3440×1440, RTX 5060 Ti, préréglage Haut, chaque vue mesurée ≤ 16,7 ms de GPU ; murs de pneus instanciés ; dents sur les vibreurs avec le scénario « dents : imola » ; (essai) un seul essai de l'utilisateur à la fin, qu'il mène lui-même.
- Priorité : qualité visuelle sous le budget en Haut ; Ultra sans limite.
- Hors périmètre : client Unreal ; ciel, heure, météo, nuit ; autres layouts ; autres circuits ; audio ; physique des sols hors vibreurs ; oiseaux (plan 64).
- Lancement : après la fusion du plan 65 dans `main` (décision utilisateur, 2026-12-06) : outils stabilisés par ses essais. Un seul essai, à la fin, rangement des fichiers lourds au prompt 15.

## Faits établis (2026-12-06)

- GLB `imola_circuit_2024_layout.glb` : 154 Mo, ~1,60 M triangles, 93 matériaux, 92 images, 110 maillages, 115 nœuds, racine `rj_imola_2024_0`. Source Sketchfab « Imola Circuit 2024 layout », Dave Love, CC-BY-4.0 (`attribution.json`). Pas de circuit Assetto Corsa : aucun dossier dans `ac_tracks`, aucune recette `tools/content/assetto_corsa/recipes/imola_2024.json`.
- Matériaux dominants (sommets) : `asphalt.001` (56 k), `curbs.001` (41 k), `asphalt_dark.001`, `brd.001`, `grass.001`, `groove.001`, `green.001`, `curb_green.001`, `asph_old.001`, `imola_a` à `imola_d.001`, `imola_paint.001`, `walls.001`, `tyrewall.001`, `galvanized.001`, `whiteconc.001`, `pit_conc.001`. Rôles à confirmer par l'inventaire (prompt 01).
- Route : 2 478 repères, 0 à 4 940,36 m, sans dévers (clé `bank` absente), sens annoncé anti-horaire (README, à recouper). Arrivée 4 940,36 m, points de passage 1 016, 1 997, 2 978, 3 959 m.
- Présents : `stage.json`, `route.json`, `obstacles.json`, `materials_look.json` (3 familles `pneus`, `metal`, `beton`), `road_materials.json`, `attribution.json`, `terrain.bin`, `far_height.bin`, `rubber.bin`, `water.bin`. Absents : `kerbs.json`, `trackside.json`, `dressing.json`, `vegetation.json`, lot, recette.
- Outils présents : `inventory_glb.py`, `build_kerbs.py`, `place_objects.py`, `place_dressing.py`, `place_undergrowth.py`, `build_patches.py`, `build-trackside.ps1`, fixture `tools/content/road_uv/imola_road_frames.json`, `tools/godot/verify_imola_stage.gd`. Le lien entre chaîne `build-trackside.ps1` et lot passe par la recette des circuits AC : à résoudre au prompt 01 pour Imola sans recette.
- Végétation : bibliothèque `content/vegetation/species.json` d'essences américaines (chênes, pins, palmiers) ; aucune essence propre à l'Émilie-Romagne. Demande de l'utilisateur (2026-12-06) : générer les arbres adaptés au lieu. Retenu : trois essences (prompts 16 à 18) : platane (parc des Acque Minerali), peuplier d'Italie (bordures de champs et de canaux), cyprès d'Italie (talus et enceintes) ; chênes existants (`slender_oak`) et `scrub` complètent. Cinq variantes par nouvelle essence (demande de l'utilisateur, 2026-12-06 ; les essences existantes gardent 3) : clé `variants` de `species.json` lue par `place_undergrowth.py`, décorrélation des voisins au prompt 13. Méthode du plan 59 (photos libres par sous-agent, aucune sollicitation de l'utilisateur, pas de boucle d'aperçus).
- Plans voisins : 63 (vent) et 64 (oiseaux) citent Imola (perchoirs, `wildlife.json`) : rien à y toucher.

## Plan 67 (2026-12-06)

Le plan 67 (« vegetation-lieux », sur `main`) impose la flore du lieu réel et un contrôle `check_flore.py`, et classe Imola « hors périmètre (plan 66) ». Ce plan applique donc ses règles : essences autorisées d'Imola, essences manquantes créées, ligne `imola_2024` au contrôle (contrat-flore). Lancement après la fusion de 65 et 67.

## Options

| Sujet | Retenu | Écarté |
|---|---|---|
| Départ | après fusion du plan 65 | tout de suite : outils du 65 encore mouvants |
| Gabarit | plan 65 transposé (vague 1 de 11 prompts parallèles, intégration, preuves, finalisation) | plan réduit : le circuit n'a aucun des fichiers de finition |
| Contenu absent du modèle | relevé d'abord (prompt 01), puis habillage par la bibliothèque (`dressing`) | inventer des bâtiments dans le GLB |
| Essences | trois nouvelles (platane, peuplier d'Italie, cyprès d'Italie) + existantes | existantes seules : flore américaine incohérente en Émilie-Romagne ; pin parasol, charme, saule : notés, non faits (un tour complet de forêt d'Imola se contente de trois silhouettes) |
| Parallélisme | un worktree, un propriétaire par fichier, fragments, une intégration | un worktree par prompt |

## Pré-mortem

- Le modèle « layout » n'a ni tribunes, ni bâtiments, ni arbres : les prompts 08, 09, 10 et 11 le constatent au relevé, le disent et habillent par la bibliothèque (zones tirées des repères du circuit) au lieu de classer des matériaux inexistants.
- Aucune recette ni lot : la liaison chaîne ↔ lot est tranchée au prompt 01 avant la vague 1 ; échec : `Bloqué`.
- Sans dévers : pas de cas de banking, mais repères de route à vérifier (sens, stations des virages).
- Noms de matériaux à suffixe `.001` : expressions des familles à tester par script sur l'inventaire (un `.` est un caractère de regex).
- Écritures simultanées et listes `families` qui s'écrasent : propriétaires de fichiers, fragments (leçon des 61 et 65).
- Chaîne de trois essences longue (Blender) : sortie bornée, un aperçu au plus ; essence qui échoue après escalade : retirée et les autres essences servent (le 12 intègre le reste).
- Rendu jugé sans captures : défauts découverts à l'essai final.
- Fichiers lourds oubliés dans le worktree : prompt 15, rangement obligatoire et `sync-assets -Check`.

## Décisions

- 2026-12-06 : quatre zones, essai unique à la fin, départ après fusion du 65, mêmes standards que le 65.
- Consignes reprises du 62 et du 65 : exécution parallèle, ni suite headless complète ni `verify-quick`, aucune prise d'écran regardée, `gpu_ms` au prompt 14 seulement.
- Revue repliée dans le prompt 14 (Sonnet medium) : données de vibreurs, pas de solveur.

## Droits

Modèle de Dave Love, CC-BY-4.0 : attribution conservée (`attribution.json`, README), mention reprise si des textures ou objets en sont dérivés. GLB et textures au magasin, hors git. Aucune marque réelle ajoutée ; bannières et logos du modèle gardés tels quels.
