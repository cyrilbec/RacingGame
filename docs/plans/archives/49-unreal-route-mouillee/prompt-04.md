# Prompt 04 — Calque de route : blocs et décalque de diagnostic

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-calque.md](contrat-calque.md), [contrat-capture-route.md](contrat-capture-route.md).

- Objectif et périmètre : `RacingRoad::BuildChunks` et son test ; `ARacingRoadSurface` avec un `UProceduralMeshComponent` par bloc ; `M_RgRoadDebug` généré par `build_materials.py` ; lecture de `-rgroaddebug=`. C'est l'expérience décisive du contrat : suivre les replis dans l'ordre et consigner dans les Acquis la forme retenue (composant, mode de décalque, broches sous Substrate).
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingGameMode.cpp` (`StartPlay` l.76-129), `RacingGame.Build.cs` (l.9), `RacingGame.uproject` (greffons), `RacingEnvironment.cpp` (modèle d'acteur et `LogRacingRender`), `tools/unreal/rg_materials.py` (`create_material` l.15, `custom` l.44, `finish` l.61), `tools/unreal/build_materials.py` (`build_heat_haze` l.69, modèle). En-têtes du moteur pour les noms 5.8 : `Engine/Source/Runtime/Engine/Classes/Materials/Material.h`, `Engine/Plugins/Runtime/ProceduralMeshComponent/Source/ProceduralMeshComponent/Public/ProceduralMeshComponent.h`.
- Scénarios d'itération : `build.ps1`, `test.ps1` (`RacingGame.Road.Chunks`), `build-materials.ps1`, `capture-track-render.ps1 -Tag p04 -State gomme -RoadDebug 1`.
- Critère de sortie : test vert ; ligne `RG_ROAD calque` avec `station_max` ≥ 4 900 sur Imola ; contrôle à l'œil des vues `depart`, `rasant` et `ligne` : bandes orange et jaune de 5 m et lignes de 1 m posées sur toute la largeur de la route, nettes, sans escalier. Échec de tous les replis : `Bloqué (décalque maillé invisible : …)`.
