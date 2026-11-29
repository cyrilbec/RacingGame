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

- Prompt 01 : `TexW` = 2048, `Capacity` = 4096 ; GPU 3,476 ms (surcoût 0,023 ms).
- Prompt 02 : squelette et scénarios ; budget vert (0,107 ms).
- Prompt 03 : impacts et éclatement ; graine à l'arrêt 0x2545F491 (décision utilisateur).
- Prompt 04 : adhérence, pente, friction ; budget 0,499 ms.
- Prompt 05 : rendu simulé branché, surcoût GPU 0,005 ms ; essai en jeu à faire.
- Prompt 06 : traînée et carte d'écoulement ; budget 0,889 ms ; essai en jeu à faire.
- Prompt 07 : inertie et vibrations ; budget 0,848 ms ; essai en jeu à faire.
- Prompt 08 : coalescence ; budget 1,07 ms ; écarts au contrat (grille adaptative) ; essai en jeu à faire.
- Prompt 09 : scénarios film et balai écrits (échecs attendus pour 10 et 11).
- Prompt 10 : film réécrit (contrat d'un bloc, trace 8 µm) ; budget 1,23 ms.
- Prompt 11 : balai en classes radiales, 8/8 verts, budget 0,99 ms ; deux écarts au contrat balai.

## Prompts

- [Prompt 01 — Mesure du budget GPU](prompt-01.md) — Fait
- [Prompt 02 — Tests des gouttes (squelette et scénarios)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Impacts de pluie et éclatement](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Adhérence, gravité et glissement](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Branchement du rendu simulé](prompt-05.md) — Fait — dépend de 01, 04 — essai en jeu
- [Prompt 06 — Traînée et carte d'écoulement](prompt-06.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 07 — Inertie et vibrations](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 08 — Coalescence](prompt-08.md) — Fait — dépend de 07 — essai en jeu
- [Prompt 09 — Tests du film et du balai](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Film et sillages](prompt-10.md) — Fait — dépend de 09 — essai en jeu
- [Prompt 11 — Balai : bourrelet, dépôt, film résiduel](prompt-11.md) — Fait — dépend de 10 — essai en jeu
- [Prompt 12 — Revue](prompt-12.md) — À faire — dépend de 11
- [Prompt 13 — Finalisation](prompt-13.md) — À faire — dépend de 12
