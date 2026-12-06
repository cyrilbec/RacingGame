# Chantier « imola-finition » — index

Orchestrateur : Haiku, thinking low

Objectif : porter Imola 2024 (`imola_2024`, modèle Sketchfab sans fichiers de finition) à la qualité graphique maximale (pneus, murs, glissières, vibreurs à dents, sols, chaussée, tribunes, public, paddock, végétation), au moins 60 images/s en Haut, fichiers lourds rangés au magasin pour pouvoir supprimer le worktree.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 66-imola-finition

## Règles communes

- Lancement après la fusion des plans 65 et 67 (prompt 01). Vague 1 : ses 11 sous-agents (prompts 16 → 17 → 18 en chaîne, lancés dans le même message : 17 attend 16, 18 attend 17) dans un seul message ; dépendance en échec après escalade : la signaler, lancer le prompt 12 sur le reste.
- Modèle « layout » : un élément absent du GLB (bâtiments, arbres, ouvrages) est constaté et dit, jamais inventé dans le GLB ; l'habillage passe par la bibliothèque (prompts 11 et 13) et trois essences d'Émilie-Romagne créées aux prompts 16 à 18 (`plane_tree`, `lombardy_poplar`, `italian_cypress`, citées par 08 et 13).
- Aucun essai ni avis demandé avant la fin ; aucune prise d'écran ouverte pour juger le rendu.
- Validation : chaque prompt lance les contrôles de sa ligne « Contrôles » avant le commit ; jamais de suite headless complète ni de `verify-quick.ps1`, même au dernier prompt (consigne utilisateur). Godot et `dotnet` : un seul processus à la fois.
- GLB modifié seulement par `build-trackside.ps1`, jamais `-Store` depuis le worktree (sauf prompt 15, dépôt principal) ; les autres circuits ne changent pas. Client Godot seul. Compte rendu de 5 lignes ; aucune fusion vers `main` avant l'essai en jeu final ; rangement des fichiers de `content/` avant de supprimer le worktree (prompt 15).

## Contrats figés

- [contrat-parallele.md](contrat-parallele.md) : worktree unique, propriétaires de fichiers, fragments, commits.
- [contrat-outils.md](contrat-outils.md) : outils hérités, inventaire, repères du circuit, règles de placement.
- [contrat-flore.md](contrat-flore.md) : flore d'Imola, essences manquantes, intégration à `check_flore.py` et `remap_species.py` (plan 67).
- [contrat-budget.md](contrat-budget.md) : préparation Godot, échecs connus, captures, budget GPU, vues.

## Acquis

- Prompt 01 : liaison chaîne = lot par nom `lots/imola_2024.json` (aucune recette), à créer au prompt 05 ; outils `check_flore.py --stage|--root`, `remap_species.py --stage --config` (clé `remap`, graine 67).
- Prompt 01 : le modèle a tribunes, bâtiments, ponts, véhicules et cartes d'arbres (`trees_new2.001/.003`, `it_pines.001`, à remapper au prompt 08), sans public ; essences à créer = les 3 des prompts 16 à 18.
- Prompt 01 : route = `artifacts/road-uv/imola_2024/road_frames.json` (2478 repères, 4940,4 m, anti-horaire) ; échecs préexistants trackside : `test_undergrowth_rural` (Daytona, Rural) et `test_config`.
- Prompt 04 : fragment `walls` (`match` murs béton, `posters` brd/imola_paint, `look.exposure` 0.95 à fusionner au prompt 12 avec les autres `look`) ; `tyrewall.001`, `tower_wall.001` et `numbers.001` exclus.
- Prompt 09 : fragment `p09.materials_look.json` (familles crepi, vitrage, tôle, véhicule, toile, métal) ; laissés : piste, enseignes, tribunes, ponts, grillages, personnages ; `verify_stage_materials.gd` reporté au prompt 12 ; classements Mobile_Shops (tôle) et metals.003 (métal) à confirmer à l'œil.
- Prompt 06 : fragment `p06.materials_look.json` (herbe style 2, tint 0,3, `sand.001` en sable) ; `green.001` (bandes de 2,9 m) classé `road` faute de clé `grass.names` : code à poser au prompt 07 (`fragments/p06.demande.md`), puis `"names": "^green[.]001$"` dans le fragment ; réglages à valider au prompt 12.
- Prompt 07 : `content/stages/imola_2024/ribbons.json` (127 réparations, 80 taches, patch/stain) via `dressing/imola_2024_patches.json` ; `roadLook` en fragment (asphalte, sans multicouche) ; joints des stands non lancés, `verify_ribbons.gd` et décision au prompt 12.
- Prompt 07 (suite, commit 5f5a2dc9) : clé `grass.names` codée dans `StageMaterials.Grass.cs`, fragment p06 `^green[.]001$` ; build OK, non exercée en jeu (à vérifier au prompt 12).
- Prompt 02 : Imola n'a pas de pneus (`tyrewall.001` est une bâche, `tyres_add2.001` un décalque) ; aucune famille `tyres` ; essai sur image41 : 0,9 % des triangles visés (80 % demandés), écart p95 0,000 m ; 43 composantes en rubans conservées.
- Prompt 08 : 16 602 arbres (plane_tree 14 959, scrub 686, slender_oak 636, lombardy_poplar 170, italian_cypress 151), pins parasols remplacés par plane_tree ; forêt dense conservée (718 arbres à moins de 1 m), à surveiller au budget GPU ; échec préexistant `test_species_foot_and_radius` (remap washingtonia→sabal de sebring.json, plan 67), non corrigé.
- Prompt 05 : lot `lots/imola_2024.json` en place ; `kerbs.json` = 48 bandes, 3278,5 m, stations 0-4940, scénario `dents : imola` vert (12/12) ; `curbs.001` et `curb_green.001` sont sans dents peintes (teethV null), `groove.001` est une trace de gomme non retenue ; à vérifier à l'œil : bandes vertes et bande hors piste à ~26 m côté stands.
- Prompt 18 : `italian_cypress` (rang 19, 5 variantes) ; hauteur 17,4 à 21,4 m, rayon de couronne 1,51 à 1,88 m (v0, v1, v4 dépassent de 1 à 2 % la tolérance de +15 %) ; triangles ~5 959 / 1 460 / 360 ; 7 photos, sans gros plan d'écorce ni base.
- Prompt 17 : `lombardy_poplar` (5 variantes, rang après `plane_tree`) ; hauteur 24,5 à 28,6 m, rayon de couronne 2,4 à 3,2 m (moyenne 2,8 m, cible 2,5 m : trois variantes au-delà des ±15 %, à resserrer si besoin) ; 4 photos (pas d'écorce ni de charpente, erreur 429) ; variantes distinctes par hauteur et rayon, pas par triangles.
- Prompt 15 : documentation Imola (`content/stages/README.md`, `content/vegetation/README.md`, `tools/content/trackside/README.md`) ; `test_config` (Rural et Daytona) corrigé en commit séparé, les attendus suivent les données ; RG_ONLY 55 OK, unittest trackside 88 OK, check_docs et check_plans sans erreur ; verify-quick et suite complète non lancés (consigne du plan).
- Prompt 14 : Haut hors de la cible 60 i/s sur les 18 vues (17,9 à 38,9 ms ; paddock 17,9 ms, Tamburello 38,9 ms) ; coûts : arbres ~17,7 ms, ombres du soleil ~16,9 ms, SSIL 8,7 ms, compositeur 8,7 ms ; revue sans défaut, sauf le repli `IMAGE<n>` de `place_objects.py` (non corrigé) ; vues `gpu: true` dans `tools/godot/capture_track_views.json`.
- Prompt 12 : `trackside.json` 3 479 instances (2 578 clôtures, 901 glissières) et 35 811 triangles retirés ; `objects.armcoRails: false` ; vibreurs +2,87 M de triangles (à surveiller au budget, prompt 14) ; `place_undergrowth.py` +3 885 plantes ; `vegetation.json` produit ; verify Imola et RG_ONLY `dents|json|frontière|architecture` verts ; import Godot planté une fois (-1073741819), relancé ; `verify-vegetation.ps1` lancé sur Imola seulement.
- Prompt 10 : fragment `p10.materials_look.json` : 7 ouvrages (stations 51,7 à 4468,6, 2,5 à 8,5 m de long, 3,4 à 4,8 m de haut) en `underpasses` sans sonde ni `lights` ; casters limités à `track_bridges` et consorts, `gstand.001` exclu (ouvrages 2177,8, 3047,8 et 4468,6 sans ombre double face) ; à concaténer au prompt 12, essai en jeu des ombres.
- Prompt 13 : clés `rural` d'Imola (`under`, `pines`, `ring`, `ringTerrain`, `blockedGround`, `maxBushes` 1200, `maxRing` 2500) ; `variants` du registre `species.json` (défaut 3). Essai sur copie avec registre de substitution (500 arbres synthétiques) ; le vrai `vegetation.json` reste à produire au prompt 12 (`place_undergrowth.py --stage content/stages/imola_2024`). Les prompts 16 à 18 doivent écrire `"variants": 5` (fait pour 16).
- Prompt 11 : `dressing/imola_2024.json` donne 3039 instances dont 2705 personnages (2457 en tribunes, plafond 180 par zone, à fixer au prompt 14) ; relevé des rangs fait par un script de scratchpad non versionné ; postes de commissaires 10 sur 28 demandés.
- Prompt 16 : `plane_tree` (5 variantes, LOD0 ≈ 14 960 triangles, hauteur 27,5 m, couronne 11 m) entré en dernier au registre, après hickory ; 8 photos CC BY-SA dans `RacingGame-ressources/references/arbres/plane_tree/` ; pas de photo hivernale (composante signalée).
- Prompt 03 : famille `fence` (`galvanized.001` 25 092 triangles retirés, `fences.001`), écart p95 0,025 m ; `grail.002` écarté d'`armco` (écart p95 global 0,191 m > 0,15 m) ; demande `armcoRails:false` dans `p03.demande.md` pour le prompt 02 ; famille `grillage` avec `fullDetail`.

## Prompts

- [Prompt 01 — Base, worktree, inventaire et liaison de la chaîne](prompt-01.md) — Fait
- [Prompt 02 — Murs de pneus instanciés](prompt-02.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 03 — Poteaux, clôtures et glissières](prompt-03.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 04 — Murs béton et affiches](prompt-04.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 05 — Vibreurs à dents](prompt-05.md) — Fait — dépend de 01 — vague 1, parallélisable — essai en jeu
- [Prompt 06 — Herbe, sable et sols](prompt-06.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 07 — Chaussée et voie des stands](prompt-07.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 08 — Arbres, buissons et lisières du modèle](prompt-08.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 09 — Bâtiments, véhicules et mobilier de bord](prompt-09.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 10 — Passerelles et ouvrages](prompt-10.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 11 — Tribunes, public, paddock et bord de piste](prompt-11.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 16 — Essence platane (plane_tree)](prompt-16.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 17 — Essence peuplier d'Italie (lombardy_poplar)](prompt-17.md) — Fait — dépend de 16 — vague 1, chaîne 16 → 17 → 18
- [Prompt 18 — Essence cyprès d'Italie (italian_cypress)](prompt-18.md) — Fait — dépend de 17 — vague 1, chaîne 16 → 17 → 18
- [Prompt 13 — Lisières, sous-bois et horizon](prompt-13.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 12 — Intégration de la vague 1](prompt-12.md) — Fait — dépend de 02, 03, 04, 05, 06, 07, 08, 09, 10, 11, 13, 18
- [Prompt 14 — Preuves, performance et revue](prompt-14.md) — Fait — dépend de 12
- [Prompt 15 — Finalisation, essai en jeu et rangement](prompt-15.md) — Fait — dépend de 14 — essai en jeu
