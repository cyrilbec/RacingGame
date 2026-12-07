# Contrat — exports de vérification dans les tests Unreal

Lu par les prompts 08, 09 et 10.

## Liaison (prompt 08)

Pointeurs dans `RacingHostApi.h` (~21-60) et `Resolve` dans `RacingHostApi.cpp` (~50-80), même forme que `SetAnchors` ; enveloppes dans `URacingHostSubsystem` qui journalisent l'échec (`UE_LOG(LogRacingHost, ...)`) comme `SetWiperGeometry` (~205). Signatures : `rg_host.h` ~531-587.

| Export | Enveloppe |
|---|---|
| `rg_host_set_simulated_connected` / `_axis` / `_button` | `SetSimulatedConnected/Axis/Button` |
| `rg_host_adjust_cockpit` | `FString AdjustCockpit(const FString& Action)` (refus rendu, vide si accepté) |
| `rg_host_adjust_seat` | `bool AdjustSeat(const FString& Action)` |
| `rg_host_duplicate_profile` | `FString DuplicateProfile(const FString& Name)` (erreur rendue) |
| `rg_host_force_tire_shape` | `bool ForceTireShape(int32 Wheel, float Radial, float Lateral, float Longitudinal, float InclinationRad, rg_tire_shape_view& Out)` |
| `rg_host_settle_soft_parts` | `bool SettleSoftParts(const FVector3f& Force, float Seconds, rg_soft_parts_view& Out)` |
| `rg_host_rehearse_dashboard` / `rg_host_rehearse_wipers` | `RehearseDashboard`, `RehearseWipers` |
| `rg_host_paint_rubber_fixture` / `rg_host_publish_water_fixture` | `PaintRubberFixture`, `PublishWaterFixture` |
| `rg_host_set_rain_override` | `SetRainOverride(float)` |
| `rg_host_present_free` / `rg_host_ground_height` | `PresentFree`, `GroundHeight` (si le prompt 05 ne les a pas déjà liés) |

## Tests (prompts 09 et 10)

Un fichier par thème dans `Source/RacingGame/Tests/`, `IMPLEMENT_SIMPLE_AUTOMATION_TEST` préfixé `RacingGame.Verification.`, session créée comme dans `HostLifecycleTest.cpp` (`FScopedHostSettings`, `HostTestSettings.h` ~13). Chaque test reprend l'assertion du script Godot cité :

- Commandes (09) : cockpit TC/ABS +/- acceptés et refus rendu en butée (`tools/godot/verify_dashboard_display.gd` ~86-140) ; siège avant puis haut, puis retour à l'œil du pilote (`verify_imola_stage.gd` ~158-260) ; duplication du profil actif (`verify_imola_stage.gd` ~236) ; périphérique simulé branché, axe et bouton vus dans la vue des entrées (`FrameView` bloc des entrées).
- Présentation (10) : pluie imposée à 1 puis rendue à la météo (`verify_rain_render.gd`) ; gomme peinte, texture non vide avec débris (`verify_rubber_overlay.gd`) ; eau publiée, profondeur hors piste > 0 (`Track/WetTrackVerifier.cs`) ; pneu déformé puis rendu au repos (`verify_tire_deformation.gd` ~80-137) ; corps stabilisé sous une force (`settle_soft_parts`) ; répétition du tableau de bord et des essuie-glaces, vue non vide ; caméra libre : `PresentFree` rend une pose finie et `GroundHeight` une altitude finie sous la voiture.
- Lancement : `tools/unreal/test.ps1`. Unreal absent : validation partielle signalée (`AVERT`), sans échec.
