# Contrat — manifeste `visual.hoodCamera`

Lu par les prompts 02, 05, 06, 07.

## Bloc JSON (facultatif, dans `visual` de `vehicle.json`)

```json
"hoodCamera": {
  "pitchDownDegrees": 6,
  "fovDegrees": 72,
  "mount": { "pitchHz": 18, "rollHz": 22, "heaveHz": 30, "damping": 0.08, "armMeters": 0.12,
             "maxAngleDegrees": 2, "maxHeaveMeters": 0.02 }
}
```

| Champ | Rôle | Bornes | Défaut |
|---|---|---|---|
| `pitchDownDegrees` | Inclinaison vers le bas de la vue capot | [-10, 20] | 6 |
| `fovDegrees` | FOV vertical par défaut de la vue capot | [10, 100] | 72 |
| `mount.pitchHz` | Fréquence propre du support en tangage | [5, 100] | 18 |
| `mount.rollHz` | Fréquence propre en roulis | [5, 100] | 22 |
| `mount.heaveHz` | Fréquence propre verticale | [5, 100] | 30 |
| `mount.damping` | Taux d'amortissement des trois axes | [0,01, 1] | 0,08 |
| `mount.armMeters` | Longueur de bras équivalente (inertie / (masse × hauteur)) | [0,02, 0,5] | 0,12 |
| `mount.maxAngleDegrees` | Butée de tangage et de roulis | [0,1, 10] | 2 |
| `mount.maxHeaveMeters` | Butée verticale | [0,001, 0,1] | 0,02 |

Hors bornes ou non fini : `InvalidDataException` au chargement, message `visual.hoodCamera.<champ> must be within [a, b].`

- Bloc absent : comportement actuel (position heuristique, 6°, 72°, aucune vibration).
- `mount` absent : cadrage du bloc appliqué, aucune vibration, physique et caméra identiques au bit à aujourd'hui.

## Types C#

- `RacingGame.Physics.Presentation.HoodMountSettings` (fichier `src/RacingGame.Physics/Presentation/HoodMountDynamics.cs`) : `sealed record` à propriétés `init`, mêmes noms en PascalCase (`PitchHz`, `RollHz`, `HeaveHz`, `Damping`, `ArmMeters`, `MaxAngleDegrees`, `MaxHeaveMeters`), défauts du tableau.
- `RacingGame.Physics.Configuration.VehicleHoodCameraConfiguration` (dans `VehiclePackageDefinition.cs`, près de `VehicleVisualNodes` ~l.252) : `float PitchDownDegrees = 6`, `float FovDegrees = 72`, `HoodMountSettings? Mount`.
- `VehicleVisualInfo.HoodCamera` (même fichier) : `VehicleHoodCameraConfiguration?`, lu dans `VehiclePackageLoader.cs` (~l.29, à côté de `visual`).

## Marqueur du modèle

`HoodCamera` (`Marker3D`, enfant direct de la racine de `model.tscn`, comme `DriverEye`) : position de l'œil de la caméra capot. Son orientation est ignorée (l'inclinaison vient du manifeste). Absent : position heuristique actuelle.
