# Chantier « Référence et décision de physique » — index

Orchestrateur : Haiku, thinking low

Objectif : Mesurer le solveur historique et figer la décision et les contrats techniques qui autorisent l’implémentation du nouveau modèle.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 107-reference-physique

## Règles communes

- Le premier prompt repose sur l’existant. La décision et les contrats suivent les mesures et la réponse au prompt de conception.
- Contrôles ciblés par RG_ONLY aux prompts intermédiaires, validation complète à la finalisation.

## Contrats figés

- [contrat-reference.md](contrat-reference.md) — Format du dossier d’étude et conditions de décision.

## Acquis

- Prompt 01 : référence mesurée dans docs/plans/etudes/migration-physique/reference.md (SHA 29482bcb, JIT) ; empreintes et scénarios historiques tous PASS, aucun AVERT.
- Prompt 01 : peloton de 31 adversaires sur circuit sous pluie à 2 000 Hz, 161 à 218 % du budget de lot au repos (52 à 59 % à plat) ; base de comparaison de la décision.
- Prompt 01 : observables physiques détaillées (Fz, Fx/Fy/Mz…), p50/p95 et mesure AOT à instrumenter ou à lancer.
- Prompt 02 : décision et contrats C1 à C6 figés dans docs/plans/etudes/migration-physique/ (decision.md, contrat-chargement.md, contrat-etat-cadence.md, contrat-vertical-aero.md, contrat-tangent-ffb.md, contrat-phenomenes.md, contrat-calibrage.md), joints aux prompts 108 et 109. Extension structurée retenue sans arbitrage explicite de l'utilisateur.
- Prompt 02 : bloc physicsModel (revision 1), PhysicsModelRevision.Current, PhysicsModelSignature (legacy ou m1|opp=550|…, refus au rejeu), empreintes du nouveau mode dans fingerprints/solver-m1.json ; SolverRevision reste 10.
- Prompt 02 : adversaires à 550 Hz, joueur à 1 000 Hz, thermique à 250 Hz, recette à Road Atlanta (stations 2 450 à 2 480 m).

## Prompts

- [Prompt 01 — Mesurer le solveur historique](prompt-01.md) — Fait
- [Prompt 02 — Figer la décision et les contrats](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Finaliser la référence](prompt-03.md) — À faire — dépend de 02
