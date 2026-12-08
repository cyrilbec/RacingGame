# Prompt 09 — Affinage local et preuve d'optimum

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilote-ff.md](contrat-pilote-ff.md), [contrat-trajectoire.md](contrat-trajectoire.md), [contrat-preuve.md](contrat-preuve.md).

- Objectif : `LocalRefinement` branché à la fin de `--ai-optimal-refine` ; `localOptimality` renseigné ; `OptimalLapSearch.Run` en `OptimalLapMethod.Trajectory` rend un résultat à partir d'un `.optimal.json` (rejoue, ne recalcule pas).
- Fichiers de départ : `src/RacingGame.AI/IterativeLearning.cs`, `src/RacingGame.AI/OptimalLapSearch.cs` (`Run` ~143), `src/RacingGame.Physics.Headless/TourOptimalScenarios.cs` (perturbations du scénario « optimum local » : même code que l'affinage, à partager).
- Régénérer les deux couples de référence ; rapporter balayages, gain total de l'affinage et durée.
- Ne pas modifier les seuils des scénarios du prompt 06.
- Scénarios d'itération : `RG_ONLY=tour optimal|chrono optimal`.
- Critère de sortie : tous les scénarios « tour optimal » verts sur les deux couples ; durée par couple dans le budget du contrat (sinon réduire le nombre de balayages et le noter).
