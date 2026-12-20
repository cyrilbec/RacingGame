# Chantier « IndyCar 2026, grip et route » — index

Orchestrateur : Haiku, thinking low

Objectif : mesurer la précocité de l'allègement et la restitution du relief sur l'IndyCar, échantillonner la rugosité sur l'empreinte plutôt qu'au moyeu, puis juger en jeu face à rF2.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 135-indycar-grip-route

## Règles communes

- IndyCar Road, sec, alternés chauds, 20 L. Seule la chaîne contact, pneu, direction produit le signal : gains de composantes à 1, lissage à 0, aucun branchement sur le nom du véhicule.
- Option absente = chemin historique au bit près. Seuils fixés dans les contrats, jamais ajustés sur les résultats.
- Validation : palier du projet avec `-Only` à chaque prompt ; paliers entiers et banc à la finalisation ; banc aussi au prompt 02 (coût du pas, `AGENTS.md`).

## Contrats figés

- [contrat-mesures.md](contrat-mesures.md) : cas G1, R1, R2 et R3, grandeurs, tests `IndyGripRoute` et exigences.
- [contrat-relief.md](contrat-relief.md) : option `physicsModel.roadProfile`, moyenne sur l'empreinte, cas de référence.
- [contrat-essai.md](contrat-essai.md) : essai en jeu solo à Long Beach contre rF2.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Indicateur de saturation et scénarios de relief](prompt-01.md) — À faire
- [Prompt 02 — Rugosité échantillonnée sur l'empreinte](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Précocité de l'allègement (conditionnel)](prompt-03.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 04 — Chaîne de bout en bout et activation sur l'IndyCar](prompt-04.md) — À faire — dépend de 02, 03 — essai en jeu
- [Prompt 05 — Revue](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Finalisation](prompt-06.md) — À faire — dépend de 05 — essai en jeu
