# Prompt 04 — Description du véhicule et copie dans l'hôte

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-scene.md](contrat-scene.md).

- Objectif : implémenter `TscnReader` et `VehicleSceneDescription`, puis `StageSceneInfo`, `VehicleSceneInfo`, `SessionInfo.StageScene` et `VehicleInfo.Scene`, remplis une fois à la composition (`SessionInfoBuilder`, src/RacingGame.Host/SessionInfoBuilder.cs).
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingTscn.cpp` (`RacingTscn::Read` ~32, analyse du texte `.tscn`), `src/clients/RacingGame.Client.Godot/Vehicle/VehicleModelNormalizer.gd` (`_attach_steering_wheel` ~104, `_attach_wheels` ~82 : noms et normalisation), `Vehicle/VehiclePackageLoader.cs` (`ReadSurfaceSettings` ~24), `src/RacingGame.Frontend/Content/VehicleCatalog.cs` (`ReadManifest` ~17, `ModelPath`).
- Pas de lecture de `model.tscn` hors de `TscnReader` ; pas de type `Frontend` dans une signature publique de `Host`.
- Ne pas modifier les clients ni `FrontiereSceneScenarios.cs`. Une valeur attendue fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=équivalence scène|frontière : surface|frontière : client factice|architecture`.
- Critère de sortie : les trois scénarios « équivalence scène » verts ; « client factice » toujours à 0 octet par `Tick`.
