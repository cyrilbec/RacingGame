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

## Prompts

- [Prompt 01 — Inventaire et recette](prompt-01.md) — Fait
- [Prompt 02 — Contact et roulage](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Import complet et listes](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Habillage visuel](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Arbres 3D](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Recette indépendante](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Capitalisation](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 07 — essai en jeu
