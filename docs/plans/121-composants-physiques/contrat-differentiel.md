# Contrat — `DifferentialModel`

Lu par les prompts 04 et 08. Un prompt peut ajouter, pas renommer.

## API

`Components/Drivetrain/DifferentialModel.cs`, `internal static class`, constantes `const float` : `ClutchRampLockFraction = 0.3f`, `CenterLockFraction = 0.25f`, `ViscousTorqueFraction = 0.4f`, `CenterSpeedGain = 0.03f`, `CenterSpeedCorrectionMax = 0.2f`.

- `float AxleLeftTorque(in ActiveDiffConfig diff, bool driving, float axleTorque, float leftRightSpeed, float sideInertiaKgM2, float dt)` : `switch` sur `diff.Kind`. `DifferentialKind.Clutch` : comportement actuel (autobloquant à lames, ou rampe si `diff.RampLsd` est présent) ; le défaut du `switch` lève `UnreachableException`. Retour `0.5f * axleTorque - transfer`.
- `float CenterFrontTorque(in ActiveDiffConfig diff, float viscousNmPerRadPerSec, in CenterDriverInputs inputs, float totalTorque, float frontSpeed, float rearSpeed, float sideInertiaKgM2, float dt)` ; `CenterDriverInputs` = `readonly struct (float Throttle, float Brake, float SteeringWheelAngleRad, float SteeringRatio)`.
- `float LimitTransfer(float speedDifference, float torqueLimit, float sideInertia, float dt)` : `Math.Clamp(speedDifference * sideInertia / (2f * dt), -torqueLimit, torqueLimit)`, corps de l’ancienne méthode de transfert du différentiel central (supprimée).
- Inertie : l'appelant passe `_wheelInertiaKgM2` (essieu) et `_wheelInertiaKgM2 * 2f` (central), comme aujourd'hui.

## Configuration

- `DifferentialKind` (`Contracts/`, `enum : byte`) : `Clutch = 0` ; `Spool = 1` s'ajoute au prompt 08.
- `ActiveDiffConfig` reçoit `DifferentialKind Kind = DifferentialKind.Clutch` en dernier paramètre ; manifeste `differentials.<essieu>.kind` (minuscules, par nom d'énumération comme `Drivetrain`, défaut `clutch`), schéma `enum`, valeur inconnue refusée avec un message qui cite le champ. Le pont central ignore `kind`.
