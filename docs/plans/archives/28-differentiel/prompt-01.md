# Prompt 01 — Scénarios de l'autobloquant

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rampes.md](contrat-rampes.md).

- **Objectif et périmètre** : écrire les trois scénarios de la section « Scénarios » du contrat, avec leurs valeurs attendues. Le code de production n'est pas touché.
  - Les scénarios échouent tant que les prompts 02 et 03 ne sont pas faits ; c'est attendu.
  - Pour compiler, ils utilisent les noms du contrat. Si un nom manque, ajouter des déclarations minimales qui lèvent `NotImplementedException` : `RampLimitedSlipSpecs.Create`, `RampLimitedSlip`, champ `RampLsd` d'`ActiveDiffConfig`.
- **Fichiers de départ** :
  - modèles de scénario de véhicule sur plat : `src/RacingGame.Physics.Headless/DynamicsScenarios.cs` et `AeroScenarios.cs` ~l.140-151 (construction d'un `VehicleSimulator` à partir d'un manifeste) ;
  - `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json` : différentiel arrière ~l.296-301, copié et modifié en mémoire ;
  - enregistrement dans `src/RacingGame.Physics.Headless/Program.cs`.
- **Scénarios d'itération** : `RG_ONLY=autobloquant à rampes` (échecs attendus) ; fin de prompt : headless complet, où seuls ces trois scénarios échouent.
- **Critère de sortie** : scénarios écrits, compilés, en échec pour la seule raison « non implémenté ».
