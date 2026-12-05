# Chantier « long-beach-finition » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-05)

- Besoin : porter Long Beach (importé au plan 48) à la qualité graphique maximale, avec les outils créés par le plan 60 pour Sebring.
- Réussi si : (mesure) en 3440×1440 sur RTX 5060 Ti, préréglage Haut, chaque vue mesurée ≤ 16,7 ms de GPU ; palmiers du mod remplacés ; dents sur les vibreurs ; (essai) 992 GT3 R, tour complet : murs, grillages, chaussée, façades, eau et tribunes ne trahissent plus le « mod brut ».
- Priorité : qualité visuelle sous le budget en Haut ; Ultra sans limite.
- Hors périmètre : client Unreal ; ciel, heure, météo et éclairage de nuit ; tracé IndyCar ; autres circuits ; audio.
- Essais : point visuel à mi-plan (prompt 12) et essai final.

## Faits établis (2026-12-05)

- GLB : 7,50 M triangles, 1 073 matériaux, 708 images, 3 924 maillages. Palmiers 3D du mod : `Tree_Palm_G_001_a.001` 2,51 M, `VEG_Tree_Palm_Top_001_Leaves.001` 0,67 M, `PalmTrunk` 0,22 M (environ 45 %). `pole` 0,78 M, `lampost` 0,19 M, `Firehydrant` 55 k, `BARR_variaton2` 0,23 M.
- Plan 48 : 682 arbres en cartes remplacés, palmiers et pins 3D du mod gardés ; défauts restants : bannières sur grillage semi-transparentes, mouchetis autour des couronnes, palmiers sombres, murs blancs surexposés, fontaine peu visible.
- `replacesMaterials` masque par nom de matériau dans tout le GLB ; `extract_card_trees.py` ne lit que les cartes.
- `road_materials.json` : tous les matériaux sont `road`, aucun `kerb` ; aucun matériau nommé « kerb » : les vibreurs sont à identifier par le maillage physique ou le `.kn5`.
- Matériaux repérés : `water_ocean`, `ROAD_Longbeach__Fountain_water` ; 59 vitres ; 22 `TIRES.*` ; famille `pneus`, `metal`, `beton` déjà dans `materials_look.json`.
- La planche consultée (import du matin du 2026-12-05) peut précéder les washingtonia HD du plan 59.
- Recette `recipes/long_beach.json` : pas de clé `trackside`.

## Options

| Sujet | Retenu | Écarté |
|---|---|---|
| Palmiers | positions lues sur les maillages 3D, washingtonia HD, retrait réversible du GLB | masquage par nom (ni positions, ni retrait des triangles) ; garder le mod |
| Murs | matériau et traces d'abord ; blocs instanciés seulement si l'écart d'emprise p95 < 5 cm | remodeler les murs (risque d'écart avec les obstacles) |
| Vibreurs | dents sur les bandes identifiées, hauteur 6 mm | physique inchangée (la demande validée les inclut) |
| Ordre | après fusion du plan 60 | en parallèle (outils et fichiers communs) |

## Pré-mortem

- Plan 60 non fusionné : prompt 01 bloqué.
- Budget dépassé : palmiers d'abord (gain), puis gains avant ajouts.
- Vibreurs introuvables : prompt 09 bloqué avec inventaire ; le reste continue.
- 1 073 matériaux : classement par expressions relevées sur images, comptes contrôlés.
- Palmiers HD trop uniformes : hauteurs et cap repris des originaux, variantes.
- Murs décalés des obstacles : aucun obstacle ne change.

## Décisions

- 2026-12-05 : recommandations validées par l'utilisateur (Godot seul ; 60 images/s au moins en Haut ; dents en physique ; ciel à part ; point à mi-plan ; photos cherchées par Claude).
- Ni suite headless complète ni `verify-quick` (consigne utilisateur).
- Pas de joints de dalles à Long Beach : chaussée en enrobé ; les rapiéçages sont visuels.
- Revue en Sonnet medium : aucun code de solveur, seulement des données de vibreurs.

## Droits

Le mod reste à son auteur (`attribution.json`) ; GLB et textures au magasin, hors git.

## Après le merge

Dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage long_beach -Store`, puis `sync-assets.ps1 -Collect`.
