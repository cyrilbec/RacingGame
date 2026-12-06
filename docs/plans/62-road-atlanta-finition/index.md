# Chantier « road-atlanta-finition » — index

Orchestrateur : Haiku, thinking low

Objectif : porter Road Atlanta à la qualité graphique maximale (pneus, murs, grillages, sols, chaussée, forêt, horizon, public, bâtiments, ponts), vibreurs sentis au volant, au moins 60 images/s en Haut.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 62-road-atlanta-finition

## Règles communes

- Lancement après la fusion du plan 61 (prompt 01). Vague 1 : ses 11 sous-agents dans un seul message ; dépendance en échec après escalade : la signaler, lancer le prompt 12 sur le reste.
- Aucun essai ni avis demandé avant la fin ; aucune prise d'écran ouverte pour juger le rendu.
- Validation : chaque prompt lance les contrôles de sa ligne « Contrôles » avant le commit ; jamais de suite headless complète ni de `verify-quick.ps1`, même au dernier prompt (consigne utilisateur). Godot et `dotnet` : un seul processus à la fois.
- GLB modifié seulement par `build-trackside.ps1`, jamais `-Store` depuis le worktree ; mod en lecture seule ; les autres circuits ne changent pas. Client Godot seul.
- Compte rendu de 5 lignes ; aucune fusion vers `main` avant l'essai en jeu final de l'utilisateur.

## Contrats figés

- [contrat-parallele.md](contrat-parallele.md) : worktree unique, propriétaires de fichiers, fragments, commits.
- [contrat-outils.md](contrat-outils.md) : outils hérités, inventaire, repères des virages, règles de placement.
- [contrat-budget.md](contrat-budget.md) : préparation Godot, échecs connus, captures, budget GPU, vues.

## Acquis

- Prompt 01 : base main 6fb10895 (archive 61 présente) ; inventaire 76 matériaux, 70 images, 2,87 M triangles ; road_frames road_atlanta 2049 repères.
- Prompt 01 : stations médianes des virages T1 486, T2 799, T3 848, T5 1537, T6 2016, T7 2181, T10 3548, T12 3839 ; T4, T8, T9, T11 absents du GLB.
- Prompt 01 : noms du contrat vérifiés et corrigés ; défauts 61 touchant les outils (mouchetis, palmiers sombres) notés pour le prompt 14.
- Prompt 04 : fragment p04.materials_look.json (`walls` albedoMax 0.46, jointSpacing 3.0, top 1.1 ; `posters`) ; `RATL_bridge_conc` à retirer des murs au prompt 12.
- Prompt 06 : herbe et terre en GrassGround/SoilGround ; pâleur due à grass_variation, verge_ground et au Fresnel rasant ; fragment p06.materials_look.json (grass, soil), à fusionner au prompt 12 ; code non compilé.
- Prompt 10 : trois ouvrages (Michelin, Motul, bosse) ; tunnel T10 sous la piste, sans sonde ; fragment p10.materials_look.json (familles beton, underpassCasters) à fusionner au prompt 12.
- Prompt 03 : grillages RATL_FENCE/FENCE2 en famille grillage (fullDetail) dans p03.materials_look.json ; armco, Wood_Fence et lot par nom écartés, demande à 02 (p03.demande.md).
- Prompt 13 : place_undergrowth lit la clé `rural` ; dressing/road_atlanta_horizon.json créé ; essai 3389 ajouts (plafond anneau atteint), génération réelle au prompt 12.
- Prompt 05 : vibreurs à dents sur RATL_KERB (16 bandes, 928 m, stations 86 à 3931) ; RATL_KERB2 exclu ; kerbs.json et recette trackside créés ; ligne stage:road_atlanta à recaler au prompt 12 ; dents au volant à valider en jeu.
- Prompt 02 : murs de pneus instanciés (clé `objects.tyreMaxCell` [0,30 ; 0,95], défaut inchangé) ; 28 093 instances `tyre`, 91,5 % des triangles retirés ; p02.lot.json à fusionner au prompt 12.
- Prompt 07 : 56 patches et 70 taches (ribbons.json, dressing/road_atlanta_patches.json) ; clé `roadLook` et fragment p07.materials_look.json à fusionner au prompt 12 ; README à documenter.
- Prompt 08 : 2803 buissons ajoutés (4479 arbres au total), 222 conifères en slash_pine ; pieds recalés sur les cartes de buissons ; alphaFloor 0,25 (repris de Long Beach, non mesuré) à fusionner au prompt 12.
- Prompt 11 : 1691 instances de public, camping, paddock, mobilier (1109 personnages) ; clé `groundWindow` par zone ; panneaux de freinage ajoutés ; fragment flagNodes (p11) à fusionner au prompt 12 ; aucun essai en jeu.
- Prompt 12 : vague 1 intégrée (b0729e7f) ; GLB des essences slash_pine, scrub, saw_palmetto générés et importés hors git ; verify-vegetation road_atlanta PASS (8369 arbres).
- Prompt 14 : gpu_ms Haut 6,9 à 20,2 ms selon la vue ; dépassements de 16,7 ms en tour04 (20,2) et tour09 (16,9) ; postes chers : ombres du soleil, FSR2, glow, herbe, arbres ; aucune réduction (mesure instable) ; revue sans défaut bloquant.
- Prompt 09 : fragment p09.materials_look.json (crepi 8, vehicule 3, vitrage 1, toile 1, metal 1) ; `support_objects` classé en toile (tentes), à trancher au prompt 12.

## Prompts

- [Prompt 01 — Base, worktree et inventaire](prompt-01.md) — Fait
- [Prompt 02 — Murs de pneus instanciés](prompt-02.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 03 — Clôtures, poteaux et glissières](prompt-03.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 04 — Murs béton et affiches](prompt-04.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 05 — Vibreurs à dents](prompt-05.md) — Fait — dépend de 01 — vague 1, parallélisable — essai en jeu
- [Prompt 06 — Herbe, gravier et terre](prompt-06.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 07 — Chaussée et voie des stands](prompt-07.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 08 — Buissons et conifères](prompt-08.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 09 — Bâtiments, véhicules et mobilier de bord](prompt-09.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 10 — Ponts et tunnel](prompt-10.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 11 — Public, camping et paddock](prompt-11.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 13 — Forêt, sous-bois et horizon](prompt-13.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 12 — Intégration de la vague 1](prompt-12.md) — Fait — dépend de 02, 03, 04, 05, 06, 07, 08, 09, 10, 11, 13
- [Prompt 14 — Preuves, performance et revue](prompt-14.md) — Fait — dépend de 12
- [Prompt 15 — Finalisation et essai en jeu](prompt-15.md) — À faire — dépend de 14 — essai en jeu
