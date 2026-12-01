# Prompt 08 — Adversaires dans FrameView et SessionInfo

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- **Objectif et périmètre** : section « Hôte » du contrat : `HostOptions.Opponents`, chargement, `FrameView.Opponents`, `SessionInfo.Opponents`, interpolation, scénario « frontière : adversaires ». Le client Godot n'est pas touché ici.
- **Fichiers de départ** :
  - `src/RacingGame.Host/README.md` l.19-27 ;
  - `src/RacingGame.Host/FrameView.cs` : `Wheels4` l.32-35, struct l.72-100 ;
  - `src/RacingGame.Host/FrameViewBuilder.cs` : `Fill` l.30, `FillWheels` l.132-165 ;
  - `src/RacingGame.Session/VehiclePresentationInterpolator.cs` : `TrySample` l.18, `Interpolate` l.52 ;
  - `src/RacingGame.Host/SessionInfo.cs` l.9 et l.66 ;
  - `src/RacingGame.Host/GameHost.cs` l.25, 46, 84-114, et `GameHost.Compose.cs` l.73 ;
  - `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` l.34 et l.139-180, `ProbeClient.cs`.
- **Contrainte** : `Tick` reste à 0 octet (`GameHostScenarios` ~l.101-106).
- **Scénarios d'itération** : `RG_ONLY=frontière|GameHost|adversaires` ; fin de prompt : headless complet.
- **Critère de sortie** : scénarios verts ; nouvelle valeur de `FrameView.CurrentVersion` dans « Acquis ».
