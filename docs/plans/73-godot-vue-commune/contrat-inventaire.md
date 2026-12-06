# Contrat — inventaire des exceptions (mesuré au prompt 01)

Mesure du 6 décembre 2026 sur `feature/godot-vue-commune` (fusion de `c68-72/unreal-parite`, plan 71 en cours : prompts 05 à 10 non intégrés). Mesure par grep (lecture Godot : dernier segment dans `src/clients/RacingGame.Client.Godot/**/*.cs` ; Unreal : snake_case dans `Source/**/*.{h,cpp}` hors `Tests/` ; hôte : fichier de `src/RacingGame.Host/`). Lu par les prompts 02 à 08. Colonnes : `Chemin du champ | Table | Classe | Lu par | Lot`.

## Entrées de tables

| Chemin | Table | Classe | Lu par | Lot |
|---|---|---|---|---|
| View.Mirrors.YawDegrees, PitchDegrees, Custom | ReadElsewhere, ZeroAllowed | T (« transitoire ») | Unreal | 03 |
| Keychain.PositionMeters, VelocityMps, TwistRad | ReadElsewhere | T (« transitoire ») | Unreal | 04 |
| Keychain.Squash | ReadElsewhere, ZeroAllowed | T (« transitoire ») | Unreal | 04 |
| OpponentExtras.Spray, Front, Top, Wet, Dust | ReadElsewhere, ZeroAllowed | T (« transitoire ») | Unreal | 05 |
| Ground.SkidPointCount | ReadElsewhere | T (sans le mot) | Unreal (RacingHostSubsystem) | 06 |
| Wheels.Hub | ReadElsewhere | T (sans le mot) | Unreal (RacingCarPawn) | 07 (fonction nouvelle probable : `Bloqué (décision)` si Godot ne peut le lire sans en changer le rendu) |
| Weather.WindVelocity, WindMeanMps, WindScrollMeters | ReadElsewhere | exception périmée : Godot les lit (`WindField.Present`), Unreal aussi | les deux | 06 (retirer les 3 entrées) |
| Dashboard.AvailableMask | ReadElsewhere | à vérifier : lu par Godot (`VehicleDashboardLights`) et Unreal | les deux | 06 (retirer si Godot le lit) |
| Dashboard.Values | ReadElsewhere | idem | les deux | 06 (idem) |
| Replay.Active | ReadElsewhere | H (`Presentation/CameraDirector.cs`) | hôte, Unreal | permanent `[hôte]` |
| Camera.FreeDistanceMeters, FreeElevationDegrees, FreePivot, FreeFlying | ReadElsewhere | H (`InputRouter.cs`) pour la raison à vérifier ; Godot par `ChaseCamera` | Godot, script | permanent, inchangé |
| Version, AttemptId, Tick, SimulatedSeconds | ReadElsewhere | C | contrat | permanent `[contrat]` |
| Tyres.Emissions.RubberSmokeKg, SteamKg, SoilDustKg, SoilDebrisKg ; SprayCars.Wheels.BowKgPerS, JetKgPerS ; Tyres.PressureBar, BrakeDiscTemperatureC ; Stage.* ; Dynamics.Gear ; Tyres.Cells ; Weather.Hud* ; Weather.TireCompound | ReadElsewhere | H (publieurs `EffectsPublisher`, `DashboardPublisher`, `HudPublisher`) | hôte | permanent `[hôte]` |
| Weather.AirTemperatureC | ReadElsewhere | H (`WeatherFxPublisher`) | hôte | permanent `[hôte]` |
| Effects.Styles.GrainKg, Drag, Speed, Spread | ReadElsewhere, ZeroAllowed | O | aucun client | hors plan |
| Tyres.Emissions.WaterSprayKg, SprayPuffs.Car, Damage.* | ReadElsewhere | O | aucun client | hors plan |
| Marginal.* ; ZeroAllowed (autres) | Marginal, ZeroAllowed | M | Godot | permanent, inchangé |

Lots 06 et 07 : au plus 8 champs chacun. Une entrée H dont le fichier ne contient pas la feuille est reclassée au prompt 02.

## Lectures de Godot hors vue

| Fichier:ligne | Lecture | Classe | Lot |
|---|---|---|---|
| `RacingGameRoot.cs:486-491` (`ApplyCameraSettings`) | `host.Settings.Vehicle` : `MirrorLeft*`, `MirrorRight*`, `MirrorCenter*` | T | 03 |
| `Controls/ControlsHost.cs:98` | `Game!.Settings.Vehicle` (réglages de commandes, pas de vue) | hors plan (écriture de réglage utilisateur, pas une donnée publiée) | — |
| `Vehicle/VehicleKeychain.cs`, `VehicleView.Cockpit.cs`, `VehicleView.cs:147` | `KeychainPendulumDynamics` (pendule propre) | T | 04 |
| `RacingGameRoot.cs:353` | `host.Buffers.SkidPoints` (lecture de tampon, la vue publie `Ground.SkidPointCount`) | T | 06 |
| `Track/StageMaterials.*.cs`, `Track/SurfaceFamilies.cs` | `ReadLookObject`, `new Regex` sur `materials_look.json` | X | hors plan |

## Jetons

Jetons du scénario C (noms de membres lus hors vue) : `MirrorLeftCustom`, `MirrorRightCustom`, `MirrorCenterCustom`, `MirrorLeft.`, `MirrorRight.`, `MirrorCenter.`, `KeychainPendulumDynamics`.
