# Prompt 06 — Publier les valeurs de route, de dalle, d'eau, de lumière et de végétation (lot 06)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-description.md](contrat-description.md), [contrat-inventaire.md](contrat-inventaire.md) (lot 06).

- Objectif : même travail que le prompt 05 pour le lot 06 (par défaut `RoadLook`, `Multilayer`, `Slabs`, `FountainJets`, `Lights`, `VegetationAlphaFloor`), formes du contrat (`MaterialTuning`, nombres en tableaux). `FountainJets` et `Lights` : positions du fichier (repère Godot) converties en ISO par `SceneJson.ToIso`, comme `Underpass.Read`. Bornes et défauts de Godot repris tels quels (`roadLook` : `albedo` 0,3..1,5, `roughness` 0..1 ; `lights` : `energy` 1 par défaut).
- Fichiers de départ : ceux du prompt 05 ; sites Godot : `Track/StageMaterials.Road.cs` (`ReadRoadLook` ~106), `StageMaterials.cs` (`ReadMultilayerOverrides` ~220, application ~238-243), `StageMaterials.Slabs.cs` (~25), `StageMaterials.Water.cs` (`ReadFountainJets` ~201), `Assembly/WorldEnvironmentBuilder.cs` (~154-162), `Track/VegetationField.Look.cs` (`ReadAlphaFloor` ~11) ; `Frontend/Scene/Underpass.cs` (conversion ISO).
- Ne pas modifier les scénarios du prompt 02 ni leurs valeurs ; ni client Godot ni scripts Unreal. Lot vide : `Fait` sans changement.
- Scénarios d'itération : `RG_ONLY=valeurs de la description|rôles et valeurs de la description|équivalence scène|description de scène|architecture`.
- Critère de sortie : B et B2 et D verts (toute la description publiée) ; scénarios existants verts ; build vert. Un écart est un `Bloqué (échec : circuit, champ)`.
