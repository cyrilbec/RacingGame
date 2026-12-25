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

- Prompt 01 : `RacecraftPlanner` branché dans `AiDriver` et `AiRoster`, scénarios R1 à R8 ; `unit,architecture` passés au 2026-12-23, hors deux échecs déjà présents sur `main`.
- Prompt 02 : réglage et seuils de R1 à R7 fusionnés (`ac0814b9`), mesurés avant la physique révision 22 et non relancés depuis. R5 : « aucun dépassement sous drapeau jaune » non tenu, sans seuil. Banc à 31 IA non vérifié.
- Prompt 02 (laissé « À faire » jusqu'au banc) : R1 à R8 passent (`6e5f1736`) : R1 1 contact → 0, R4 8/9 → 9/9 ; en R4 contacts 5 → 7 et pertes 3 → 4 (non jugés). Banc à 31 IA non lancé (machine chargée).
- Prompt 02 : rabattre aussi sur les bords immédiats « au plus tard » dégrade R4 (25 contacts) : ne pas reprendre. Piste pour C1 (plan 142) : `TacticalPlanner` semble retirer deux fois demi-largeur + marge aux limites du couloir.
- Prompt 02 (abandonné à la clôture) : C1 à C5 et R1 à R8 passent (13/13, 25 décembre 2026) ; seul le banc manque : banc au repos du 25 décembre 2026 (48/48, 0 octet) : cadence à 31 IA non tenue (`AVERT`), peloton `AiRoster` sec 764 pas/s en série et 940 à 2 travailleurs, pluie 635, pour 1 000 ; 99e centile du lot 1,5 ms (pipeline) et 2,6 ms (avec vue) pour 1 ms.

## Prompts

- [Prompt 01 — Code du pilote de course](prompt-01.md) — Fait
- [Prompt 02 — Mesure, seuils et réglage](prompt-02.md) — Abandonné — dépend de 01 — essai en jeu
