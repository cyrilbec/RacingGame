# Contrat — adversaires à la frontière client

Lu par les prompts 08 et 09.

## Hôte (prompt 08)

- **`HostOptions.Opponents`** : `IReadOnlyList<string>` d'identifiants de véhicules, vide par défaut, 31 au plus.
  - `GameHost.Create` charge leurs manifestes comme celui du joueur (`GameHost.cs` ~l.84-114).
  - Spawns par `GridSpawns.Behind` (contrat des adversaires).
- **`FrameView`** reçoit :
  - `public OpponentViews Opponents;` (`[InlineArray(31)]` de `OpponentView`) ;
  - `public byte OpponentCount;`.
  - `CurrentVersion` augmente de 1.
  - Procédure : `src/RacingGame.Host/README.md`, « Ajouter un champ à FrameView ».
- `public struct OpponentView { public EngineTransform Body; public OpponentWheels Wheels; }`.
  - `OpponentWheels` : `[InlineArray(4)]` de `OpponentWheel { float SpinRad; float SteerRad; float SuspensionMeters; }`.
  - Repère converti par `EngineCoordinates`, comme `Body`.
- **Interpolation** : un `VehiclePresentationInterpolator` par adversaire, ou une variante sur `OpponentState`, préallouée. Même retard que le joueur (≤ 5 ms). `SpinRad` est intégré par l'hôte à partir de `WheelSpeedsRadPerSec`.
- **`SessionInfo.Opponents`** : `IReadOnlyList<VehicleInfo>` (visuel, dimensions), dans l'ordre des indices.
- **Scénarios** :
  - `frontière : adversaires` : `GameHost` headless avec 3 adversaires ; `OpponentCount == 3` ; poses finies ; 0 octet par `Tick`.
  - « frontière : champs consommés » et « frontière : client factice » restent verts. `ProbeClient` lit `Opponents`.

## Client (prompt 09)

- `RacingGameRoot` lit `--opponents id1,id2,…` (ligne de commande Godot, après `--`) et remplit `HostOptions.Opponents`.
- **`OpponentVehicleView`** (nœud Godot, `src/RacingGame.Client/Vehicle/OpponentVehicleView.cs`) :
  - charge la scène du paquet par `VehiclePackageLoader` ;
  - applique `Body` et les 4 roues à chaque image ;
  - sans cockpit, tableau de bord, rétroviseurs, HUD ni extensions visuelles.
- Le client ne calcule rien : il applique la vue.
