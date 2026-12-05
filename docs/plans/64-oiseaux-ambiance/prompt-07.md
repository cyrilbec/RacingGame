# Prompt 07 — Rendu Godot

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md), [contrat-rendu.md](contrat-rendu.md), [contrat-donnees.md](contrat-donnees.md).

- Objectif : `Client.Godot/Wildlife/` (`BirdField.cs`, `Bird.gdshader`) : MultiMesh par (espèce, posé/vol, lod), mis à jour depuis `HostBuffers.Birds` ; créé seulement si `SessionInfo.BirdSpecies` n'est pas vide. Jonction `wildlife` dans `link-content.ps1`.
- Les GLB réels peuvent manquer (prompt 06) : `tools/godot/verify_wildlife.gd` fabrique son jeu d'essai (maillages simples et `rig.json` en dossier temporaire ou injectés) et vérifie : aucun nœud si la liste est vide ; instances, lod et ombres selon la distance ; compilation du shader.
- Fichiers de départ : `RacingGameRoot.cs` (`_Process` ~337-384), `Track/StageCatalog.cs` (`LoadVisual` ~17-53), `Track/VegetationField.cs` (MultiMesh ~159-169), `Assembly/GodotContentStore.cs`, `tools/godot/verify_trackside.gd`.
- Aucun jeton interdit de la frontière client ; aucune allocation par image.
- Contrôles : `RG_ONLY=frontière|architecture` ; `verify_wildlife.gd` (Godot console, un seul processus).
- Critère de sortie : verts ; rien n'est jugé à l'œil ici.
