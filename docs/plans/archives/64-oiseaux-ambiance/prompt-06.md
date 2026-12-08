# Prompt 06 — Modèles Blender des oiseaux de Sebring

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-donnees.md](contrat-donnees.md), [contrat-rendu.md](contrat-rendu.md).

- Objectif : `tools/content/wildlife/blender/` (`build.py`, `species/<id>.py`, `build-wildlife.ps1 [-Species]`) ; produit `<id>.glb`, `rig.json`, `SOURCES.md` pour white_ibis, cattle_egret, grackle, turkey_vulture. Silhouettes et couleurs reconnaissables (ibis blanc, bec rouge courbé ; aigrette blanche, bec jaune ; quiscale noir à longue queue ; vautour brun-noir, tête rouge), textures procédurales.
- Maillage des ailes : au moins 4 segments par aile dans l'envergure en lod0, pour la déformation.
- Fichiers de départ : `tools/content/blender/trackside/ambiance.py` et `build.py` (géométrie, textures, budgets, export), `build-vegetation.ps1` (chemin de Blender ~15). Ne rien modifier hors du dossier `wildlife`.
- Contrôles : script relisant chaque GLB (nœuds, triangles, axes, envergure à 2 %), sortie non nulle si budget dépassé. Aucune planche, aucune image ouverte.
- Critère de sortie : quatre espèces dans les budgets ; une espèce nouvelle ne demande qu'un fichier `species/<id>.py`.
