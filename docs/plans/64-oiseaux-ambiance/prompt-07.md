# Prompt 07 — Rendu Godot

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md), [contrat-rendu.md](contrat-rendu.md).

- Objectif : `Client.Godot/Wildlife/` (`BirdField.cs`, `Bird.gdshader`) : MultiMesh par (espèce, `Mesh`, `Lod`), mis à jour depuis `HostBuffers.Birds` et `FrameView.BirdCount` ; créé seulement si `SessionInfo.StageScene.Birds.Species` n'est pas vide ; modèles chargés par le chemin `BirdSpeciesInfo.Model` (via `GodotContentStore`), paramètres de forme depuis `BirdSpeciesInfo`, constantes depuis `PresentationConstants` (uniformes du shader). Aucun nom de fichier de contenu codé, aucun JSON lu, aucun calcul de distance.
- Les GLB réels peuvent manquer (prompt 06) : `tools/godot/verify_wildlife.gd` fabrique son jeu d'essai (maillages simples et `BirdSpeciesInfo` injectés) et vérifie : aucun nœud si la liste est vide ; instances réparties selon `Mesh` et `Lod` publiés, ombre du seul groupe (`BirdShadowMesh`, `BirdShadowLod`) ; compilation du shader.
- Fichiers de départ : `RacingGameRoot.cs` (`_Process` ~278, application de `view.Weather` ~297-311 : un seul appel ajouté, le fichier a 420 lignes), `Track/StageVisualLoader.cs` (création des champs du décor), `Track/VegetationField.cs` (`TryAttach` ~67, MultiMesh ~142-158), `Track/TracksideField.cs`, `Assembly/GodotContentStore.cs` (`ContentRoot` ~14), `tools/godot/verify_trackside.gd`.
- Aucun jeton interdit de la frontière client ; aucune allocation par image.
- Contrôles : `RG_ONLY=frontière|architecture|garde-fous` ; `verify_wildlife.gd` (Godot console, un seul processus).
- Critère de sortie : verts ; rien n'est jugé à l'œil ici.
