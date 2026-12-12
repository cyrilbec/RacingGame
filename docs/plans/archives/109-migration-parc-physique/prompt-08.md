# Prompt 08 — Vérifier le déploiement en grille mixte

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C1](../../etudes/migration-physique/contrat-chargement.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md).

- Charger chaque véhicule avec chacune de ses montes et exercer les grilles mixtes représentatives du contrat de décision. Vérifier historique, nouveau mode, coexistence, rollback, empreintes, reset et politique de rejeu. Reconstruire les dérivés affectés et vérifier invalidation/lecture selon la décision. Se coordonner avec les usages des trajectoires optimales et caches IA.
- Points de départ : `Program.cs` (~925–933, ~966–968), `SolverFingerprintScenarios`, `TourOptimalScenarios`, `Session/Replay/ReplayHeader.cs`, `tools/headless-proof.ps1`, `tools/native/run-bench.ps1`.
- Garder intacts les seuils et scénarios du Prompt 01. Appliquer la politique de cadence du peloton fixée par la décision. Mesurer au repos et confirmer les AVERT. Sortie : résultats solo/31 adversaires, JIT/AOT, série/parallèle, 1 000/2 000 Hz, FFB et 0 allocation, avec version et machine.
