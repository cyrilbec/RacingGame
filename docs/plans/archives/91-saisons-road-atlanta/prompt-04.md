# Prompt 04 — Scénarios saisons et climat

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-climat.md](contrat-climat.md), [contrat-phenologie.md](contrat-phenologie.md).

- Objectif : `src/RacingGame.Physics.Headless/ClimateScenarios.cs` (« ciel : climat ») et `SeasonScenarios.cs` (« ciel : saisons »), tous les cas des deux contrats, enregistrés comme les autres contrôles « ciel : » ; deux lignes dans le README headless. Signatures de `ClimateModel` et `SeasonModel` créées avec `throw new NotImplementedException()`.
- Scénarios d'itération : `RG_ONLY=ciel : climat|ciel : saisons` ; attendu : compilation verte, deux contrôles en échec.
- Critère de sortie : chaque ligne des tableaux de cas est une assertion.
