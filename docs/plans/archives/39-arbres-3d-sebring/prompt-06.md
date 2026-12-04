# Prompt 06 — Arbres 3D dans Godot

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vegetation-json.md](contrat-vegetation-json.md), [contrat-affichage.md](contrat-affichage.md).

- Objectif :
  - Sebring affiche les arbres 3D (LOD0 à LOD2) à la place des cartes AC ;
  - changement de niveau par le CPU, encore sans fondu ni imposteur : au-delà de `D[LOD2]`, l'arbre est caché ;
  - distances fixées aux valeurs Haut de la table.
- Fichiers de départ :
  - `src/RacingGame.Client/Track/StageCatalog.cs` (`LoadVisual` l.~17-38) ;
  - `src/RacingGame.Client/Track/StageMaterials.cs` (`Apply` l.~48, lecture d'un JSON du package) ;
  - `src/RacingGame.Client/Track/GrassBlades.cs` (`MultiMesh`, calque des rétroviseurs) ;
  - `src/RacingGame.Client/Track/Foliage.gdshader` (plan 37) ;
  - `tools/verify.ps1` (`New-GodotJob` l.~79, `stage-materials-test` l.~341) ;
  - `tools/verify_stage_materials.gd` (modèle de script).
- À écrire :
  - `VegetationField.cs` (masquage, chargement des modèles, échelle, `MultiMesh`, choix du niveau sans fondu) ;
  - `Vegetation.gdshader` (feuillage et écorce, fondu ignoré pour l'instant) ;
  - `tools/verify_vegetation.gd` et son ajout dans `verify.ps1`.
  - Client seul : aucune modification de `RacingGame.Session`, `Physics`, `Frontend` ni `Host`.
- Scénarios d'itération :
  - `RG_ONLY=architecture`, puis `./tools/verify-quick.ps1` limité à la tâche Godot `vegetation` si l'outil le permet, sinon complet ;
  - fin de prompt : headless complet (`AGENTS.md`).
- Capture : `./tools/capture-track-render.ps1 -Tag 39-arbres3d -Stage sebring -State sec -Compare 39-reference`. Vues à regarder : `arbres`, `depart` et `ligne`. Attendus : aucune carte AC visible, pied posé au sol, revers des cartes pas plus sombre que la face, couronnes hors de la piste.
- Critère de sortie : `verify_vegetation.gd` passe ; la capture est faite ; `gpu_ms` est noté. **Règle `capture`**.
- Acquis à proposer :
  - nombre de nœuds `MultiMeshInstance3D` ;
  - comptes `lod0`, `lod1`, `lod2` et `caches` en vue `depart` ;
  - `gpu_ms` Haut et écart avec la référence.
