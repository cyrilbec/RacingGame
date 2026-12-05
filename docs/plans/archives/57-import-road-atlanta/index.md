# Chantier « import-road_atlanta » — index

Orchestrateur : Haiku, thinking low

Objectif : circuit `road_atlanta` jouable et validé sans l'utilisateur, prêt pour un seul essai en jeu avant fusion.

## Prompt de lancement (à coller dans une nouvelle session)

> /import-circuit --reprendre road_atlanta

## Règles communes

- Mod (lecture seule) : `C:\Projets\RacingGame-ressources\ac_tracks\jr_road_atlanta_2022` ; layout : au choix de l'inventaire ; identifiant : `road_atlanta`.
- Aucune question à l'utilisateur ; décisions écrites dans le compte rendu. Itérer avec `-NoStore`, ne rien ranger.
- Validation : exception à `AGENTS.md` ; ni suite headless complète ni `verify-quick`, portes du contrat et `RG_ONLY` ciblés.

## Contrats figés

- [contrat-regles.md](contrat-regles.md) : commandes, interdits et forme du compte rendu.

## Acquis

- Prompt 01 : recette `road_atlanta` (« Michelin Raceway Road Atlanta », layout `full`, 2 fichiers de commissaires exclus, 5 clés de surface à confirmer par C04 et V3) ; axe 4053 m en boucle ; clés `T` et `TURN` ajoutées à la main (complément à R10).
- Prompt 02 : contact vert sans retouche de recette (V1 13/13, V2, V3 3/3 : GT3 R 93,4 s, AMG 92,4 s, Cup 96,5 s) ; boucle de 4086 m (ui 4088 m), sens horaire conforme, dénivelé 39 m ; 5 clés de surface confirmées ; pas de followSlope (p99 5 deg).
- Prompt 03 : import complet code 0 (cuisson 14,6 s), package commité (GLB et textures ignorés), listes headless à 5 entrées ; V2 à V6 PASS ; V1 échoue sur C12 seul (materials_look.json, prompts 04-05) ; R36 : herbe `RATL_MAINGRASS` et `RATL_GRASS_DAMAGE` classée road, à juger en V7 ; échec `json` stage:daytona préexistant (R67).
- Prompt 04 : V1 à V7 PASS, gpu 7,0 ms (x1,19 Sebring) ; défaut nouveau pour `retours.md` : panneau `grass_ad_boards` passé au shader d'herbe, corrigé (noms `board|banner|sponsor` exclus) ; R36 sans effet sur `RATL_MAINGRASS`, `RATL_GRASS_DAMAGE` à juger ; R40 comparable à Sebring, à l'essai final.
- Prompt 04, restants visuels : route brillante et herbe pâle à contre-jour (depart, tour01/05/06) ; brins d'herbe sur le vibreur au départ ; vibreur tacheté de gris (tour07) ; dalle claire `RATL_CONC_PITS` (tour12).
- Prompt 05 : 1676 arbres 3D (`weldCards`, `treeline` gardé, `TREESHADOWS` masqués), V1 à V8 PASS, gpu 7,3 ms ; défaut nouveau pour `retours.md` : décalques d'ombre des cartes (alpha ≤ 10/255) rendus en pointillés noirs ; `RG_ONLY` « architecture » : échec « taille des fichiers » (fichiers non touchés, non rejoué sur la base).
- Prompt 05, restants visuels : halos alpha-hash dans le ciel, sol pâle sous la forêt (haut1, haut3), 13 arbres proches au pied surélevé de 1 à 3,2 m, conifères rendus en `slender_oak`.
- Prompt 06 : recette 1 refusée (V1 à V8 PASS ; visuel « non » L2, L4, L9, L10, correctif 09) ; échecs `json` stage:daytona et « taille des fichiers » préexistants ; captures non isolées du vrai dossier de réglages (défaut pour `retours.md`).
- Prompt 09 : L2 corrigé (4054 → 0 touffe), L4 corrigé dans le client (case d'atlas d'imposteur), L9 dalle mouillée (clé `road`), L10 `snapToGroundM` 0,5 (9 → 0 arbre) ; V1 à V8 PASS ; L2 et L4 changent aussi le rendu des circuits livrés (données inchangées).
- Prompt 09, défauts pour `retours.md` : herbe sous vibreur, rectangles d'imposteurs, béton sec, cartes au-dessus du sol, captures non isolées (corrigé dans `capture-track-render.ps1` seul ; reste `capture-car-render.ps1` et `bake-far-height.ps1`), captures en plein fondu d'arbres.
- Prompt 06 : recette 2 refusée (L4 : buissons `alfie_bushes` en aplats gris, 12,0 % contre 0,0 %) ; arbitre : dernier correctif 10 (clé `matte`), sinon parqué.
- Prompt 10 : L4 buissons `alfie_bushes` **parqué** (gris clair 28,5 → 8,1 % à spéculaire nul, critère 1 % non atteint, aucun code changé) ; à l'essai final ; défaut pour `retours.md` : critère visuel chiffré sans script de mesure conservé.
- Prompt 06 : recette 3 acceptée (V1 à V8 PASS repris sans rejeu, code et données inchangés) ; à l'essai final : buissons parqués (tour03, tour06), dalle `RATL_CONC_PITS` (tour12), voie des stands (depart) ; reconstruire le client avant l'essai.
- Prompt 07 : retours R41-R45, R55-R57, R68-R71 ; `register_stage.py <id>` (C14) et réglages isolés dans `bake-far-height.ps1` et `capture-car-render.ps1` ; section Road Atlanta du README des circuits à compléter au prompt 08.

## Prompts

- [Prompt 01 — Inventaire et recette](prompt-01.md) — Fait
- [Prompt 02 — Contact et roulage](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Import complet et listes](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Habillage visuel](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Arbres 3D](prompt-05.md) — Fait — dépend de 04
- [Prompt 09 — Correctif de recette 1](prompt-09.md) — Fait — dépend de 05
- [Prompt 10 — Dernier correctif de recette (L4, buissons)](prompt-10.md) — Fait — dépend de 09
- [Prompt 06 — Recette indépendante](prompt-06.md) — Fait — dépend de 10
- [Prompt 07 — Capitalisation](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 07 — essai en jeu
