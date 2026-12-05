# Prompt 04 — Washingtonia et socle palmier

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-procede.md](contrat-procede.md), [contrat-arbre.md](contrat-arbre.md).

- Objectif : refaire `washingtonia` en HD d'après les photos de l'utilisateur, sur un nouveau socle `hd_palm.py` que `sabal` réutilisera.
- Repères actuels : tronc fin annelé de 15 m légèrement courbé, environ 28 palmes en éventail (phyllotaxie 137,5°), jupe de palmes sèches sous la couronne.
- `hd_palm.py` : tronc dessiné (courbure, renflement, anneaux ou gaines), palmes à pétiole et limbe en cartes pliées au contour ajusté, segments pendants, jupe sèche, normales de couronne, couleur `ao` ; LOD0 à LOD2 ; matériaux `Bark` et `Leaves` ; textures calculées. Reprendre de `hd_tree.py` et `hd_textures.py` ce qui sert (`Geo`, `tube`, `material`, `make_mesh`, `periodic_noise`, `push_pull`, `write_png`) sans le dupliquer.
- `build.py` : un palmier peut définir `make_materials` et `build_variant` comme `live_oak` ; la branche `palm.py` et le contrôle de cohérence du `kind` restent valables pour `sabal` ancien.
- Client : `VegetationField.cs` lit `foliageNormal`, `fixedCardNormals`, `alphaMipScale` pour toute essence ; ne le modifier que si un palmier l'exige.
- Fichiers de départ : `tools/content/blender/vegetation/palm.py` (`leaflet_specs` ~24, `make_materials` ~147, `build_parts` ~326, `build_variant` ~346), `species/washingtonia.py`, `build.py`, `common.py` (`build_variant` ~672).
- Scénarios d'itération : aucun ; contrôle : `tools/godot/verify-vegetation.ps1`.
- Critère de sortie : étapes du contrat « déroulé d'un arbre » réussies, livraison comprise ; `sabal` se construit toujours (`-NoPreview -NoImpostor`, PNG inchangés).
