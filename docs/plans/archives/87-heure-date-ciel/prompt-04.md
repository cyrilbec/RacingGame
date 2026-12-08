# Prompt 04 — Modèle d'éclairage du ciel

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-eclairage-ciel.md](contrat-eclairage-ciel.md).

- Objectif : implémenter `SkyLightModel.Compute` et `SkyLightModel.Reference` (`src/RacingGame.Frontend/Sky/SkyLightModel.cs`) en suivant les formules 1 à 7 du contrat, dans l'ordre.
- `smoothstep(a, b, x)` : `t = clamp((x−a)/(b−a), 0, 1)`, `t·t·(3 − 2t)`. Table du ciel : deux tableaux `static readonly double[]` (élévations, `log10(lux)`).
- `Reference` : calculée une fois (champ statique), égale à `(1, (1,1,1), 1, 0)` au flottant près.
- Ne pas modifier `SkyLightScenarios.cs` ni ses tolérances ; un cas faux = `Bloqué (échec : <cas>)`.
- Scénarios d'itération : `RG_ONLY=ciel : éclairage`.
- Critère de sortie : contrôle vert.
