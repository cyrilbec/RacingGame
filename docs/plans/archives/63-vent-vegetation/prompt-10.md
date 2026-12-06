# Prompt 10 — Godot : branches et feuilles

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-shader.md](contrat-shader.md), [contrat-modele.md](contrat-modele.md).

- Objectif : section « Branches (B) » dans les arbres 3D, interrupteur WindBranches, fondus de distance.
- Fichiers de départ : `Track/Wind.gdshaderinc`, `Track/Vegetation.gdshader`, `Track/VegetationField.cs` (`AssignMaterials`).
- Vérifier que l'import Godot garde `UV2` sur chaque LOD ; essence sans `UV2` : aucun mouvement de branche, aucune erreur.
- L'écorce d'une branche et ses cartes reçoivent le même déplacement.
- Contrôle : `verify_vegetation.gd` : `UV2` non nulle sur les essences HD.
- Critère de sortie : build et contrôle verts. — essai en jeu : chênes et palmiers en Orage, vus à moins de 30 m puis à 150 m.
