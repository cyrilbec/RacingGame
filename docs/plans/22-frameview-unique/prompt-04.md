# Prompt 04 — Chargement : véhicule

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-chargement.md](contrat-chargement.md).

- Objectif et périmètre : `GameHost.Info.Vehicle` (`SessionInfo`, `VehicleInfo`, `WheelInfo`, `VehicleVisualInfo`) remplace `VehicleSpecs`, `VehiclePackageDefinition`, `CockpitSpecs`, `StaticSagMeters`, `Spawn`, `FuelDensityKgPerLiter`, `ForwardGears` pour le client.
  - Tests d'abord : scénario « frontière : équivalence chargement véhicule » (voiture par défaut) : chaque nombre de `VehicleInfo` égale la valeur lue par le client dans `VehicleSpecs` (égalité exacte), les zones de dégâts et leurs bornes, la pose de départ convertie par le préréglage Godot.
  - Implémenter la construction dans l'hôte (`SessionInfoBuilder`, lecture du manifeste côté hôte) et publier `Info` après `Compose`.
  - Migrer `VehicleAssembler.cs`, `VehicleView*.cs`, `RacingGameRoot.cs` (liaisons `car.Bind`, `CreateView`), `VehicleTireDeformation.cs`, `VehicleWiper.cs`, `VehicleDashboardLights.cs` : ils lisent `SessionInfo` ; `VehiclePackageLoader` n'est plus appelé par le client : il charge sa scène par le chemin de `Visual` et lit la section visuelle dans `SessionInfo`.
- Fichiers de départ : `src/RacingGame.Client/Assembly/VehicleAssembler.cs` (~23-27), `RacingGameRoot.cs` (~105, 178-184, 236, 267), `src/RacingGame.Host/GameHost.cs` (`Specs`, `Definition`, `Spawn`), `GameHost.Compose.cs`.
- Cliquet : retirer les lignes des fichiers migrés ; passer `internal` les membres de `GameHost` sans lecteur restant.
- Scénarios d'itération : `RG_ONLY=frontière|host` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, empreinte inchangée, voiture par défaut identique à l'écran (essai au prompt 21).
