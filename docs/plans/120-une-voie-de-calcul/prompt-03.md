# Prompt 03 — Retrait de `ITireForceModel`

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-voie-unique.md](contrat-voie-unique.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : le pneu n'a plus d'interface ; les appels deviennent les expressions statiques du contrat, sans changer un bit.
- Fichiers de départ : `src/RacingGame.Physics/Contracts/ITireForceModel.cs`, `src/RacingGame.Physics/BrushTireForceModel.cs`, `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` (`SimulationSetup`), `src/RacingGame.Physics/VehicleSimulator.Contract.cs`, `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (`_tireForceModel`), `src/RacingGame.Physics/VehicleSimulator.TireForces.cs` (`ComputeTireForces`), `src/RacingGame.Physics/VehicleSimulator.TangentForces.cs` (`StepTangent`), `BrushTireModel` (grep), et les scénarios de cause `ITireForceModel` de l'inventaire.
- Code : appliquer le tableau « Retrait de `ITireForceModel` » du contrat, à la lettre ; ajouter `BrushTireModel.LongitudinalSlope` et `BrushTireModel.LateralSlope`.
- Scénarios de cause `ITireForceModel` : un contrôle qui appelait `BrushTireForceModel.Instance` pour évaluer la brosse appelle `BrushTireModel` directement (même valeur attendue). Un contrôle qui ne testait que l'injection d'un modèle (`TireForceModelScenarios`, `CountingModel`, `NanModel` de `SimulationFaultScenarios`) est supprimé et listé dans le compte rendu, avec le contrôle qui couvre encore la même faute s'il existe.
- Ne pas modifier `fingerprints/solver-m1.json` ; ne pas lancer `--update-fingerprints`.
- Scénarios d'itération : `RG_ONLY` = fragments des lignes `ITireForceModel` de l'inventaire, puis `Empreinte du mode nouveau`. Dérive = `Bloqué (dérive d'empreinte : <voiture>)`.
- Critère de sortie : `git grep -n "ITireForceModel\|BrushTireForceModel\|TireForceModel ="` vide dans `src/` (hors `docs/plans/`) ; empreinte inchangée ; colonne « fait » de l'inventaire remplie pour ces lignes.
