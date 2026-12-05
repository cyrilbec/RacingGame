# Chantier « long-beach » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-04)

- Besoin : rouler à Long Beach (circuit urbain, tracé IMSA) avec le même niveau d'intégration que Sebring.
- Réussi si : (mesure) import sans clé de surface inconnue ni maillage écarté, route de 3 100 à 3 250 m, contrôles headless et Godot verts ; (essai) 911 Cup : tour propre, chrono et passages corrects, murs présents là où on les voit, aucun trou de décor, arbres 3D en place.
- Priorité : tour propre d'abord ; le rendu suit.
- Hors périmètre : tracé IndyCar (défaut du mod) ; allègement du décor pour la cadence (mesuré à l'essai, décision ultérieure) ; client Unreal (chargé par le contrat de frontière, rendu non travaillé) ; nouvelles essences d'arbres ; éclairage de nuit et lumières CSP (`ext_config.ini`) ; foule et officiels animés ; physique et FFB (aucun changement).

## Base

Branche `feature/long-beach` créée depuis `feature/daytona` (décision utilisateur) : Long Beach réutilise l'option `-Exclude`, les cartes de surfaces et les listes de circuits du plan 47, et fusionne après lui. Le prompt 01 exige le plan 47 terminé et fusionne son état final (ou `main` s'il y est déjà) ; sinon `Bloqué`.

## Faits établis (2026-12-04)

- Mod : `C:\Projets\RacingGame-ressources\ac_tracks\long_beach_2024` (auteur « turtle », 2024). Deux tracés : défaut (IndyCar, `models.ini`, `ai/` à la racine) et `long_beach_imsa` (`models_long_beach_imsa.ini`, sous-dossier). Même ruban : 3 167 m annoncés, 8 à 14 m de large, 30 stands.
- `models_long_beach_imsa.ini` : 36 modèles. `bridge_lights.kn5` et `brake-markers.kn5` y figurent mais sont absents du disque : l'importeur les ignore sans rien dire (`model_files`, `path.exists`). `physics_road_surface.kn5` a `POSITION=295,20,325` (appliquée par l'importeur ; 20 m de hauteur à vérifier). Toutes les `ROTATION` sont nulles. Les avions sont des `DYNAMIC_OBJECT` (ignorés).
- Poids : ≈ 1,6 Gio de `.kn5` dont `buildings` 439 Mo, `assets` 405 Mo, `palmtrees` 350 Mo. Risque de GLB très lourd.
- Surfaces : ASPHALT, KERB, ROAD, GRASS, SAND connues ; CARPET (gazon synthétique, 0,91, valide) et PITS (stand, 0,96) absentes de `SURFACES` de `import_ac_track.py` : carte `surface-maps/long_beach.json`.
- Arbres : la liste CSP `extension/csp_trees/tree_pos_3D.txt` (160 palmiers, 70 sycomores, 50 ormes, 48 hêtres ; `size` moyen 0,90) est **désactivée** dans `ext_config.ini` (`ACTIVE = 0`) ; les arbres affichés viennent de `palmtrees.kn5`, `palmtrees2.kn5`, `trees.kn5`, `trees1.kn5`. Nature (cartes ou volumes) et recouvrement avec la liste CSP inconnus : le prompt 03 les mesure.
- `tree.ini` du hêtre : `HEIGHT=15`. Les autres essences CSP sont empaquetées dans des `.bin`.
- Repères : AC Y haut ; GLB/Godot `(x, y, z) → (z, y, −x)` (`ac_visual.to_godot`), sans recentrage ; `vegetation.json` est en repère Godot.
- `extract_card_trees.py` (Sebring) : cartes du GLB → `vegetation.json` ; filtre à la demi-largeur de `rubber`, `rMaxM`, chêne étroit, graine fixe.

## Options et décisions

| Sujet | Retenu | Écarté |
|---|---|---|
| Tracé | IMSA (cohérent 911 Cup, AMG GT3) | IndyCar ; les deux (double magasin) |
| Base | `feature/daytona` | `main` seul (refaire `-Exclude`, conflits) |
| Exclusions | `audio.kn5`, officiels animés (`official_talking/walking/sitting`, squelettes figés en pose de liaison) | dirigeable (statique dans AC aussi), foule, décor lourd (allègement hors périmètre) |
| CARPET / PITS | reprennent les entrées `LINES` / `PITLANE` de la table | classement au frottement (CARPET deviendrait route pleine adhérence) |
| Arbres | règle écrite d'avance, appliquée au prompt 04 d'après la mesure du prompt 03 (`contrat-arbres.md`) : liste CSP si elle recouvre les arbres `.kn5`, sinon cartes comme Sebring, sinon `Bloqué` | trancher au jugé |
| Arbres (amendé au prompt 03, mesure) | cartes seules remplacées (682 arbres, 7 matériaux), palmiers et pins 3D du mod gardés, `clearanceM` 2 m (arbres derrière les murs) | liste CSP (placement indépendant : 33 % à moins de 3 m, repère vérifié) ; remplacer les palmiers 3D |
| Essences CSP | palmier → `washingtonia` (l'essence réelle de Long Beach), sycomore → `live_oak`, orme et hêtre → `laurel_oak` | nouvelles essences (hors périmètre) |

Pas de prompt « Revue » : ni physique ni FFB ne changent.

## Pré-mortem

- Plan 47 non fini au lancement : prompt 01 `Bloqué`.
- `physics_road_surface.kn5` flottant à 20 m : contrôle chiffré au prompt 02, réimport avec exclusion si l'écart dépasse 0,5 m.
- GLB trop lourd (import Godot qui échoue ou très long) : `Bloqué` avec journal ; réduction de textures à décider ensuite.
- Murs absents (circuit urbain) : nombre d'obstacles au prompt 02 ; essai en jeu.
- Arbres doublés ou manquants : règle de recouvrement à 70 % dans les deux sens.
- Palmiers serrés contre les murs aplatis par `rMaxM` : essai en jeu ; pas de cas particulier dans ce plan.
- Cadence : mesurée à l'essai final ; allègement = décision ultérieure.

## Droits

Le mod reste à son auteur ; `attribution.json` le nomme. GLB et textures au magasin, hors git ; fichiers dérivés suivis, comme pour Sebring et Daytona.
