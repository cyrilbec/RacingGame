# Prouver un circuit sans l'utilisateur

Pour les sous-agents du skill `/import-circuit`.

## Commandes

| But | Commande (racine du worktree) |
| --- | --- |
| Inventaire et recette proposée | `python -I tools/content/assetto_corsa/inventory_ac_track.py <mod> --id <id> --json artifacts/ac-import/<id>/inventaire.json --recipe tools/content/assetto_corsa/recipes/<id>.json` |
| Contact seul, itération rapide (≈ 15 s) | `./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe <id> -Contact`, puis `./tools/content/assetto_corsa/validate-ac-track.ps1 -Stage <id> -Stages artifacts/ac-essai/<id>/stages -Phase contact` |
| Import complet | `./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe <id> -NoStore -ImportGodot` (`-Force` pour refaire) |
| Recette complète | `./tools/content/assetto_corsa/validate-ac-track.ps1 -Stage <id> -Godot -Capture -Recipes` |
| Situer un point | `python -I tools/content/assetto_corsa/audit_stage.py <id> --locate=<x>,<y>` |

`-Contact` (sans textures) suffit pour tout ce qui touche le contact, la route, le chrono et les obstacles : ne payer l'import complet qu'une fois ceux-ci verts.

## Portes

| Porte | Contrôle | Seuil | Si elle échoue |
| --- | --- | --- | --- |
| V1 C01–C03 | package lisible ; chrono ordonné ; route sans cassure, pente, ni boucle ouverte | 2,5 m ; 30 deg ; 30 % ; 1 m | axe (`-Axis`), mode, layout |
| V1 C04 | contact sous la voiture ; axe sur asphalte ou vibreur | aucun trou à ±1 m ; 99 % ; bords en avertissement | clé écartée, fichier exclu à tort (retours R10) |
| V1 C05 | marches le long de la route | 6 cm (dérivée seconde à 25 cm) | maillages en double, priorité des surfaces |
| V1 C06 | aucun obstacle sur la trajectoire | 0 à ±1 m | clé prise pour un mur, `exclude` |
| V1 C08 | dévers et patch de pneu | p99 10 deg sans `followSlope` | recette |
| V1 C10 | décor visible sous le contact, par matériau, à ±12 m | 2 % sans décor | `visualKeepPhysical` (R30, R31) |
| V1 C11 | matériaux transparents classés (avertissement) | liste lue | `materials` avec `alphaMode` `Opaque` (R32) |
| V1 C12–C14 | fichiers de livraison, `.import`, listes du dépôt | tout présent | import complet, R66 |
| V1 C15 | `site.json` (`python -I tools/content/check_site.py`) | code de retour 0 ; `fitResidualM` ≤ 15 m | `site_orientation.py --stage <id> --write` (cache OSM) ; sans `site.json`, le rendu reste « Actuel » |
| V2 | chargeur du jeu, chrono et rejeu | PASS | package |
| V3 | tour d'IA des trois voitures | tous terminés, 20 % du meilleur | situer l'arrêt (R20) |
| V4 | import Godot | aucune erreur sur le circuit | ressource |
| V5 | rejeu d'un tour dans le client | démarre, aucune ligne `ERROR` (`ROADUV` compris) | matériaux, cuisson |
| V6 | arbres 3D | `verify_vegetation.gd` PASS ; `python -I tools/content/check_flore.py --stage <id>` OK ; chaque essence du `vegetation.json` figure dans la flore du lieu réel de `contexte.md` | configuration des arbres, essence manquante à générer |
| V7 | captures sèches et mouillées, planche | produite, puis jugée | liste ci-dessous |
| V8 | importeur sans régression | circuits livrés identiques | le changement de l'importeur |

Complet = V1 à V8 `PASS` ou `DEROG` justifiée, **et** liste visuelle sans `non`. Une porte `NON LANCE` n'est pas passée.

## Juge visuel

La planche (`artifacts/ac-validation/<id>/planche.png`, vues dans `captures/rendu-piste/import-<id>/`) est lue par un sous-agent qui n'a ni importé ni réglé le circuit (`sonnet`, medium). Les nombres ne voient pas ces défauts : des portes toutes vertes ont déjà coexisté avec des arbres en carrés translucides.

Pour chaque ligne : `oui / non / indécidable`, avec les noms des vues en défaut. Ouvrir en pleine taille toute vue douteuse. Avant de juger la lumière et les couleurs, comparer à la planche d'un circuit livré : `./tools/godot/capture-track-render.ps1 -Tag reference -Stage sebring -State sec -Quality Haut -Tour 12 -GodotPath <console Godot>` puis `python -I tools/content/assetto_corsa/contact_sheet.py captures/rendu-piste/reference artifacts/ac-validation/<id>/reference.png`.

1. Route continue, texturée, sans trou ni plaque d'une autre matière.
2. Aucun calque flottant, doublé ou scintillant (traces, joints, marquages).
3. Herbe, vibreurs, graviers et voie des stands visibles, dès le départ.
4. Aucun aplat ni rectangle translucide : arbres, feuillage, panneaux.
5. Grillages et vitres transparents ; véhicules, bâtiments, logos au sol opaques.
6. Aucun carré noir, blanc ou magenta, aucune texture manquante.
7. Aucun objet, véhicule ou paroi en travers de la piste.
8. Par temps sec, la route et l'herbe ne paraissent ni mouillées ni délavées.
9. Sous la pluie, route, dégagements, calques et herbe sont mouillés de façon cohérente.
10. Arbres à l'échelle, posés au sol, absents de la piste.
11. Horizon fermé : pas de vide sous le décor sur les vues hautes.
12. Vue `depart` : au départ, face au sens de course, ligne ou portique visibles.

`non` : correctif, nouvelle planche. `indécidable` : va à l'essai final avec le nom de la vue.

## Contrôles anti-complaisance (recette)

1. Aucun seuil de `audit_stage.py` ou de `validate-ac-track.ps1` modifié dans `git diff racinggame-github/main...HEAD` sans calibration écrite sur tous les circuits livrés.
2. Chaque dérogation de la recette porte une mesure, une cause établie dans le mod et une borne serrée.
3. Listes de référence du headless : entrées ajoutées seulement.
4. Données des circuits livrés inchangées (`git diff --stat` sur leurs dossiers ; V8).
5. V3 : temps plausibles au regard de la longueur (80 à 220 km/h de moyenne) et mode `loop` conforme au tracé ; longueur proche de celle de `ui_track.json` (écart de plus de 5 % : à expliquer).
6. La planche a été produite après le dernier changement du circuit.
7. Un échec se rejoue sur la base avant d'être imputé à la branche.

## Ce que rien ici ne prouve

Ressenti au volant et retour de force, vibreurs et bosses, scintillement en mouvement, coupes possibles, voie des stands et limiteur, fluidité en plein écran 3440×1440, client Unreal, droits de redistribution. Ces points vont à l'essai final. En mesurer un de plus est un chantier d'`ameliorations.md`.

## Quand aucune porte ne couvre un défaut

Dans l'ordre : contrôle dans `audit_stage.py` avec son test sur le mini-mod ; scénario headless ; `verify_*.gd` ou vue de capture ; ligne de la liste visuelle. La porte doit échouer sur le défaut avant le correctif et passer sur les circuits livrés.

## Machine

- Une compilation et un Godot à la fois. Processus Godot étranger : ne jamais le fermer.
- Godot toujours avec un dossier utilisateur isolé (les scripts le font) ; jamais de lancement qui pilote le volant réel.
- `RACINGGAME_GODOT` peut désigner l'exécutable graphique : utiliser la console (R60).
- Pas de mesure de performance en plein écran. `gpu_ms` des captures est indicatif : au-delà de 1,3 fois celui de Sebring mesuré dans la même session, le signaler.
- Compte rendu : chiffres clés et chemins, jamais un journal recopié.
