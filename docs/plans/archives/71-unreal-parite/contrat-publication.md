# Contrat — données nouvelles publiées par l'hôte (FrameView 12, API C 16)

Lu par les prompts 01, 02 et 08 à 10. Nouvelles sous-vues en fin de `FrameView`, dans cet ordre ; motifs du plan 68 (`[StructLayout(Sequential, Pack = 4)]`, `[InlineArray]`, `Utf8Text*`).

| Donnée | Où | Source à déplacer ou à lire |
|---|---|---|
| `DriverMotionView Driver` : `Vector3 TorsoOffsetMeters`, `Vector3 HeadOffsetMeters`, `float HeadPitchRad, HeadRollRad` (repère moteur) | `FrameView` | Godot `Vehicle/VehicleDriverMotion.cs` 27-47 (pas de préchauffe 1/120 s), `Host/Presentation/DriverBodyDynamics.cs` ~35 ; intensité × `ViewMotionPercent`/100 |
| `ViewSettingsView View` : `float ViewMotionPercent` ; `MirrorSettings4 Mirrors` (par rétroviseur : réglages utilisateur de `VehicleMirrors` 77-81, mêmes noms) | `FrameView` | `HostSettings.cs` ~72, ~295 ; réglages des rétroviseurs dans `RacingGame.Controls` (`VehicleSettings.cs` 39-50) |
| `KeychainView Keychain` : état du pendule (angles et vitesse angulaire de `KeychainPendulumDynamics`) | `FrameView`, seulement si l'état n'est pas déjà publié | `Host/Presentation/KeychainPendulumDynamics.cs` ~87 ; Godot `Vehicle/VehicleKeychain.cs` 115-145 |
| `float CameraSheltered01` | ajout en fin de `WeatherFxView` | Godot `Gameplay/RainParticles.cs` 112-121 `ShelterUnderpasses`, passages de `SessionInfo.StageScene.Underpasses` (plan 69) |
| `OpponentExtras` : par adversaire (31), `float Spray, Front, Top, Wet, Dust` et, si la session les calcule, `ZoneWeights` et `byte DetachedMask` | `FrameView` | `SurfacePublisher` du plan 68 appliqué par adversaire ; `OpponentPublisher.cs` ~11-36 |
| Échantillons FFB | export `int rg_host_copy_ffb_telemetry(rg_host*, rg_ffb_sample* out, int32_t capacity, int32_t* count)` ; `rg_ffb_sample { float sent_normalized, lateral_nm, vertical_nm, longitudinal_nm, raw_torque_nm, processed_torque_nm; }` | `HostBuffers.FfbTelemetry` ; motif des copies de `Exports.cs` (~341-361) |
| Champs au sol | nouvelles valeurs de `kind` pour `rg_host_copy_road_texture` : herbe écrasée, ornières (textures R8 du plan 68, `HostBuffers.GrassDamage` et `SoilRuts`) | `Exports.cs` (export existant) |

- Zéro allocation par `Tick` ; « client factice » et « adversaires » vérifient 0 octet.
- Versions : `FrameView.CurrentVersion` 11 → 12, `RG_API_VERSION` 15 → 16, en-tête régénéré, attentes de version mises à jour (`NativeHostScenarios.Api2.cs`, `RoadApiTest.cpp`).
- Complément ultérieur (FrameView 13, API 17) : [contrat-complement.md](contrat-complement.md).
