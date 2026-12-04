# RacingGame.Client.Unreal

Client Unreal minimal, lancé par le launcher ou en ligne de commande. Seuls les fichiers texte sont versionnés.

- Prérequis : Unreal Engine 5.5 ou plus récent (testé 5.8), Visual Studio avec « Développement de jeux en C++ » et le SDK .NET Framework 4.6+ (composant « .NET Framework 4.8 SDK »).
- Moteur : `./tools/unreal/find-unreal.ps1` (ou `RACINGGAME_UNREAL`).
- Construction : `./tools/unreal/build.ps1` (cible RacingGameEditor, Development).
- Import : `./tools/unreal/import-content.ps1` (piste Imola, Porsche 992 Cup) ; écrit sous `Content/` (ignoré),
  dont `Content/Imported/Vehicles/<id>/nodes.json` et `Content/Imported/import-report.json`.
- Lancement : depuis le launcher (moteur « Unreal », éditeur trouvé par `RACINGGAME_UNREAL` ou sous Epic Games), ou `UnrealEditor.exe src/clients/RacingGame.Client.Unreal/RacingGame.uproject -game`. Options de ligne de commande : `-session=<chemin>` (requête de session) et `-link=<nom>` (lien avec le launcher).
- Import : Interchange seul (GLTFImporter absent en 5.8). Piste : actrices à l'origine, lacet +90 ; voiture : pile de pipelines
  explicite (maillages non cuits, un par nœud), nœuds racines tournés de +90. Les écarts mesurés sont dans `import-report.json`.
- Hôte : réglages dans `Config/DefaultGame.ini` (`VehicleId`, `StageId` et `UserDataDir` vides par défaut), code dans `Source/RacingGame/`.
  Tests : `./tools/unreal/test.ps1`. La DLL se publie avec `./tools/native/publish-host.ps1`.
- Dossier utilisateur : `%APPDATA%\RacingGame\unreal` (ou `RACINGGAME_USERDATA\unreal`), jamais celui de Godot. À sa création, les commandes d'un autre moteur y sont copiées (`UserDataMigration.SeedControls`, Godot d'abord).
- Coexistence avec Godot : chaque moteur a son dossier utilisateur. Avec une fenêtre, l'hôte verrouille ce dossier (`owns_user_data`) ; un second hôte sur le même dossier est refusé (`RG_E_STATE`).
- Comportement du client (clavier par positions physiques, focus, souris, pause, affichage, audio) : [portage](../../../docs/portage-moteur.md#client-unreal).