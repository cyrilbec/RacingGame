# Chantier « long-beach-finition » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-05)

- Besoin : porter Long Beach (importé au plan 48) à la qualité graphique maximale, avec les outils créés par le plan 60 pour Sebring.
- Réussi si : (mesure) en 3440×1440 sur RTX 5060 Ti, préréglage Haut, chaque vue mesurée ≤ 16,7 ms de GPU ; palmiers du mod remplacés ; dents sur les vibreurs ; (essai) 992 GT3 R, tour complet : murs, grillages, chaussée, façades, eau et tribunes ne trahissent plus le « mod brut ».
- Priorité : qualité visuelle sous le budget en Haut ; Ultra sans limite.
- Hors périmètre : client Unreal ; ciel, heure, météo et éclairage de nuit ; tracé IndyCar ; autres circuits ; audio.
- Essais : un seul, à la fin (modifié le 2026-12-05).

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
| Ordre | tout de suite, depuis `feature/sebring-finition` ; ce qui manque du plan 60 en vague 2 | attendre la fusion (bloquant) ; réécrire les outils manquants (doublon, conflits) |
| Parallélisme | un worktree, un propriétaire par fichier, fragments, une intégration | un worktree par prompt (copie du GLB et import de 950 Mio chacun, fusions) |

## Pré-mortem

- Plan 60 inachevé : prompts 15 et 16 bloqués ; fusionner le 61 emporte les commits du 60.
- Écritures simultanées dans un worktree : propriétaires de fichiers ; erreurs de compilation vues au prompt 21 seulement.
- Rendu jugé sans captures : défauts visuels découverts à l'essai final.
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

- 2026-12-05 (consigne utilisateur : au plus vite, maximum d'agents, essai final seul, économie de tokens) :
  - retirés : 02 (vues et référence, repris par 18 ; plus de référence « avant »), 04 (gains préalables, repris par 18), 12 (point de mi-plan), 19 (revue, repliée dans 18) ;
  - ajoutés : 21 (intégration) ; massifs passés de 14 à 15 (`place_undergrowth.py` pas encore écrit) ;
  - photos de référence abandonnées (inventaire du GLB à la place) ; ni captures regardées ni `gpu_ms` avant le prompt 18 ;
  - murs : pas de blocs instanciés ; efforts baissés sur 06, 07, 10, 11, 14.

## Droits

Le mod reste à son auteur (`attribution.json`) ; GLB et textures au magasin, hors git.

## Après le merge

Dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage long_beach -Store`, puis `sync-assets.ps1 -Collect`.
