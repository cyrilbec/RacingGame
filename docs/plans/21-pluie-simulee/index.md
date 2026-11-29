# Chantier « pluie-simulee » — index

Orchestrateur : Haiku, thinking low

Objectif : gouttes persistantes sur le pare-brise (lagrangien, 2 048 à 4 096 gouttes) et film eulérien, physique pure en C# (`WindscreenDrops`, sans Godot), rendu par carte de hauteur ; remplace le rendu analytique. Surcoût GPU ≤ 1 ms, CPU ≤ 1,5 ms par image.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 21-pluie-simulee

## Règles communes

- Tests d'abord : les scénarios `pare-brise simulé : …` d'un concept non encore fait échouent par construction ; chaque prompt nomme ceux qui doivent passer, tout autre échec bloque. Scénarios et seuils intouchables.
- `WindscreenWater` : API et scénarios existants conservés, ancien constructeur identique au bit près ; tout le nouveau modèle reste pur (`Physics/Presentation`), 0 allocation dans `Step`.
- Validation : `RG_ONLY` puis headless complet à chaque prompt ; exception : le prompt 05 lance aussi le seul script `verify_rain_render.gd`, et la validation complète avec Godot est faite au prompt 12 (le 13 ne valide pas).

## Contrats figés

- [contrat-api.md](contrat-api.md) : repère vitre, types, API de `WindscreenDrops`, ordre du pas, scénarios et `budget`.
- [contrat-impacts.md](contrat-impacts.md) : Marshall-Palmer, vitesse terminale, flux, Weber et éclatement.
- [contrat-forces.md](contrat-forces.md) : adhérence, gravité, traînée et carte d'écoulement, inertie, vibrations, intégration.
- [contrat-coalescence.md](contrat-coalescence.md) : fusion, grille de hachage, plafond.
- [contrat-film.md](contrat-film.md) : film eulérien, spray, séchage, perlage, sillages.
- [contrat-balai.md](contrat-balai.md) : bourrelet, transport centrifuge, dépôt, stries.
- [contrat-rendu.md](contrat-rendu.md) : shaders, `SubViewport`, envois, vérification GPU.

## Acquis

- Prompt 01 : `TexW` = 2048 (`TexH` = clamp(round(TexW·H/W), 64, 2048), 1203 sur la Porsche), `Capacity` = 4096 ; shaders `WindscreenDrops` et `WindscreenGlass` écrits et compilés ; outil `tools/measure_windscreen_gpu.gd`.
- Prompt 01 : (a) 3,452 ms, (b) 3,439 ms, (c) retenu 3,476 ms (surcoût 0,023 ms, SubViewport 0,016 ms), très en dessous du budget de 0,8 ms.
- Prompt 02 : squelette `WindscreenGlass`, `WindscreenDrops`, `WindscreenFilm`, `WindscreenAirflow`, `WindscreenDropPhysics` compilable (Capacity 4096) et branché dans `WindscreenWater.Drops` ; fonctions pures en `NotImplementedException`, étapes du pas vides.
- Prompt 02 : 6 scénarios `pare-brise simulé` dans `WindscreenDropScenarios.cs` ; `budget` vert (0,107 ms par appel, 0 octet alloué). Les 5 autres échouent jusqu'aux prompts 03, 04, 06, 07 et 08.
- Prompt 02 : `Add` fixe `ContactRadius = 0` ; le prompt 03 doit le brancher sur `ContactRadiusMeters`.

## Prompts

- [Prompt 01 — Mesure du budget GPU](prompt-01.md) — Fait
- [Prompt 02 — Tests des gouttes (squelette et scénarios)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Impacts de pluie et éclatement](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Adhérence, gravité et glissement](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Branchement du rendu simulé](prompt-05.md) — À faire — dépend de 01, 04 — essai en jeu
- [Prompt 06 — Traînée et carte d'écoulement](prompt-06.md) — À faire — dépend de 04 — essai en jeu
- [Prompt 07 — Inertie et vibrations](prompt-07.md) — À faire — dépend de 06 — essai en jeu
- [Prompt 08 — Coalescence](prompt-08.md) — À faire — dépend de 07 — essai en jeu
- [Prompt 09 — Tests du film et du balai](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Film et sillages](prompt-10.md) — À faire — dépend de 09 — essai en jeu
- [Prompt 11 — Balai : bourrelet, dépôt, film résiduel](prompt-11.md) — À faire — dépend de 10 — essai en jeu
- [Prompt 12 — Revue](prompt-12.md) — À faire — dépend de 11
- [Prompt 13 — Finalisation](prompt-13.md) — À faire — dépend de 12
