# Prompt 18 — Bibliothèque d'ambiance

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-bord.md](contrat-bord.md).

- Objectif : générer les objets `tent`, `canopy`, `chair`, `table`, `barbecue`, `flag_pole`, `brake_board`, `marshal_post`, `light_tower`, `screen` du contrat, avec niveaux et budgets ; drapeaux animés au vent par shader.
- Fichiers de départ : `tools/content/blender/trackside/build.py`, `build-trackside-library.ps1`, `content/trackside/assets.json`, `Track/TracksideField.cs`. Photos : `C:\Projets\RacingGame-ressources\references\sebring\`.
- Aucune marque réelle inventée sur les écrans et toiles : couleurs et chiffres seulement.
- Contrôles : planche Blender regardée (trois itérations au plus par objet) ; `verify_trackside.gd` ; test des budgets de triangles.
- Critère de sortie : triangles par niveau dans « Acquis » ; GLB listés pour `sync-assets.ps1 -Collect` après merge.
