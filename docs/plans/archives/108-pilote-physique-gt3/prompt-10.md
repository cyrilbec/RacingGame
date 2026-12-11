# Prompt 10 — Brancher la physique pneu et direction dans le solveur

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md).

- Brancher `TangentDynamics` dans `ComputeTireForces` et `SteeringDynamics` dans `BuildSteeringOutput`, uniquement quand `_modelState` est non nul (mode nouveau). Le mode historique reste inchangé bit à bit : les 80 empreintes de `solver.json` et le rejeu au format 3 doivent passer sans modification.
- Points de départ : `VehicleSimulator.TireForces.cs`, `VehicleSimulator.Steering.cs`, `VehicleSimulator.SteeringCues.cs`, `Simulation/TangentDynamics.cs`, `Simulation/SteeringDynamics.cs`, `PhysiqueModeleScenarios.Tangent.cs` (T1–T10) et `PhysiqueModeleScenarios.cs` (T7, T8).
- Règles : une seule voie de calcul par mode (pas de duplication) ; aucune entrée de présentation dans le couple colonne ; le pas reste sans allocation. Une modification de la boucle de pas est soumise au banc temps réel (`AGENTS.md`, « Validation »).
- Validation : `RG_ONLY="physique : "` (scénarios T et les scénarios historiques de la boucle), en 400 Hz et 1 000 Hz au minimum ; banc temps réel à 1 000 Hz et 2 000 Hz, avec signalement de tout `AVERT` de cadence et confirmation au repos. Ne pas lancer la suite headless complète (elle ne tourne qu'en finalisation).
- Sortie : le mode nouveau calcule un effort de pneu et de direction par `TangentDynamics` et `SteeringDynamics` ; le mode historique est inchangé ; les scénarios T1–T10 et T7/T8 passent ; compte rendu avec les chiffres de cadence du banc.
