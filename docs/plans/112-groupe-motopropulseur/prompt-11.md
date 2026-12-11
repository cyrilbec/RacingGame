# Prompt 11 — Calibrer les GT3 R, AMG GT3 et Cup

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-calibrage-gmp.md](contrat-calibrage-gmp.md).

- Objectif : même procédure que pour l’IndyCar (prompt 10) pour `2024_porsche_992_gt3_r`, `mercedes_amg_gt3` et `porsche_992_gt3_cup` : blocs `friction` et `brakes.thermal`, rapports, pont, rendement, couple de frein ; contrôle de la courbe d’assistance (essai D1) livrée par le plan 108.
- Une voiture à la fois : bancs, puis contrôles, puis empreintes de cette voiture. `SPECIFICATIONS.md` à jour.
- Ne toucher ni aux pneus, ni à la suspension, ni à l’aéro.
- Scénarios d’itération : `RG_ONLY=calibrage|gt3|cup|empreinte`.
- Essai en jeu, GT3 R à Sebring : relais de dix tours à rythme de course ; relever la température des disques, la distance de freinage au virage 1 aux tours 1, 5 et 10, puis la récupération après un tour lent.
- Critère de sortie : trois voitures calibrées, essai consigné.
