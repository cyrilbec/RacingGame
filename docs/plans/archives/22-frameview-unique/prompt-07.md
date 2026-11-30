# Prompt 07 — Pneus : HUD, déformation, émissions

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : remplir `Tyres` ; le HUD, les écrans de tableau de bord, la déformation et les émissions des pneus ne lisent plus `VehiclePresentation`.
  - Tests d'abord : « frontière : équivalence pneus » : sur une suite pilotée à 600 pas, chaque `Vector4` (`TemperatureC`, `PressureBar`, `Wear01`, `BrakeDiscTemperatureC`, `OptimalTemperatureC`, `FlatSpotDepthMm`), les 96 cellules, le masque `Presence`, `Deformation[4]` (égale la sortie de `TireDeformationVisualizer.Update`, mêmes entrées) et `Emissions[4]` (masses cumulées, vitesse d'éjection, surface) égalent `VehiclePresentation` ; `Aero` égale `ActiveAero`.
  - L'hôte appelle `TireDeformationVisualizer` (une instance par roue, créée au `Start` avec la géométrie de `SessionInfo.Vehicle.Wheels`) et publie la forme ; le client ne l'instancie plus. Les émissions restent des compteurs cumulés ; la différence entre deux images, le budget de particules (`EmissionParticleBudget`) et la couleur par surface (`HostSurfaceKind`) restent côté client.
  - Migrer `VehicleTireDeformation.cs` (~90-108, shader ~249-291), `VehicleTireEmissions.cs` (~91-123), `MinimalHud.cs` (~294-410 : températures, usure, cellules, méplats, aéro active), `RacingGameRoot.Presentation.cs` (~25-47), `RacingGameRoot.cs` (~255-270, données de `DashboardScreenData`), `Vehicle/DashboardScreen.cs` et ses trois écrans (parties pneus).
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleTireDeformation.cs`, `VehicleTireEmissions.cs`, `DashboardScreen.cs` (~8-11), `src/RacingGame.Client/Gameplay/MinimalHud.cs`, `src/RacingGame.Physics/Presentation/TireDeformationVisualizer.cs` (~59), `src/RacingGame.Host/FrameViewBuilder.cs`.
- Cliquet : retirer les lignes des fichiers migrés ; passer `internal` les accès de `GameHost` devenus inutiles.
- Scénarios d'itération : `RG_ONLY=frontière|host` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, empreinte inchangée.
