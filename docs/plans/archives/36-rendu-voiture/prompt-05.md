# Prompt 05 — Salissures, pluie, frein et rayures

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-etat-surface.md](contrat-etat-surface.md), [contrat-carsurface.md](contrat-carsurface.md).

- Objectif : la caisse se salit selon la distance parcourue et le hors-piste, ruisselle sous la pluie, se raye selon les dégâts, et les disques rougeoient. Le tout est piloté par la simulation (joueur seulement ; adversaires propres).
- Fichiers à créer : `src/RacingGame.Client/Vehicle/VehicleSurfaceState.cs`, une `IVehicleVisualExtension` enregistrée après `VehicleSurfaceMaterials` dans `VehicleView.cs` (vers la ligne ~253).
- Fichiers à modifier :
  - `CarSurface.gdshaderinc` (uniformes déjà déclarés) ;
  - `VehicleSurfaceMaterials.cs` (accès par rôle, duplication des disques par roue) ;
  - `VehicleView` (`SetSurfaceStateForVerification`) ;
  - `tools/capture_car_render.gd` (appel déjà prévu au contrat de capture, à vérifier).
- Lecture des données :
  - FrameView : `src/RacingGame.Host/FrameView.Tyres.cs` (`TyresView`, `Emissions`, `Presence`, `BrakeDiscTemperatureC`, `HostSurfaceKind` lignes ~28-69), `FrameView.Dynamics.cs` (`SpeedMps` ligne 12), `FrameView.Camera.cs` (`WeatherView.Rain01` lignes ~58-68), `FrameView.cs` (`DamageView.CrushMeters` ligne ~42) ;
  - modèle de lecture : `VehicleTireEmissions.cs` lignes ~90-136.
- Uniformes posés à chaque image :
  - `ground_y`, `wheel_center[4]`, `wheel_radius` (repère modèle, depuis les roues de `SetModel`) ;
  - `speed_mps` et les quantités du contrat ;
  - boîte de normalisation des rayures (`ao_min`/`ao_size` ou AABB).
- Fin : quatre captures comparées à `04-ao`. Lire chaque planche (Read) et corriger le flagrant (saleté uniforme, gouttes géantes, rayures sur toute la caisse).
  - `-Tag 05-sale -State sale -Compare 04-ao` ;
  - `-Tag 05-pluie -State pluie -Compare 00-reference-pluie` ;
  - `-Tag 05-degats -State degats -Compare 04-ao` ;
  - `-Tag 05-propre -Compare 04-ao` : identique à l'œil.
- Validation : exception du plan (index).
- Critère de sortie : quatre planches sans erreur ; `propre` sans changement visible.
- Acquis à proposer :
  - la correspondance `DamageZone` → direction ;
  - les chemins des planches ;
  - le temps GPU.
