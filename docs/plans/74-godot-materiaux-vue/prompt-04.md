# Prompt 04 — Publier les rôles de mur, de traînée, d'ouvrage et de nœud (lot 04)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-description.md](contrat-description.md), [contrat-inventaire.md](contrat-inventaire.md) (lot 04, section « Noms de nœuds »).

- Objectif : même travail que le prompt 03 pour les rôles du lot 04 (par défaut `Walls`, `Posters`, `Streaks`, `UnderpassCasters`, `HiddenNodes`, `FlagNodes`). Les nœuds viennent du GLB : ajouter `GlbInfo.MeshNodeNames()` (noms des nœuds qui portent un maillage, premier nom en cas de doublon, ordre du fichier) et le passer à `StageRoles.Read`.
- Arrêt : si la section « Noms de nœuds » de l'inventaire signale un nom assaini par l'import pour `hiddenNodes` ou `flagNodes`, `Bloqué (décision : nom de nœud assaini)` avec le nom, sans contournement.
- Fichiers de départ : ceux du prompt 03 ; `Frontend/Scene/GlbInfo.cs` (constructeur ~13, `HasMesh` ~36) ; sites Godot : `Track/SurfaceFamilies.cs` (`ReadHiddenNodes` ~101, `ReadFlagNodes` ~123, `ReadStreaks` ~160), `Track/StageMaterials.Walls.cs` (`ReadWalls` ~23), `Assembly/WorldEnvironmentBuilder.cs` (~163), `Track/StageMaterials.Families.cs` (`ApplyHiddenNodes` ~28, `ApplyFlags` ~47 : le client teste `MeshInstance3D.Name`).
- Ne pas modifier les scénarios du prompt 02 ni leurs listes ; ni client Godot ni scripts Unreal.
- Scénarios d'itération : `RG_ONLY=rôles de la description|rôles et valeurs de la description|équivalence scène|description de scène|architecture`.
- Critère de sortie : toutes les listes de `Roles` égales aux listes en dur sur les cinq circuits (B et D verts pour les rôles) ; scénarios existants verts ; build vert.
