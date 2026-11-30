# Prompt 06 — Caisse, roues et mouvement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : remplir `Wheels[i].AngularSpeedRadPerSec` et `CamberRad`, et `Dynamics` (`LinearVelocity`, `ForwardSpeedMps`, `CenterOfMassOffset`, `BackfireActive`, `BrakeLightOn`, `Motion`, `Hub`) ; `VehicleView` n'utilise plus `VehicleFrame`.
  - Tests d'abord : « frontière : équivalence caisse » : sur 600 pas pilotés (gaz 0,5, braquage sinusoïdal), pour chaque roue la vitesse angulaire et le carrossage égalent l'ancienne expression de `VehicleView.cs` (~341-353, y compris le repli sur la vitesse avant et le signe du carrossage) ; `Motion` égale `VehicleBodyMotion.Update` sur la même suite d'états et de pas ; `ForwardSpeedMps` égale la projection sur l'axe avant.
  - `VehicleBodyMotion` (`src/RacingGame.Physics/Presentation/VehicleBodyMotion.cs`) est appelé par l'hôte dans `Tick` avec le pas réel ; le facteur d'intensité utilisateur (`ViewMotionScale`) reste appliqué par le client sur `Motion`.
  - `VehicleView.Present(in FrameView view, double delta)` ; `VehiclePresentContext` (`IVehicleVisualExtension.cs`) est reconstruit côté client depuis `FrameView` (champs plats), sans `VehicleFrame`. Migrer les extensions : `VehicleDriverMotion`, `VehicleKeychain`, `VehicleWindowNet`, `WindscreenRain`, `VehicleTireEmissions` (pour la partie présentée au prompt 07), `SuspensionHubView.cs` (`Dynamics.Hub`).
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleView.cs` (310-359), `IVehicleVisualExtension.cs`, `VehicleDriverMotion.cs` (~25), `VehicleKeychain.cs` (~118), `WindscreenRain.cs` (~136), `src/RacingGame.Client/Gameplay/SuspensionHubView.cs` (~59), `src/RacingGame.Host/FrameViewBuilder.cs`, `GameHost.Tick.cs`.
- Cliquet : retirer les lignes des fichiers migrés.
- Scénarios d'itération : `RG_ONLY=frontière|host|VehicleBodyMotion` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, `Tick` à 0 octet, empreinte inchangée, essai en jeu conforme.
- Essai en jeu intermédiaire : après le headless vert, terminer par `Bloqué (information manquante)` avec la question à l'utilisateur : « essai en jeu, voiture et circuit par défaut, comparé à `main` : mouvement de caisse et de tête, roues (braquage, suspension, rotation, carrossage), volant à l'écran, porte-clés, sur un tour avec freinages et vibreurs — conforme ? ». Sur la réponse « conforme », marquer `Fait` ; sinon, corriger dans ce prompt.

