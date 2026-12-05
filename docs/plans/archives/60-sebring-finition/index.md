# Chantier « sebring-finition » — index

Orchestrateur : Haiku, thinking low

Objectif : terminer Sebring en qualité graphique maximale (bord de piste, béton, sols, bâtiments, paddock, public, paysage, lumière), dents et joints sentis au volant, au moins 60 images/s en Haut.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 60-sebring-finition

## Règles communes

- Client Godot seul. Toute nouveauté est pilotée par un fichier ou une clé du circuit : les autres circuits ne changent ni à l'image ni en physique.
- Validation : `AGENTS.md` s'applique (consigne utilisateur du 2026-12-05 : tests réactivés). Contrôles ciblés nommés à chaque prompt ; suite headless complète et `verify-quick.ps1` au dernier prompt.
- Un prompt à la fois (une instance de build, de Godot, de Blender). GLB modifié seulement par `build-trackside.ps1`, jamais `-Store` depuis le worktree.
- Ressources générées ou CC0 (`SOURCES.md`) ; photos de référence hors git, jamais en texture.
- Aucune fusion vers `main` avant l'essai en jeu final de l'utilisateur.

## Contrats figés

- [contrat-budget.md](contrat-budget.md) : worktree, captures, budget GPU, vues.
- [contrat-lot.md](contrat-lot.md) : fichier de lot et chaîne du GLB.
- [contrat-bord.md](contrat-bord.md) : piles de pneus, habillage, bibliothèque.
- [contrat-dalles.md](contrat-dalles.md) : joints béton, formules, valeurs, API, relevé.
- [contrat-rubans.md](contrat-rubans.md) : `ribbons.json` et son rendu.
- [contrat-materiaux.md](contrat-materiaux.md) : clés d'aspect par circuit.
- [contrat-hotel.md](contrat-hotel.md) : hôtel de l'épingle, objet et remplacement.

## Acquis

- Prompt 01 : références Sebring rangées hors git (`C:\Projets\RacingGame-ressources\references\sebring\`) : dalles 8, vibreurs 6, paddock-camping 9, pont-stands 8, murs-pneus-grillages 5 (débit Commons limité, 429).
- Prompt 02 : gpu_ms de référence (Haut, 3440×1440, seconde mesure) : lot-pneus 20,24 et tour06 17,24 au-dessus de 16,7 ms ; hôtel 15,45, autres vues 9,96 à 15,41 (`tools/godot/capture_track_views.json`, 18 vues).
- Prompt 02 : la vue `hotel` (station 1900) ne montre pas l'hôtel après 2 essais : à recadrer au prompt 28/29.
- Prompt 03 : gpu_ms inchangé (Haut, 3440×1440) : lot-pneus 20,2, tour06 17,2, tour05 15,4, hôtel 15,4 ; distances d'ombre (325 → 120 m) et LOD de végétation sans effet mesurable. Cible 15 ms hors d'atteinte avec ces leviers.
- Prompt 03 : coût par poste (perf-ablation, 1920×1080, cockpit) : herbe +8,7 ms, ombres +9, nuages +4,4, brouillard volumétrique +3,7, glow +3,8, SSR +3,1, SSIL +2,7, SSAO +2,1. SSIL, SSR, brouillard, nuages, glow : réglages globaux, à arbitrer par l'utilisateur ou au prompt 25.
- Prompt 04 : vibreurs sur 0 à 5844 : 7 bandes, 317,9 m, 184,4 m² ; lot GLB à 867 656 572 o ; coude max 2,6° ; p95 0,13 mm ; gpu_ms ≤ 11 ms en Haut (sf-p04). Bande de 4 cm écartée (`MIN_HALF_WIDTH` 0,10 m).
- Prompt 04 : `RG_ONLY="dents :|json"` : « dents » passent ; `json` échoue sur `stage:daytona`, déclaré préexistant par l'agent (non vérifié). Essais en jeu restants : scintillement des dents et passage physique sur les 7 bandes.
- Prompt 05 : piles en 1049 colonnes (6042 pneus de pile, 189 nœuds MultiMesh) ; LOD0 0–25 m, LOD1 25–60 m, colonne au-delà ; gpu_ms lot-pneus 20,02 (référence 20,24), tour06 17,15. `verify_trackside.gd` PASS.
- Prompt 05 : `RG_ONLY=frontière|architecture` : frontière PASS ; architecture FAIL sur la taille de `VehicleSimulator.Tires.cs` (544 l.) et `VehiclePackageDefinition.cs` (501 l.), déclaré préexistant par l'agent (non vérifié). Essai en jeu restant : transition à 60 m en roulant.
- Prompt 06 : lot `objects` 56 489 instances (pneus 45 388, glissières 8 660, poteaux 1 258 + 1 183) ; 1,4 M triangles retirés ; GLB déterministe ; gpu_ms lot-pneus 19,65, tour06 16,99. `verify_trackside.gd` et `verify_vegetation.gd` passent.
- Prompt 06 à arbitrer : glissières de tour06 désormais gris clair uniforme (teinte `armco_rail` au plancher 0,25) ; accepter, ou un asset `armco_rail` à bandes. Essais en jeu restants : continuité sur tout le tour, teinte des glissières.
- Prompt 07 : famille `grillage` active dès Haut (3 matériaux, 10 surfaces) ; gpu_ms tour06 17,15, lot-pneus 19,76, sans hausse mesurable. `verify_stage_materials.gd` PASS. Essais en jeu restants : scintillement de la maille, ombres ajourées au soleil bas, barreaux METALBARS.
- Prompt 08 : `SlabJointField` (9 valeurs du contrat, 0 octet alloué sur 10 000 requêtes), chargé si `slabs.json` existe ; rien branché au solveur. `RG_ONLY` dalles, dents et frontière passent.
- Prompt 08 : `json` échoue sur `stage:daytona`, préexistant (vérifié par `git stash` par l'agent). Aucun essai en jeu restant.
- Prompt 09 : relevé de Sebring, 625 joints sur 4 matériaux (`slabs.json`, 625 rubans `joint`) ; pas ≤ 0,99 m ; saut médian 0,48 mm, marches non portées par le maillage. Alignement texture 0,37 cm. `test_build_slabs.py` 3/3 et `RG_ONLY="dalles :"` 4/4 passent.
- Prompt 10 : joints dans le solveur (`SolverRevision` 8 → 9) ; raie 7,00 Hz, amplitude 4,6 % de la charge, cap 0,66° ; coût du pas +1 µs ; banc `--bench` 10 contrôles PASS. `RG_ONLY="dalles :|dents :|pneu|dévers|empreinte|Replay :"` vert.
- Prompt 10 à vérifier : `host : gamehost` (verrou LinkEndpoint.cs) apparu avec le filtre « empreinte », non vérifié par `git stash` ; `architecture` taille des fichiers échoue (préexistant). Essai en jeu restant : sensation des joints au volant sur Sebring, coût du pas avec ~625 joints.
- Prompt 11 : 788 rubans (joints 625, patchs 73, taches 90), écart au sol 0,7 mm ; gpu_ms tour06 17,38 (réf. 17,2), lot-pneus 20,11. `verify_ribbons.gd` et `verify_wet_track.gd` PASS. `architecture` échoue sur la taille de fichiers (préexistant).
- Prompt 11 à regarder : réparations trop visibles (aplats sombres jusqu'à 7 m, réglable dans `build_patches.py`) ; scintillement des joints en roulant. Essais en jeu restants : sec et mouillé en mouvement.
- Prompt 12 : 32 traces `skid` pour 14 virages (820 rubans au total), déterministes ; `verify_ribbons.gd` et `verify_wet_track.gd` PASS. gpu_ms : tour06 17,4, lot-pneus 20,2, tour05 15,9 ; autres sous 16,7. Essai en jeu restant : traces crédibles en roulant avant les virages 432, 1008 et 1942.
- Prompt 13 : bande de terre et herbe de bord (`VergeField`, globaux `rg_verge`), brins à 5 par touffe ; `verify_stage_materials.gd` PASS. gpu_ms tour06 17,87 (réf. 17,4, +0,47), tour05 16,27, lot-pneus 20,4, hôtel 16,1 ; mesure partielle après le dernier réglage. Essais en jeu restants : bande de terre en roulant, scintillement des brins, transition herbe/terre, mouillé.
- Prompt 14 : familles `tole`, `toile`, `crepi`, `vitrage` dès Haut (`familiesMinQuality` Haut) ; `verify_stage_materials.gd` PASS. gpu_ms lot-pneus 20,68 ; tour06 10,4 et tour05 10,7 mesurés ce coup-ci, contre 17,4 et 16,3 au prompt 13 : écart non expliqué, à refaire sur le même état avant de valoriser ces chiffres. Écart au plan : textures des nouvelles familles procédurales, pas de CC0. Essais en jeu restants : tôle ondulée, trame de toile, reflets des vitres.
- Prompt 15 : dessous du pont traité (`SEBRING_BRIDGE_GRATEBLUE` passée en `beton`) ; coulures `streaks` sur murs et stands ; `verify_stage_materials.gd` PASS. gpu_ms à refaire : la dernière passe est faussée par une charge machine (tour02 à tour12 de 22 à 33 ms) ; le coup propre donne tour06 17,98, lot-pneus 20,6. Défauts restants : traces de contact non faites, tôle encore plate, coulures peu visibles sur `depart`. Essais en jeu : dessous du pont et coulures, sec et mouillé.
- Prompt 28 : `hotel_t7` généré (35 251 / 4 875 / 513 triangles, 6 matériaux, emprise 61,2 × 106,6 m, hauteur 15 m) ; `test_hotel_t7.py` et `test_place_objects.py` OK. Écarts : `build.py --preview` plante (préexistant, `tyre_stack` hors planche), 18 PNG de `hotel_t7` sans `.import` à importer au prompt 29 ; toits en pyramide qui se chevauchent un peu.
- Prompt 29 : `hotel_t7` posé (5 558 triangles retirés, relevé exact), 9 palmiers, dallage d'entrée ; gpu_ms `hotel` 16,40 (≤ 16,7) ; `verify_trackside.gd` et `verify-vegetation.ps1` PASS sur les 4 circuits. Réserve : à 150 m, les arcades de l'original sont perdues. Essais en jeu restants : hôtel en approche de l'épingle, transitions 150 et 400 m, dallage et palmiers, vitres sous la pluie.
- Prompt 29 à voir : `architecture` échoue sur la taille de fichiers (préexistant).
- Prompt 16 validé par l'utilisateur (hôtel au-dessus de 16,7 ms accepté pour l'instant ; essai en jeu à suivre) : captures `sf-mi` et `sf-mi-mouille` produites (3440×1440, Haut). gpu_ms sec : tour12 11,87, paddock 11,38, public 11,44, hôtel 16,61 ; mouillé : tour11 15,69, hôtel 17,33 (au-dessus de 16,7). Avis de l'utilisateur attendu sur les captures et essai en jeu (992 GT3 R, Sebring : vibreurs, béton, hôtel, pneus, herbe, pluie).
- Prompt 21 : `saw_palmetto` (1,56–1,72 m, 5 718 triangles LOD0) et `scrub` (2,18–2,37 m, 4 957 triangles) ajoutés à `species.json` ; `verify-vegetation.ps1` PASS sur les 4 circuits. Écart : buisson à 2,2 m, au-dessus de la cible 1,6–2 m, non vérifié faute de photo de buisson.
- Prompt 22 : `slash_pine` (fût nu 17 m, 24–27 m de haut ; LOD0 8 957 triangles, budget 9 000) ; `verify-vegetation.ps1` PASS, lancé avant l'import Godot et non relancé après. Aucune spéciale ne le référence encore : à intégrer au plan 23.
- Prompt 17 : famille `vehicule` (83 surfaces, albédo ×2,2, rugosité 0,38) ; `verify_stage_materials.gd` PASS. gpu_ms une passe : tour01 10,11, tour02 13,64, tour05 15,65, paddock 11,01. Essais en jeu restants : véhicules de près ; si trop clair ou brillant, régler Strength 2,2 et rugosité 0,38.
- Prompt 18 : 12 objets d'ambiance générés par `ambiance.py` (tente, auvent, chaise, table, barbecue, mât à drapeau, poste de commissaire, tour d'éclairage, écran, panneaux de freinage 300/200/100), tous dans les budgets de triangles ; `test_ambiance.py` OK, `verify_trackside.gd` PASS sur sebring. Drapeau animé par `TracksideFlag.cs`, shader non compilé ni vu en rendu. Objets non encore posés sur le circuit. gpu_ms non mesuré (consigne utilisateur). Essais en jeu restants : ondulation du drapeau, lisibilité des panneaux et de l'écran (prompts 19/20).
- Prompt 19 : `place_dressing.py` écrit `dressing.json` (394 instances : tentes 81, auvents 27, chaises 143, tables 41, barbecues 32, drapeaux 30, panneaux 10, postes 17, mâts 10, écrans 3), chargé par `TracksideField` ; `verify_trackside.gd` PASS, minimum 16,55 m de l'axe. Placement déterministe ; `test_place_dressing.py` 7/7. Essais en jeu restants : camps (infield droit), lisibilité des panneaux et des écrans, terrasse de l'hôtel. Écart : 10 panneaux sur 15, 17 postes sur 28, écrans sans zones de public (prompt 20). gpu_ms non mesuré (consigne utilisateur).
- Prompt 20 : 8 personnages `person_*` (≈ 400 triangles en LOD0, balancement par shader `TracksideSway`), 540 instances dans `dressing.json` : foule au-delà de 40 m, 24 commissaires aux postes à 20–30 m (à confirmer ou retirer), 41 spectateurs sur les balcons de l'hôtel, 5 convives ; `test_place_dressing.py` 7/7, `verify_trackside.gd` PASS (57 424 instances). Porte qualité à 5/20/60 m non jugée à l'image (consigne sans capture). Essais en jeu restants : crédibilité à 20 m, balancement et compilation du shader, balcons, vues `public` et `paddock`. gpu_ms non mesuré (consigne utilisateur).
- Prompt 23 : `place_undergrowth.py` ajoute 3 498 arbres (sous-bois, lisière, anneau lointain) ; clé `grass.tint` Sebring 0,3. gpu_ms au-dessus de 0,5 ms (tour05 17,5, tour06 18,6, hôtel 17,8) à 2,2 fois la densité livrée, non remesuré à la densité livrée : dépassement accepté par l'utilisateur. Essais en jeu restants : sous-bois, anneau, teintes vues d'avion.
- Prompt 24 : clé `look` de `materials_look.json` (StageLook.cs) : exposition 1,3 → 0,95, SSAO 1,2 et ombres de contact simulées par réglages SSAO (Godot 4 n'a pas d'ombres de contact natives). Pixels à 255 sur `ciel` 7,59 % → 4,46 %, `beton-ligne` 1,31 % → 0,29 % (3440×1440, sec). `verify_wet_track.gd` PASS ; gpu_ms non mesuré (consigne utilisateur). Essais en jeu restants : exposition 0,95 à l'œil, ombres sous véhicules et pneus.
- Prompt 25 : sans mesure gpu_ms ni capture (consigne utilisateur). Tests Python de `tools/content/trackside/` 9/9 ; `RG_ONLY` : `dents`, `dalles`, `frontière` PASS ; `json` (préexistant, aussi sur main) et `architecture` (tailles de fichiers, préexistant) échouent. Tableau : GLB sebring 4 518 357 triangles, 814 maillages ; dressing 934 instances, végétation 6 606 arbres, trackside 56 490. `verify-quick` complet lancé en arrière-plan, verdict non reçu : marqué Fait par décision de l'utilisateur, à relancer avant le prompt 27.
- Prompt 26 : revue du diff (prompts 24 et 25 seulement, le reste est déjà dans main) : aucun défaut corrigé. Remarques non traitées : `JsonDocument` non libéré (coût unique), `SsrMaxSteps = 192` en Ultra codé en dur pour tout circuit portant `look`, clé `look` absente de `Track/README.md`. Contrôles non lancés (aucun code modifié).
- Prompt 01 : sujets pauvres : hôtel du virage 7 (0 photo libre, à fournir par l'utilisateur), tribunes-public 2, végétation 1, murs-pneus-grillages 5 ; observations à confirmer sur photo.

## Prompts

- [Prompt 01 — Photos de référence de Sebring](prompt-01.md) — Fait
- [Prompt 02 — Vues et mesure de référence](prompt-02.md) — Fait
- [Prompt 03 — Gains de performance avant ajouts](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Vibreurs à dents sur tout le tour](prompt-04.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 05 — Niveau lointain par pile de pneus](prompt-05.md) — Fait — dépend de 02
- [Prompt 06 — Pneus, glissières et poteaux sur tout le circuit](prompt-06.md) — Fait — dépend de 04, 05 — essai en jeu
- [Prompt 07 — Grillages et câbles](prompt-07.md) — Fait — dépend de 02
- [Prompt 08 — Champ des joints de dalles](prompt-08.md) — Fait
- [Prompt 09 — Relevé des joints de Sebring](prompt-09.md) — Fait — dépend de 04, 08
- [Prompt 10 — Joints dans le solveur](prompt-10.md) — Fait — dépend de 09 — essai en jeu
- [Prompt 11 — Aspect du béton et rubans](prompt-11.md) — Fait — dépend de 01, 09
- [Prompt 12 — Gomme déposée et traces de freinage](prompt-12.md) — Fait — dépend de 11
- [Prompt 13 — Sols de bord de piste et herbe](prompt-13.md) — Fait — dépend de 01, 04
- [Prompt 14 — Familles de matériaux dès Haut](prompt-14.md) — Fait — dépend de 07
- [Prompt 15 — Pont, stands et murs](prompt-15.md) — Fait — dépend de 01, 14
- [Prompt 28 — Hôtel de l'épingle : relevé et modèle](prompt-28.md) — Fait — dépend de 01
- [Prompt 29 — Hôtel de l'épingle : pose et abords](prompt-29.md) — Fait — dépend de 06, 14, 28 — essai en jeu
- [Prompt 16 — Point visuel de mi-plan](prompt-16.md) — Fait — dépend de 03, 06, 10, 12, 13, 15, 29 — essai en jeu
- [Prompt 17 — Véhicules du paddock](prompt-17.md) — Fait — dépend de 16
- [Prompt 18 — Bibliothèque d'ambiance](prompt-18.md) — Fait — dépend de 16
- [Prompt 19 — Placement : camping, postes et panneaux](prompt-19.md) — Fait — dépend de 18
- [Prompt 20 — Public et commissaires](prompt-20.md) — Fait — dépend de 19 — essai en jeu
- [Prompt 21 — Palmier nain et buissons](prompt-21.md) — Fait — dépend de 01
- [Prompt 22 — Pin des marais](prompt-22.md) — Fait — dépend de 01
- [Prompt 23 — Paysage : sous-bois et horizon](prompt-23.md) — Fait — dépend de 16, 21, 22
- [Prompt 24 — Lumière et ombres de contact](prompt-24.md) — Fait — dépend de 17, 20, 23
- [Prompt 25 — Preuves et performance](prompt-25.md) — Fait — dépend de 24
- [Prompt 26 — Revue](prompt-26.md) — Fait — dépend de 25
- [Prompt 27 — Finalisation et essai en jeu](prompt-27.md) — À faire — dépend de 26 — essai en jeu
