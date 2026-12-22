# Chantier « IA de course, plan 3 : bagarre et règles » — index

Orchestrateur : Haiku, thinking low

Objectif : les IA dépassent, défendent, roulent côte à côte, respectent les drapeaux et prennent un départ propre ([contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 144-ia-course

## Règles communes

- Branche `feature/ia-rythme-reel`, avec les plans 142 et 143. Sans `Tactics`, sortie identique au bit près.
- Aucune allocation dans le pas ; déterminisme par graine.

## Critère de sortie et essai en jeu

- Scénarios R1 à R8 du contrat, banc sans `AVERT` avec 31 IA.
- **Essai en jeu** : course de 16 IA à Sebring en Porsche Cup, niveau 80 : dépassements propres, pas de carambolage au départ, le retardataire cède.

## Contrats figés

- [contrat-course.md](contrat-course.md)

## Acquis

- Prompt 01 : code écrit, branché et compilé, **jamais exécuté** (tests compris) ; à valider avant de le passer à `Fait`.
- À vérifier en premier : R1 (le plafond de suivi peut empêcher de doubler sur une ligne droite courte), R2 (place à la corde), R6 (trois de front au premier virage).

## Prompts

- [Prompt 01 — Code du pilote de course](prompt-01.md) — À faire
- [Prompt 02 — Mesure, seuils et réglage](prompt-02.md) — À faire — dépend de 01 — essai en jeu
