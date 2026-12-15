# Prompt 05 — Cœur et contrat : matrices de couleur publiées

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-couleur.md](contrat-couleur.md).

- Objectif et périmètre : le cœur lit les clés de couleur de `materials_look.json`, calcule les matrices et les publie (contrat et JSON natif). Les clients ne reçoivent que le minimum de la section « Étape du prompt 05 » du contrat (suite aux prompts 06 et 07). Aucun `materials_look.json` modifié.
- Fichiers de départ : `src/RacingGame.Frontend/Scene/StageVocabulary.cs` (`Bounded`, `AlphaCutoffFloor`, lecture des calques) ; `src/RacingGame.Host.Contract/StageLook.cs` (`SurfaceLayer`, `VegetationLook`) ; `src/RacingGame.Host/SessionInfoBuilder.cs` ; `src/RacingGame.Host.Native/SceneDescriptionJson.cs` (`VegetationLookJson`) ; `src/RacingGame.Physics.Headless/FrontiereSceneScenarios.cs` (`VerifyRenderLook`, modèle de scénario) ; `src/RacingGame.Physics.Headless/Registres/FrontierePresentationChecks.cs` ; `src/RacingGame.Physics.Headless/FrontiereMateriauxAttendus.cs` ; `src/RacingGame.Physics.Headless/NativeHostScenarios.Scene.cs` ; `src/clients/RacingGame.Client.Godot/Track/StageMaterials.Road.cs` (`RoadSurface`) ; `tools/unreal/rg_look_import.py` ; `tools/unreal/rg_layer_materials.py` ; `content/stages/README.md`. Le sous-agent ne cherche rien d'autre.
- Tests d'abord : le scénario de la section « Scénario de contrôle » du contrat, écrit et enregistré avant le code.
- Code : la fonction de calcul du cœur, la lecture des nouvelles clés, les types du contrat et le JSON natif, tels que le contrat les nomme. Les valeurs attendues d'albédo et de `TintScale` dans `FrontiereMateriauxAttendus.cs` et `NativeHostScenarios.Scene.cs` passent aux valeurs publiées (matrice, facteur linéaire).
- Documentation : `content/stages/README.md` (nouvelles clés, convention perceptuelle).
- Scénarios d'itération : `RG_ONLY="matrices de couleur|réglages d'image|couverture du contrat|description de scène|équivalence scène de piste|contrat d'hôte|architecture|aucun client ne cite|formules en double|sans règle"` ; compilation du client Godot, `./tools/unreal/build.ps1` et `./tools/unreal/test.ps1`.
- Critère de sortie : tous ces contrôles passent ; l'image d'Unreal ne change pas ; aucune formule de couleur ni poids de luminance dans un client. Seule exception : un contrôle qui exige déjà des deux clients qu'ils traitent les matrices de végétation reste en échec jusqu'aux prompts 06 et 07 ; le nommer (échec attendu), sans dérogation.
