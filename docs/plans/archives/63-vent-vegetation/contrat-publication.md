# Contrat — publication du vent aux clients

Champs ajoutés **en fin** de `WeatherView` ; `FrameView.CurrentVersion` 9 → 10 ; en-tête natif régénéré par `--write-native-header`.

| Champ | Type | Sens |
|---|---|---|
| `WindVelocity` | `Vector3` | vitesse avec rafales, m/s, axes moteur (`EngineCoordinates.Direction`, sans facteur d'unité) |
| `WindMeanMps` | `float` | vitesse moyenne `Um`, m/s |
| `WindScrollMeters` | `Vector3` | intégrale de `WindVelocity` depuis le début de l'essai, mètres, axes moteur ; sert au défilement des rafales |

- Publié même si `weather.windcar` est coupé. Sans `WindSettings` (replay ancien) ou en mode Calm : les trois champs nuls.
- En pause, `WindScrollMeters` ne bouge pas. Aucune allocation par image.
- Godot : direction horizontale `(x, z)` ; azimut 45° → `(0,707 ; -0,707)`, comme `CloudField.WindDirection`. Unreal : plan `(x, y)`, le client multiplie les mètres par 100.
- Nuages (Godot `CloudField`, Unreal `RacingCloudField`) : direction du vent publié, vitesse `max(3 ; 1,5·WindMeanMps)` ; sans vent, direction 45° gardée.
