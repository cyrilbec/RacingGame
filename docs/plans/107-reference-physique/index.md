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

## Prompts

- [Prompt 01 — Mesurer le solveur historique](prompt-01.md) — Fait
- [Prompt 02 — Figer la décision et les contrats](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Finaliser la référence](prompt-03.md) — À faire — dépend de 02
