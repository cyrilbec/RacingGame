# Prompt 07 — Imposteurs, fondus et préréglages

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-affichage.md](contrat-affichage.md), [contrat-imposteurs.md](contrat-imposteurs.md).

- Objectif :
  - imposteurs au-delà de `D[LOD2]` ;
  - fondu tramé de 0,3 s entre niveaux ;
  - distances et ombres lues dans `RenderQualitySettings` pour chaque préréglage.
- Fichiers de départ :
  - `src/RacingGame.Client/Track/VegetationField.cs` (prompt 06 : choix du niveau, tampons) ;
  - `src/RacingGame.Client/Track/Vegetation.gdshader` ;
  - `src/RacingGame.Client/Assembly/RenderQualitySettings.cs` (table, `Has(RenderFeature)`, accesseurs nommés).
- À écrire :
  - `VegetationImpostor.gdshader` et maillage de quad par variante (taille `impostorSizeM`) ;
  - fondu par `INSTANCE_CUSTOM.x` dans les deux shaders, avec tramage complémentaire ;
  - accesseurs `VegetationLodDistances` et `VegetationShadowLod` dans la table du code ;
  - `cast_shadow` par niveau ;
  - aucune allocation dans la mise à jour : vérifier qu'aucun `new`, LINQ ou `ToArray` n'apparaît dans le chemin à 10 Hz.
- Scénarios d'itération : `RG_ONLY=architecture`, puis la tâche Godot `vegetation`. Fin de prompt : headless complet (`AGENTS.md`).
- Captures :
  - `-Tag 39-imposteurs -Stage sebring -State sec -Compare 39-arbres3d`, puis `-Tag 39-imposteurs-ultra -Quality Ultra -Compare 39-reference-ultra` ;
  - vues `arbres-loin` et `ligne` : lointain peuplé, teinte continue avec les arbres proches, aucun arbre manquant ni doublé.
- Critère de sortie : contrôles verts ; captures faites ; `gpu_ms` Haut et Ultra notés. **Règle `capture`**.
- Acquis à proposer : `gpu_ms` Haut/Ultra et écarts avec la référence ; nombre d'imposteurs visibles en vue `depart`.
