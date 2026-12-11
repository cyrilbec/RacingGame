# Prompt 01 — Écrire les scénarios du pilote

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C1](../../etudes/migration-physique/contrat-chargement.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md), [C3](../../etudes/migration-physique/contrat-vertical-aero.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md), [C6](../../etudes/migration-physique/contrat-calibrage.md).

- Matérialiser les cas du contrat et les résultats figés par le plan 107. Ajouter des cas opt-in distincts des références historiques. Relever l’échec attendu des tests nouveaux sans désactiver les assertions du harnais.
- Points de départ : `src/RacingGame.Physics.Headless/Program.cs` (~390–403, ~600–622, ~744, ~902–968), `SolverFingerprintScenarios.Fingerprint` (~166), `ParallelismeScenarios`.
- Sortie : liste exacte des fichiers et libellés RG_ONLY dans les acquis, résultats analytiques indépendants, état des références historiques.
