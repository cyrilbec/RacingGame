# Contrat : feu stop des adversaires

Lu par le prompt 14.

- `VehicleStepResult` (`src/RacingGame.Physics/Contracts/IVehicleStepSource.cs`) : `public bool BrakeLightOn { get; init; }` après `WetTarmac`, ajouté à `SameAs` ; `VehicleSimulator.ReadStepResult` (`VehicleSimulator.Readout.cs` l.53-66) : `BrakeLightOn = _inputs.Brake > 0.06f` (même expression que l.107) ; `VehicleStepResult.From(in VehicleFrame)` : `BrakeLightOn = frame.Presentation.BrakeLightOn is true`.
- `OpponentState` (`src/RacingGame.Session/OpponentState.cs`) : `public bool BrakeLightOn { get; init; }` après `WetTarmac`, ajouté à `SameAs` ; rempli par `From(in VehicleStepResult)` (`result.BrakeLightOn`) et `From(in VehicleFrame)` (`frame.Presentation.BrakeLightOn is true`).
- Lecture seule : aucun calcul du solveur ne change, empreintes identiques au bit.
