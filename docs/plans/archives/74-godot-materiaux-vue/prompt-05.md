# Prompt 05 — Publier les valeurs de sol, d'herbe, de mur et de qualité (lot 05)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-description.md](contrat-description.md), [contrat-inventaire.md](contrat-inventaire.md) (lot 05).

- Objectif : `StageValues.Read` remplit les valeurs du lot 05 (par défaut `Grass`, `SoilOverrides`, `Walls`, `StreakStrength`, `FamiliesMinQuality`), avec les bornes et défauts exacts du code Godot relu : `grass.tint` borné à 0..0,5 ; `soil.overrides` : `tile` 0,05..8, `relief` 0..0,15, `pebble` 0..0,08, `tintScale` (relire la borne à `StageMaterials.Grass.cs` ~164) ; `walls` défauts 0, 3, 1,05, 1 sans `walls.match` : null ; clé absente : valeur par défaut du contrat. Puis `Describe`, copie `StageValuesInfo`, JSON `values`.
- Fichiers de départ : `Frontend/Scene/StageLookSettings.cs` (motif de lecture et de bornage d'une clé numérique), `StageSceneDescription.cs`, `Host/SessionInfoBuilder.cs`, `Host/SceneInfo.cs`, `Host.Native/SceneDescriptionJson.cs` (comme le prompt 03) ; sites Godot : `Track/StageMaterials.Grass.cs` (~111, ~139-170, ~195, ~214), `StageMaterials.Walls.cs` (~23-40), `SurfaceFamilies.cs` (~137, ~160-170).
- Ne pas modifier les scénarios du prompt 02 ni leurs valeurs ; ni client Godot ni scripts Unreal. Un lot vide est `Fait` sans changement.
- Scénarios d'itération : `RG_ONLY=valeurs de la description|rôles et valeurs de la description|équivalence scène|description de scène|architecture`.
- Critère de sortie : champs du lot égaux aux valeurs en dur sur les cinq circuits ; autres champs de `Values` inchangés (vides) ; scénarios existants verts ; build vert.
