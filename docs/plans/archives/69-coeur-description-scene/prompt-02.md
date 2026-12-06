# Prompt 02 — Matériaux, aspect, passages couverts, rubans

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-scene.md](contrat-scene.md).

- Objectif : implémenter `SurfaceFamily`, `SurfaceFamilyRules`, `StageLookSettings`, `Underpass`, `RibbonLayout`, `VergeMap` par transcription fidèle (mêmes regex, même ordre, mêmes bornes) depuis Godot.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/SurfaceFamilies.cs` (enum ~9, `Of` ~43, `Classify` ~209), `Assembly/StageLook.cs` (`Load` ~18), `Assembly/WorldEnvironmentBuilder.cs` (`AddUnderpasses` ~136, lecture ~147), `Track/RoadRibbons.cs` (`TryAttach` ~29, lecture ~36), `Track/VergeField.cs` (`Build` ~64). Lecture des fichiers par `IContentStore` (`src/RacingGame.Frontend/Content/`), jamais `FileAccess`.
- Ne pas modifier le client Godot dans ce prompt (le prompt 06 le fait).
- Ne pas modifier `FrontiereSceneScenarios.cs` ni ses valeurs ; une valeur attendue fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=équivalence scène de piste : matériaux|architecture`.
- Critère de sortie : « équivalence scène de piste : matériaux et aspect » vert ; aucun fichier de production au-delà de 500 lignes.
