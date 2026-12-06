# Prompt 14 — Description du véhicule : pneus déformés et porte-clés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-complement.md](contrat-complement.md), [contrat-portage.md](contrat-portage.md).

- Contexte : le prompt 05 est `Bloqué (contrat)` : Unreal ne lit pas `vehicle.json` (règle de frontière). `rg_content_describe_vehicle` publie les champs manquants. Ajouts seulement : description JSON restée en version 1, `RG_API_VERSION` 17 et `FrameView.CurrentVersion` 13 inchangés.
- Champs (racine du JSON, comme `driverEye`) : `keychain` {`enabled`, `model` relatif au dossier de la voiture ou nul} ; `tireDeformation` {`enabled`, `tireMeshes` {`frontLeft`, `frontRight`, `rearLeft`, `rearRight`} relatifs au groupe de roue, ou nul}. Gains et seuils restent côté hôte. Le pivot du marqueur « Keychain » est déjà dans `nodes` (`Keychain` ou `Asset/Keychain`, origine et axes locaux de `model.tscn`) : rien à ajouter, une assertion le fige.
- Hôte : `VehicleSceneDescription` (`Frontend/Scene/Vehicle.cs`) lit `visual.keychain` et `visual.tireDeformation` ; copies `VehicleSceneInfo.Keychain` et `.TireDeformation` (`SceneInfo.cs`, `SessionInfoBuilder.VehicleScene`) ; `SceneDescriptionJson.cs`. Godot : aucun changement (il lit `VehicleVisualInfo`).
- Scénario `src/RacingGame.Physics.Headless/FrontiereContratVehiculeScenarios.cs` (fichier neuf, enregistré après « natif : longueur du porte-clés » dans `Program.cs`) : « natif : description du véhicule : pneus déformés et porte-clés » ; valeurs en dur des trois voitures, JSON, `HostSceneDescriptions` et session égaux. `FrontiereClientScenarios.cs` et ses exceptions inchangés, aucune exception nouvelle, aucun seuil modifié.
- Unreal : `tools/unreal/rg_scene.py` (`keychain`, `tire_meshes`) ; `import_keychain` lit la description publiée, plus `vehicle.json`.
- Validation : `dotnet build`, `RG_ONLY="description du véhicule|scène de véhicule|description de scène|informations de session|API C|architecture|frontière"`, `python -I tools/check_plans.py`. Pas de banc (prompt 10), ni Godot ni Unreal. DLL publiée à régénérer avant l'import Unreal (`tools/native/publish-host.ps1`).
- Critère de sortie : contrôles verts ; le prompt 05 lit pneus et peluche dans la description.
