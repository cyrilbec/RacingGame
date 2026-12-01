# Contrat — défaut de simulation

Lu par les prompts 06 et 07.

## Session (prompt 06)

- `public sealed class SimulationFaultException(long tick, string field) : Exception` dans `RacingGame.Session`. Message : « Simulation arrêtée au pas {tick} : {field} non fini ».
- `internal static class SimulationHealth { public static string? FirstNonFinite(in VehicleFrame frame); }` contrôle, dans cet ordre :
  - `State.PositionMeters`, `State.Orientation`, `State.LinearVelocityMps`, `State.AngularVelocityRadPerSec`, `State.EngineRpm` ;
  - `Presentation.WheelSpeedsRadPerSec`.
  - Il rend le nom du premier champ non fini, ou `null`. Lecture seule, 0 allocation.
- `PhysicsSession.AdvanceCore`, juste après `_vehicle = solver.Step(...)` (`PhysicsSession.cs:204`) : si `FirstNonFinite` n'est pas nul, lever `SimulationFaultException`.
  - Le `catch` de la boucle (`RealtimePhysicsLoop.cs:250-254`) l'enregistre déjà.
  - Empreintes inchangées.
- `RealtimePhysicsLoop.HasFailed` (bool, `Volatile`) : vrai dès que `_failure` a été écrit. `TakeFailure` ne le remet pas à faux.

## Hôte (prompt 06)

- `HostEventKind.SimulationFault`, ajouté en fin d'enum. `HostEvent.Text` porte le message, tronqué par `Utf8Text64`.
- `GameHost.Tick`, au premier `Tick` qui voit `HasFailed` : met l'événement en file une seule fois, puis appelle `ReportFailure` (comportement existant).
- `FrameView` reçoit un champ racine `public HealthView Health;`, avec `public struct HealthView { public byte Faulted; public long FaultTick; }`.
  - `CurrentVersion` passe à 3.
  - Écriture dans `FrameViewBuilder.Fill` ; procédure dans `src/RacingGame.Host/README.md`, « Ajouter un champ à FrameView ».
- `FaultTick` est le pas fautif. Il est lu par `SimulationFaultException.Tick` quand `TakeFailure` rend cette exception ; −1 pour une autre exception.

## Client (prompt 07)

- `RacingGameRoot` : sur l'événement `SimulationFault`, ou si `view.Health.Faulted != 0`, la HUD (`MinimalHud`) affiche un bandeau fixe : « Simulation arrêtée — retour au menu (Échap) » suivi du texte de l'événement.
- `VehicleSelectionMenu.cs` (~l.294 et ~l.326) :
  - les deux `catch` filtrés deviennent `catch (Exception exception)` ;
  - le message est `$"{exception.GetType().Name} : {exception.Message}"`, avec `GD.PushError` ;
  - `game.Free()` et le statut restent atteints ;
  - le bouton Démarrer est réactivé (`_startButton.Disabled = false`).
