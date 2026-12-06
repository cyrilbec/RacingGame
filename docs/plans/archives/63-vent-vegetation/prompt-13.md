# Prompt 13 — Unreal : branches et souffle

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-shader.md](contrat-shader.md), [contrat-modele.md](contrat-modele.md), [contrat-souffle.md](contrat-souffle.md).

- Objectif : branches par la seconde couche UV et souffle des voitures, avec leurs interrupteurs.
- Fichiers de départ : `tools/unreal/rg_vegetation_import.py`, `import_content.py` (`object_pipelines` ~l.35, ~l.700), `rg_ground_materials.py`, `rg_grass.py`, `build_materials.py` (`MPC_RgWind`), le fichier C++ qui écrit la MPC.
- Contrôle obligatoire : journal d'import montrant au moins 2 canaux UV et un `bw` maximal > 0,9 sur un chêne et un palmier. UV perdue : corriger l'import, jamais contourner dans le matériau.
- Contrôles : `./tools/unreal/prepare.ps1` sans rien d'absent ; compilation.
- Critère de sortie : verts. — essai en jeu.
