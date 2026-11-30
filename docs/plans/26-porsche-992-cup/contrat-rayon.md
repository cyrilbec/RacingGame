# Contrat — rayon de roue par essieu

Lu par les prompts 02, 03, 06.

## Manifeste (facultatif, identique au bit en son absence)

| Clé | Sens | Défaut |
|---|---|---|
| `physics.wheelRadiusMeters` (existante) | rayon **arrière**, référence de l'essieu moteur (boîte, vitesse, IA, tableau de bord) | — |
| `physics.frontWheelRadiusMeters` (nouvelle, 0,1 à 1,5) | rayon avant | `wheelRadiusMeters` |
| `physics.tires.radiusMeters` (existante, validée mais non lue) | inchangée : doit valoir `wheelRadiusMeters` | — |
| `visual.importedFrontWheelRadiusMeters` (nouvelle, > 0) | rayon des roues avant dans la GLB | `importedWheelRadiusMeters` |

Schéma : `src/RacingGame.Client/vehicles/vehicle.schema.json` (`wheelRadiusMeters` ~l.417, `importedWheelRadiusMeters` ~l.34).

## Physique (prompt 02)

- `VehicleSpecs` (`Contracts/VehicleSpecs.cs` ~l.38) : `WheelRadiusMeters` inchangé (arrière) ; ajouter `FrontWheelRadiusMeters` (défaut = `WheelRadiusMeters`) et `float WheelRadius(bool front)`. Rempli par `VehicleConfigLoader` (~l.89, ~l.218).
- Sites **par roue** → `WheelRadius(front)` : contact et hauteur (`VehicleSimulator.Kinematics.cs` ~l.174-175, ~l.315 ; `VehicleSimulator.Tires.cs` ~l.82 et ~l.485 ; `VehicleSimulator.cs` ~l.73-74, ~l.296-317 ; `VehicleSimulator.Suspension.cs` ~l.115) ; géométrie (`DoubleWishboneGeometry.WheelRadiusMeters`, `DoubleWishboneGeometry.cs` ~l.28, une géométrie par essieu) ; pivot de direction avant (`VehicleSimulator.Steering.cs` ~l.52, rayon avant) ; `VehicleSpecs.cs` ~l.170 et ~l.229-230 (hauteur du CG et du sol : moyenne pondérée par la répartition statique si la formule mélange les essieux, sinon le rayon de l'essieu concerné).
- Sites **essieu moteur**, inchangés (`WheelRadiusMeters`) : `GearboxModel.cs` ~l.125, `AutomaticShiftPolicy.cs` ~l.18, `ConfiguredDriver.cs` ~l.38, `AiDriver.cs` ~l.240, `LapDriver.cs` ~l.277.
- Un site absent de ces deux listes : le classer et le signaler dans le compte rendu.

## Frontière et client (prompt 03)

- `SessionInfo` (`SessionInfo.cs` ~l.73, `SessionInfoBuilder.cs` ~l.57) : ajouter `FrontWheelRadiusMeters`.
- `FrameViewBuilder.cs` ~l.133-141 : vitesse angulaire de chaque roue = vitesse / rayon de son essieu (repli sans vitesse mesurée ; la vitesse mesurée du solveur est publiée telle quelle). `FrameInputs.FrontWheelRadiusMeters` (0 = rayon arrière).
- `hub.WheelRadiusMeters` (`SuspensionHubSnapshot`, schéma du HUD de suspension) : classé arrière, affichage de diagnostic seulement ; non modifié.
- Client, par roue avant : `VehicleView.Wheels.cs` ~l.65, ~l.105, ~l.115 (échelle de rotation = rayon physique avant / rayon importé avant) ; `VehicleView.cs` ~l.233, ~l.283, ~l.301 ; `VehicleTireEmissions.cs` ~l.27-58, ~l.109 ; `SuspensionHubView.cs`. Le client ne lit que `SessionInfo`/`FrameView` (règle de frontière, plan 22).

## Cas de référence (scénarios « rayon par essieu », prompt 02)

GT3 R chargée puis `frontWheelRadiusMeters` = `wheelRadiusMeters` − 0,03 (0,3175) :
1. Au repos (2 s, 1 000 Hz) : hauteur du centre de roue avant = celle sans écart − 0,030 m ± 0,002 ; arrière inchangée ± 0,001.
2. En roue libre en ligne droite à 30 m/s, 1 s après le lâcher : ω = v / (R − δ) à 1 % près pour chaque roue, avec R = 0,3175 (avant) ou 0,3475 (arrière) et δ l'affaissement du pneu lu en télémétrie (`TireDeflectionMeters`). Le solveur roule sur le rayon chargé : δ ≈ 11 mm à l'avant et 14 mm à l'arrière à 30 m/s, soit ω de 3,6 % à 4,3 % au-dessus de v / R.
3. Sans la clé : `FrontWheelRadiusMeters == WheelRadiusMeters`, et les empreintes de la GT3 R et de l'AMG sont inchangées (scénario « Empreinte du solveur », sans `--update-fingerprints`).
4. Frontière (scénario « rayon par essieu : frontière », prompt 03) : GT3 R avec rayon avant 0,3175, 1 s de roue libre à ≈ 20 m/s : `SessionInfo.Vehicle.Dynamics.FrontWheelRadiusMeters` = 0,3175 ; ω publié dans `FrameView` = v / (R − δ) à 1 % par essieu (même rayon chargé que le cas 2, δ lu en télémétrie, et non v / 0,3175 brut) ; repli sans vitesse mesurée : v / rayon de l'essieu.
