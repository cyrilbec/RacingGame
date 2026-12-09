# Prompt 06 — MLTP et tour optimal avec couvertures

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-depart.md](contrat-depart.md).

- Objectif : l'identification MLTP et la recherche du tour optimal partent pneus dans la fenêtre (`TireStartConditions.Optimal(specs, 20f)`), comme le suppose le solveur (grip constant à chaud).
- Fichiers de départ :
  - `src/RacingGame.Physics.Headless/MltpIdentificationRuns.cs` : `Warm` (~105-157) part de `CalibrationScenarios.Create(specs)` ; y passer les couvertures (ajouter un paramètre `TireStartConditions?` à `CalibrationScenarios.Create` si besoin, défaut null). Garder la boucle en huit (elle stabilise les pressions) ; `Warmup.ReachedOptimal` doit être vrai.
  - `src/RacingGame.AI/OptimalLapSearch.cs` (~16-17, ~128, ~321) : `Options.Run` reçoit `TireStart = TireStartConditions.Optimal(specs, 20f)` ; `WarmupLaps` reste 1.
  - `src/RacingGame.Physics.Headless/OptimalLapScenarios.cs` et `MltpExportScenarios.cs` : seulement si un appel construit lui-même ses options de tour.
- `MltpExportScenarios` : ajouter l'exigence `warmup.ReachedOptimal` (nouvelle, voulue par le plan). Ne modifier aucun autre seuil (`ggvWarm` compris) ; un seuil qui ne tient plus = `Bloqué (échec : …)` avec les valeurs.
- Scénarios d'itération : `RG_ONLY=mltp|tour optimal|IA`. Fin de prompt : headless complet, sans aucun échec.
- Critère de sortie : suite headless complète verte ; durée de `Warm` avant et après dans le compte rendu.
