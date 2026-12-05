# Chantier « road-atlanta-finition » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-05)

- Besoin : porter Road Atlanta (importé au plan 57) à la qualité graphique maximale, sur le modèle du plan 61 (Long Beach).
- Symptôme (utilisateur) : quatre zones font « mod brut » : herbe, gravier et sols ; forêt et horizon ; pneus, murs et grillages ; public, stands et ponts. Aucune ne passe avant les autres.
- Réussi si : (mesure) en 3440×1440 sur RTX 5060 Ti, préréglage Haut, chaque vue mesurée ≤ 16,7 ms de GPU ; murs de pneus instanciés ; dents sur les vibreurs, avec le scénario « dents : road atlanta » ; (essai) 992 GT3 R, tour complet : les quatre zones ne trahissent plus le mod.
- Priorité : qualité visuelle sous le budget en Haut ; Ultra sans limite.
- Hors périmètre : client Unreal ; ciel, heure, météo et éclairage de nuit ; autres layouts ; autres circuits ; audio ; physique des sols hors vibreurs.
- Lancement : après l'essai en jeu de Long Beach et la fusion du plan 61 dans `main` (décision utilisateur). Un seul essai, à la fin.

## Faits établis (2026-12-05)

- GLB : 455 Mo, 2,87 M triangles, 76 matériaux, 70 images, 868 maillages (en-tête glTF). Plus lourds : `tire_stack` 1,06 M (37 %), `vehicles_1` 0,44 M, `WALLS` 0,26 M, `RATL_FENCE2` 0,16 M, `RATL_FENCE_POLE` 0,13 M, `NULL` 61 k, `Material #19174` 60 k, `ratl_vehicles2` 54 k, `alfie_bushes` 46 k, `portablelight` 35 k.
- Nœuds : `T1_Twal_*`, `Esses_Twal_*` (murs de pneus), `VISKRB.Tn`, `Wood_Fence_*`, `infield_fence`, `outfield_fence`, `EZuptents`, `RATL_RVs`, `Parked_Cars`, `generator_*`, `ballon_zep`, `ballon_string_flags`, `Tn_Billboard`.
- Boucle de 4086 m, sens horaire, dénivelé 39 m. `RATL_KERB` et `RATL_KERB2` classés `kerb` ; `RATL_MAINGRASS` et `RATL_GRASS_DAMAGE` classés `road` (retour R36).
- `materials_look.json` : `hiddenNodes`, `road` (`RATL_CONC_PITS`), familles `pneus`, `metal`, `beton`. 1676 arbres (782 `live_oak`, 479 `laurel_oak`, 415 `slender_oak`). Ni `kerbs.json`, ni `trackside.json`, ni `ribbons.json`, ni `dressing.json` ; ni lot ni clé `trackside` dans la recette.
- Défauts parqués du plan 57 : buissons `alfie_bushes` en aplats gris (deux correctifs sans succès) ; dalle `RATL_CONC_PITS` trop claire ; route brillante et herbe pâle à contre-jour ; sol pâle sous la forêt ; halos alpha-hash dans le ciel ; décalques d'ombre en pointillés noirs ; conifères rendus en `slender_oak`.
- `build_kerbs.py` n'accepte qu'un matériau par lot ; `place_undergrowth.py` hors ville a des essences de Floride en dur (`saw_palmetto`) ; `build_patches.py` a les stations des stands de Sebring en dur.
- Outils du plan 61 absents de `main` au 2026-12-05 (`inventory_glb.py`, `street_furniture.py`, `place_horizon.py`, clés `walls`, `multilayer`, `underpasses`) ; ses prompts 18 et 20 restent à faire.

## Options

| Sujet | Retenu | Écarté |
|---|---|---|
| Départ | après l'essai Long Beach et la fusion du 61 | tout de suite depuis sa branche : défauts des outils communs reproduits, fusion du 62 emportant le 61 |
| Vibreurs | dents à l'image et à la physique, 6 mm, pas 0,30 m | image seule ; inchangés |
| Pneus | piles relevées sur le GLB, `tyre` instanciés | garder le mod (37 % des triangles) |
| Buissons | cartes `alfie_bushes` remplacées par des `scrub` 3D | troisième correctif de matériau (deux échecs) |
| Horizon | forêt lointaine en imposteurs et sous-bois | tours de `place_horizon.py` (circuit de ville) |
| Chaussée | grain, réparations et taches ; gomme et traces du mod gardées | `build_marks.py` (doublon avec `GROOVE` et `RATL_SKIDS*`) |
| Parallélisme | un worktree, un propriétaire par fichier, fragments, une intégration | un worktree par prompt (copie du GLB et import chacun) |

## Pré-mortem

- Outils du 61 changés par son essai : le prompt 01 revérifie les noms du contrat.
- Écritures simultanées : propriétaires de fichiers ; erreurs vues à l'intégration seulement.
- Listes `families` de fragments qui s'écrasent (vu au 61) : un fragment ne donne que des règles à ajouter.
- Rendu jugé sans captures : défauts découverts à l'essai final.
- Piles de pneus irrégulières : conservées, gain moindre, annoncé.
- Vibreurs introuvables ou dents déjà en 3D : prompt 05 `Bloqué` avec inventaire, le reste continue.
- Forêt lointaine coûteuse en Haut : plafonds au prompt 13, réglage au 14.
- Murs décalés des obstacles : aucun obstacle ne change.

## Décisions

- 2026-12-05 : choix validés par l'utilisateur (lancement après Long Beach ; dents image et physique ; quatre zones prioritaires).
- Consignes reprises du 61 : exécution parallèle, essai final seul, ni suite headless complète ni `verify-quick`, aucune prise d'écran regardée, `gpu_ms` au prompt 14 seulement.
- Revue repliée dans le prompt 14, en Sonnet medium : aucun code de solveur, seulement des données de vibreurs.
- Forêt (13) en vague 1 pour le code et la configuration (parallélisme maximal) ; sa génération et la relance de l'habillage sont faites à l'intégration (12), car les rejets lisent `trackside.json` et `dressing.json`.
- Le prompt 01 génère aussi les repères de Sebring et de Long Beach : les preuves « mêmes octets » de la vague 1 se font sans `dotnet`.

## Droits

Le mod reste à son auteur (`attribution.json`, licence à vérifier) ; GLB et textures au magasin, hors git ; aucune marque réelle ajoutée.

## Après le merge

Dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage road_atlanta -Store`, puis `./tools/content/sync-assets.ps1 -Collect`.
