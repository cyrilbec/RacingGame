# Prompt 03 — Placement : hachage, herbe, végétation, bord de piste

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scene.md](contrat-scene.md).

- Objectif : implémenter `ScatterHash`, `GrassLayout`, `VegetationLayout`, `TracksideLayout`, puis `StageSceneDescription.Describe` qui agrège tout (avec les types du prompt 02).
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/GrassBlades.cs` (constantes en tête, `Hash` ~454), `Track/RoadScatter.cs` (`Hash` ~477, `HashChunk` ~454), `Track/VegetationField.cs` (`TryAttach` ~67, lecture de `vegetation.json` ~14 et `species.json` ~16), `Track/TracksideField.cs` (`TryAttach` ~51, `ReadLodMeters`).
- Arithmétique entière identique au bit (types `uint`/`ulong`, débordements non vérifiés comme dans Godot). Les positions passent au repère ISO par `EngineCoordinates` si le fichier est en repère Godot.
- Ne pas modifier le client Godot ni `FrontiereSceneScenarios.cs`. Une valeur attendue fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=équivalence scène de piste|architecture`.
- Critère de sortie : les deux scénarios « équivalence scène de piste » verts.
