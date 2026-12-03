# RacingGame.Unreal

Client Unreal minimal (prompt 38-07) : seuls les fichiers texte sont versionnés.

- Prérequis : Unreal Engine 5.5 ou plus récent (testé 5.8), Visual Studio avec « Développement de jeux en C++ » et le SDK .NET Framework 4.6+ (composant « .NET Framework 4.8 SDK »).
- Moteur : `./tools/unreal/find-unreal.ps1` (ou `RACINGGAME_UNREAL`).
- Construction : `./tools/unreal/build.ps1` (cible RacingGameEditor, Development).
- Import : `./tools/unreal/import-content.ps1` (piste Imola, Porsche 992 Cup) ; écrit sous `Content/` (ignoré),
  dont `Content/Imported/Vehicles/<id>/nodes.json` et `Content/Imported/import-report.json`.
- Lancement : `UnrealEditor.exe src/RacingGame.Unreal/RacingGame.uproject -game`.
- Import : Interchange seul (GLTFImporter absent en 5.8). Piste : actrices à l'origine, lacet +90 ; voiture : pile de pipelines
  explicite (maillages non cuits, un par nœud), nœuds racines tournés de +90. Les écarts mesurés sont dans `import-report.json`.
- Coexistence avec Godot : aucun fichier, port ni périphérique partagé ; tout est écrit dans ce dossier.