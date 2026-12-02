# Contrat — pas léger

Lu par les prompts 02 et 03. Un prompt peut ajouter un membre, pas en renommer un.

## Solveur (`RacingGame.Physics.Contracts`, nouveau fichier `Contracts/IVehicleStepSource.cs`)

```csharp
/// Facultatif, comme IPhysicsTelemetrySource : un solveur externe peut ne pas l'implémenter.
public interface IVehicleStepSource
{
    /// Avance exactement comme IVehicleSimulation.Step, sans construire VehicleFrame.
    VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command);
    /// Pur : égal au bit près au VehicleFrame que Step aurait rendu au même pas.
    VehicleFrame ReadFrame();
}

public readonly record struct VehicleStepResult(
    VehicleState State, Vector4? WheelSpeedsRadPerSec, Vector4? WheelSteeringAnglesRad,
    Vector4? CompressionMeters, bool? BackfireActive,
    ForceFeedbackOutput? ForceFeedback, GearChangeTelemetry? GearChange)
{
    /// Repli pour un solveur sans IVehicleStepSource : copie champ à champ du frame.
    public static VehicleStepResult From(in VehicleFrame frame);
}
```

- Égalité exigée : pour un même pas, chaque champ de `Advance(...)` est égal au bit près au champ correspondant de `VehicleStepResult.From(Step(...))`, et `ReadFrame()` à `Step(...)`.
- `VehicleSimulator` (`VehicleSimulator.Contract.cs` ~l.52-66, `VehicleSimulator.Readout.cs` ~l.45-111) implémente l'interface. `Step` devient `Advance` interne puis `VehicleFrame.FromSnapshot(ReadSnapshot())`, sans changer d'ordre d'opérations. Les champs du résultat léger viennent des mêmes expressions que `ReadSnapshot` : position `_position - Vector3.Transform(_chassis.CenterOffset, _orientation)`, vitesse `VelocityAtOffset(...)`, `_powertrain.EngineRpm`, `_powertrain.Gearbox.EngagedGear`, `_wheelSteeringAngles`, `_suspensionCompression`, `_backfireSnapshotRemaining > 0f`, `_steeringOutput`, `_powertrain.Gearbox.Read(_inputs.RequestedGear)`. Factoriser ces expressions en méthodes privées appelées par les deux chemins (une seule source).
- `fingerprints/solver.json` et `SolverRevision.Current` restent inchangés.

## Session (`RacingGame.Session`)

- `PhysicsSession` détecte `solver as IVehicleStepSource` une fois, au constructeur et dans `AddOpponent`. Sans interface : `Step` puis `VehicleStepResult.From`.
- Par pas : observation, chrono, événements audio (rapport, retour de flamme), retour de force et contrôle de finitude lisent le `VehicleStepResult`. Ajouter `SimulationHealth.FirstNonFinite(in VehicleStepResult)` avec les mêmes contrôles et dans le même ordre.
- `ReadFrame()` du joueur seulement au sous-pas qui publie, au `Reset`, et pour `ImpactForce` quand un impact dépasse le seuil.
- Essuie-glaces : `wipers.Presentation()` appliquée au frame publié, pas à chaque pas.
- Adversaires : jamais de `ReadFrame()`. Ajouter `OpponentState.From(in VehicleStepResult)`, avec les mêmes champs et le même `?? Vector4.Zero`. `CollectOpponents` seulement au sous-pas qui publie.
- `PublishedStep` construite une seule fois par lot, `Opponents` et `OpponentCount` dans l'initialiseur, sans `with`. Les sous-pas non publiés n'en construisent pas. `Advance()` et `AdvanceBatch` gardent leur signature publique.
- Publications identiques au bit près à celles d'avant le plan, à toute fréquence et avec des adversaires.
