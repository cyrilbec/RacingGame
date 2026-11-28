# Contrat — phase de roue

Lu par les prompts 01 et 03. Un prompt peut ajouter, pas renommer.

## Grandeurs

- `θ` : `VehicleSimulator._wheelSpinAngle[wheel]` (rad, dans [0, 2π), croît avec `ω` en roulement avant ; `UpdateWheelRotation`, `VehicleSimulator.cs`).
- Angle matière au contact : `φc = −θ (mod 2π)`. C'est déjà la convention de `TireFlatSpotState` (`spinTo = −_wheelSpinAngle` dans `VehicleSimulator.Tires.cs` et `.Suspension.cs`).
- Un point matière d'angle `φ` se trouve à `wrap(φ − φc)` du contact, compté **vers l'arrière** de la roue (matière déjà passée sous l'empreinte), dans ]−π, π].

## Publication

| Où | Champ | Règle |
|---|---|---|
| `VehicleRenderSnapshot` | `Vector4? WheelSpinAnglesRad` | `θ` AVG, AVD, ARG, ARD, écrit à chaque pas par `VehicleSimulator.Readout.cs`. `null` = solveur qui ne publie pas. |
| `VehiclePresentation` | `WheelSpinAnglesRad` (init) | copié depuis le snapshot (`IVehicleSimulation.cs`, comme `TireFlatSpotDepthMm`). |
| `VehiclePresentationInterpolator` | interpolation | voir ci-dessous ; jamais un `Vector4.Lerp` direct. |

## Interpolation (par roue)

`_previous` et `_current` sont les derniers pas vus à deux images de rendu : ils peuvent être séparés de plusieurs pas, et la roue tourner de plus de π entre eux (≈ 240 rad/s à 300 km/h, 16 ms d'image).

```
span = t_current − t_previous            (s, ≥ 0)
Δ    = wrap_π(θ_new − θ_old)
pred = 0.5 · (ω_old + ω_new) · span      (WheelSpeedsRadPerSec ; 0 s'il manque)
Δ   += 2π · round((pred − Δ) / 2π)
θ(t) = wrap_2π(θ_old + t · Δ)
```

Si l'un des deux échantillons est `null`, prendre le plus récent. `Interpolate` reçoit `span` en paramètre supplémentaire.

## Client

- `VehicleView` : si `WheelSpinAnglesRad` est présent, `Spin.Rotation.X = −θ` (même sens que l'intégration actuelle `SpinRadians −= ω·dt`). Sinon, l'intégration actuelle est gardée comme repli.
- Au repos (θ = 0), la matière `φ = 0` est au point bas du maillage, dans la pose de référence mesurée par `VehicleTireDeformation` (pas de rotation de `Spin`).
