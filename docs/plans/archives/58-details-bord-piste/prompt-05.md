# Prompt 05 — Vibreurs visibles dans le GLB

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-profil.md](contrat-profil.md), [contrat-glb.md](contrat-glb.md).

- Objectif : `glb_edit.py`, la génération des vibreurs et `tools/content/build-trackside.ps1`.
- Fichiers de départ : `tools/content/road_uv/bake_road_uv.py` (classes de lecture et d'écriture, `restore` ~170, `bake` ~204), `tools/content/bake-road-uv.ps1`, `tools/content/glb_geometry.py`.
- `build_kerbs.py` (prompt 04) lit désormais l'état d'origine ; sur un GLB déjà modifié, il redonne le même `kerbs.json` (à contrôler).
- Détails des blocs : joint creusé de 3 mm sur 1 cm tous les 1,2 m selon s (visuel seul).
- Tests (`tools/content/trackside/test_glb_edit.py`, petit GLB synthétique) : restauration = JSON glTF d'origine ; deux applications = mêmes octets ; fonction de profil Python = valeurs ponctuelles du contrat ; chaîne avec un `roadUvBake` préexistant.
- Contrôles : `build-trackside.ps1 -Stage sebring` deux fois (même taille de GLB) ; `-Restore` puis réapplication ; `capture-track-render.ps1 -Tag bord-vibreurs -Stage sebring -State sec -Compare bord-avant`, puis regarder la planche : dents visibles, pas de trou, pas de scintillement entre surfaces superposées, peinture cohérente, gomme présente.
- Ne jamais passer `-Store` (worktree).
- Critère de sortie : planche satisfaisante (la décrire en une phrase), triangles ajoutés et retirés et durée de la chaîne dans « Acquis ».
