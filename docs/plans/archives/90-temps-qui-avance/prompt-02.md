# Prompt 02 — Scénarios de l'horloge de séance

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-horloge-seance.md](contrat-horloge-seance.md).

- Objectif : `src/RacingGame.Physics.Headless/SessionClockScenarios.cs` (contrôle « ciel : horloge de séance »), tous les cas du contrat, enregistré dans `Program.cs` comme les autres contrôles « ciel : » ; une ligne dans le README headless. Signatures de `SessionClock` et `SkyStepper` créées avec `throw new NotImplementedException()`.
- Cas de rejeu : sur le modèle du scénario de rejeu de la météo (`WeatherReplayScenarios.cs`).
- Scénarios d'itération : `RG_ONLY=ciel : horloge de séance` ; attendu : compilation verte, contrôle en échec.
- Critère de sortie : chaque ligne du tableau est une assertion.
