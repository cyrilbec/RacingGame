# Prompt 01 — Mesurer le solveur historique

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reference.md](contrat-reference.md).

- Mesurer la référence sans changer le solveur, ses seuils, ses empreintes ni les manifestes. Relever les mesures et la couverture dans le dossier du contrat. Exécuter les bancs au repos, séparément des contrôles déterministes.
- Points de départ : `src/RacingGame.Physics.Headless/Program.cs` (~390–403, ~600–622, ~744, ~775–823 et ~902–968), `SolverFingerprintScenarios.Fingerprint` (~166), `Bench/RealtimeBench.cs` (~25), `tools/headless-proof.ps1`, `tools/native/run-bench.ps1`.
- Ciblage : `RG_ONLY=cinématique intégrée|empreinte|adversaires : charge|adversaires parallèles|cadence|vibreur|aquaplanage`. Relever les libellés exacts et consigner les commandes qui sélectionnent effectivement des contrôles. Si une mesure manque au harnais, consigner le manque et sa preuve.
- Sortie : SHA et référence reproductible, tests historiques et écarts observés, coût à 1 000/2 000 Hz ou blocage de mesure explicite.
