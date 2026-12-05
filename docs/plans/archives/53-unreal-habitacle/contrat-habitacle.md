# Contrat — habitacle

Prérequis : API version 4 (`docs/plans/archives/50-unreal-carrosserie/contrat-api-v4.md`), `GetVehicleVisual(0)`.

## Vues de capture

`tools/unreal/capture_car_views.json` (plan 50) reçoit les vues `cockpit` (caméra intérieure du jeu : `view_index` de la vue pilote, pose de `rg_camera_view`) et `retro` (même pose, tangage −10°, champ 40°, cadré sur le rétroviseur central). Le directeur de capture accepte `"cockpit": true` dans une vue : il utilise la pose publiée par l'hôte au lieu d'une pose calculée.

## Rétroviseurs (`URacingMirrors`, composant de `ARacingCarPawn`)

- Un `USceneCaptureComponent2D` par miroir (central, latéraux), attaché au nœud du miroir ; cible `UTextureRenderTarget2D`. Mode miroir : capture placée au point symétrique de la caméra par rapport au plan du miroir (normale du nœud), image retournée horizontalement dans le matériau. Mode caméra (`center_mirror_is_camera`) : capture à l'arrière de la voiture, orientée selon `center_mirror_yaw_deg`, `center_mirror_pitch_deg` (règles de `VehicleMirrors.cs`), affichée sur `rear_camera_screen`.
- La voiture du joueur est cachée des captures, sauf les pièces visibles dans un vrai miroir selon `VehicleMirrors.cs` (calque exclu = mêmes pièces).
- Matériau `M_RgMirror` (généré) : émission = cible, rugosité 0, légère vignette.
- Préréglages : Bas (central, 256×128, une image sur deux), Moyen (tous, 384×192), Haut (tous, 512×256), Ultra (tous, 768×384, Lumen dans la capture).

## Écrans (`URacingDashboard`)

- `UCanvasRenderTarget2D` de `width_px × height_px` par écran (`dashboard`, `lap_timer`), dessiné à 30 Hz par portage de la mise en page Godot nommée par `layout` (`Gt3DashboardScreen.cs`, `AmgDashboardScreen.cs`, `GenericDashboardScreen.cs`, `LapTimerDashboardScreen.cs`), pages `pages`, première `first_page`. Valeurs : `rg_dashboard_view.values` selon l'ordre de `DashboardScreen.cs`, valeurs absentes selon `available_mask`.
- Placement sur le nœud `node` : matériau `M_RgDashScreen` (émissif, 250 nits équivalents réglables), UV = `uv_origin + uv · uv_size`, échangées si `uv_transposed`.
- Diagnostic `-rgdashdebug=1` : damier 8×8 numéroté au lieu de la page.

## Harnais et filet

Portage de `VehicleHarness.cs` et `VehicleWindowNet.cs` (entrées et constantes identiques ; mouvement du pilote tel que Godot le calcule à partir de la vue) sur les nœuds `harness`, `window_net`.
