# RacingGame.Client.Unreal

Client Unreal minimal, lancé par le launcher ou en ligne de commande. Seuls les fichiers texte sont versionnés.

- Prérequis : Unreal Engine 5.5 ou plus récent (testé 5.8), Visual Studio avec « Développement de jeux en C++ » et le SDK .NET Framework 4.6+ (composant « .NET Framework 4.8 SDK »). Carte graphique compatible ray tracing, DirectX 12 ; plugin DLSS facultatif (seulement pour la génération d'images, `FrameGeneration`).
- Moteur : `./tools/unreal/find-unreal.ps1` (ou `RACINGGAME_UNREAL`).
- Construction : `./tools/unreal/build.ps1` (cible RacingGameEditor, Development).
- Import : `./tools/unreal/import-content.ps1` (pistes Imola et Sebring, Porsche 992 Cup) ; écrit sous `Content/` (ignoré),
  dont `Content/Imported/Vehicles/<id>/nodes.json` et `Content/Imported/import-report.json`.
- Matériaux : `./tools/unreal/build-materials.ps1` génère ceux du projet (sous `Content/`, ignoré), sans `-nullrhi` (la compilation a besoin des shaders).
- Sols et feuillage : maîtres `M_RgMultilayer`, `M_RgGroundSimple` et `M_RgFoliage` (`tools/unreal/rg_ground_materials.py`) ; l'import classe les matériaux de la spéciale comme Godot et les re-parente (`rg_ground_import.py`, journal `RG_IMPORT sols`). Lancer `build-materials.ps1` avant `import-content.ps1`.
- Herbe en brins : l'import lit les triangles d'herbe de la spéciale (même reconnaissance que Godot) et les pose dans l'acteur `RgGrass` ; [RacingGrass.cpp](Source/RacingGame/RacingGrass.cpp) sème des touffes par pavés de 6 m autour de la caméra, densité par préréglage. Touffe et maître `M_RgGrassBlade` : `rg_grass.py` (`build-materials.ps1`) ; journaux `RG_IMPORT herbe` et `RG_GRASS`.
- Arbres 3D : pour une spéciale avec `vegetation.json` (Sebring), l'import charge le LOD0 des modèles de `RacingGame.Client.Godot/vegetation/` (GLB non versionnés : `tools/content/blender/vegetation/build-vegetation.ps1`) en Nanite, masque les cartes de `replacesMaterials` et les place dans l'acteur `RgVegetation` ([RacingVegetation.cpp](Source/RacingGame/RacingVegetation.cpp), `rg_vegetation_import.py`, journal `RG_IMPORT vegetation`). Écorce : maître `M_RgBark`.
- Planche de rendu : `./tools/unreal/capture-track-render.ps1 -Tag <tag> -Stage imola_2024 -State tous -Quality Haut` (une capture par vue et par état, statistiques de luminance ; `-Compare <dossier>` compare à une référence). États de route : `-State route` (gomme, humide, mouille ; `-RoadDebug 1` active le diagnostic). Contrat : `docs/plans/46-unreal-lumiere/contrat-capture.md` et `docs/plans/49-unreal-route-mouillee/contrat-capture-route.md`.
- Options de ligne de commande : `-rgcapture=<json>` lance une tâche de capture (une vue après l'autre, une étape par image) ; `-rgfg=<n>` surcharge `FrameGeneration` (0, 2, 3 ou 4 images affichées par image rendue).
- Qualité : préréglages Bas, Moyen, Haut, Ultra ; table dans [RacingRenderQuality.cpp](Source/RacingGame/RacingRenderQuality.cpp). `FrameGeneration` se règle dans `RacingHostSettings.h` (défaut 0).
- Lancement : depuis le launcher (moteur « Unreal », éditeur trouvé par `RACINGGAME_UNREAL` ou sous Epic Games), ou `UnrealEditor.exe src/clients/RacingGame.Client.Unreal/RacingGame.uproject -game`. Options de ligne de commande : `-session=<chemin>` (requête de session) et `-link=<nom>` (lien avec le launcher).
- Import : Interchange seul (GLTFImporter absent en 5.8). Piste : actrices à l'origine, lacet +90 ; voiture : pile de pipelines
  explicite (maillages non cuits, un par nœud), nœuds racines tournés de +90. Les écarts mesurés sont dans `import-report.json`.
- Hôte : réglages dans `Config/DefaultGame.ini` (`VehicleId`, `StageId` et `UserDataDir` vides par défaut), code dans `Source/RacingGame/`.
  Tests : `./tools/unreal/test.ps1`. La DLL se publie avec `./tools/native/publish-host.ps1`.
- Dossier utilisateur : `%APPDATA%\RacingGame\unreal` (ou `RACINGGAME_USERDATA\unreal`), jamais celui de Godot. À sa création, les commandes d'un autre moteur y sont copiées (`UserDataMigration.SeedControls`, Godot d'abord).
- Coexistence avec Godot : chaque moteur a son dossier utilisateur. Avec une fenêtre, l'hôte verrouille ce dossier (`owns_user_data`) ; un second hôte sur le même dossier est refusé (`RG_E_STATE`).
- Comportement du client (clavier par positions physiques, focus, souris, pause, affichage, audio) : [portage](../../../docs/portage-moteur.md#client-unreal).