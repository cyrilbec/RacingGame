# Contrat — autobloquant à rampes

Lu par les prompts 01, 02, 03 et 05. Un prompt peut ajouter, pas renommer.

## Manifeste (`vehicle.schema.json`, `$defs.differential`, ~l.4304-4353)

- **Bloc facultatif `rampLsd`**, `additionalProperties: false`, tous ses champs requis :

  | Champ | Type | Bornes |
  |---|---|---|
  | `preloadNm` | nombre | ≥ 0 (écart de couple entre roues, ΔT) |
  | `powerRampDeg` | nombre | 10 à 89 |
  | `coastRampDeg` | nombre | 10 à 89 |
  | `frictionFaces` | entier | 1 à 20 |
  | `frictionCoefficient` | nombre | 0,01 à 0,3 |
  | `frictionRadiusMeters` | nombre | 0,01 à 0,2 |
  | `rampRadiusMeters` | nombre | 0,01 à 0,2 |

- **`rampLsd` sur `differentials.center`** : refus au chargement (`InvalidDataException`, chemin JSON dans le message).
- **`rampLsd` présent sur un essieu** : refus si le même différentiel donne `preloadNm`, `accelerationLockPercent`, `decelerationLockPercent` ou `axleSpeedDifferenceSensitivity`.

## Specs (`src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs`)

```csharp
public readonly record struct RampLimitedSlipSpecs(float PreloadNm, float PowerLockFraction, float CoastLockFraction)
{
    public static RampLimitedSlipSpecs Create(float preloadNm, float powerRampDeg, float coastRampDeg,
        int frictionFaces, float frictionCoefficient, float frictionRadiusMeters, float rampRadiusMeters);
}
// ActiveDiffConfig (l.88-94) : paramètre ajouté en dernier, RampLimitedSlipSpecs? RampLsd = null
```

- `Create` calcule en `double`, puis convertit en `float` : `L(θ) = min(1, μ·n·r_f / (r_r·tan(θ·π/180)))`.

## Pas (`VehicleSimulator.WheelDrive.cs`, `GetLeftWheelTorque` l.44-52)

- `driving` est inchangé (l.46).
- Si `diff.RampLsd is { } r` : `limit = 0,5·(r.PreloadNm + (driving ? r.PowerLockFraction : r.CoastLockFraction)·|axleTorque|)`.
- Sinon : l'expression existante (l.47-49), **inchangée caractère pour caractère**.
- Calcul pur, logé dans `internal static class RampLimitedSlip` (`src/RacingGame.Physics/Simulation/RampLimitedSlip.cs`). Aucun état, aucune allocation.

## Valeurs de référence (ε = 1e-5 relatif)

| μ | n | r_f | r_r | θ | L |
|---|---|---|---|---|---|
| 0,1 | 4 | 0,05 | 0,04 | 45° | 0,5 |
| 0,1 | 4 | 0,05 | 0,04 | 60° | 0,28867513 |
| 0,2 | 8 | 0,06 | 0,04 | 30° | 1 (plafond, brut 4,157) |

- Précharge 60 N·m, 1re ligne en traction et 2e ligne en frein, T = 1 000 N·m :
  - limite en traction : 280 ;
  - limite en frein : 174,337565 ;
  - à T = 0 : 30.

## Scénarios (prompt 01, `src/RacingGame.Physics.Headless/RampLsdScenarios.cs`)

- `autobloquant à rampes : formule` : le tableau ci-dessus, par `RampLimitedSlipSpecs.Create` et `RampLimitedSlip`.
- `autobloquant à rampes : manifeste` : chargement valide ; chacun des refus ci-dessus ; une borne violée ; `tools/validate_vehicle_schema.py` accepte un manifeste avec le bloc.
- `autobloquant à rampes : virage lent en traction` : copie du manifeste 992 GT3 R dont le différentiel arrière est remplacé par `rampLsd`, sur plat, rayon 30 m, 2e rapport, accélérateur 0,6.
  - `L = 0,8` donne `|ω_RL − ω_RR|` moyen inférieur d'au moins 30 % à `L = 0,1`.
  - Les deux voitures restent sur le cercle à ±5 m.
