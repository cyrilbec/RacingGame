# Prompt 28 — Hôtel de l'épingle : relevé et modèle

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-hotel.md](contrat-hotel.md), [contrat-bord.md](contrat-bord.md).

- Objectif : relever le bâtiment d'origine (emprise, hauteurs, étages, façades, autres matériaux dans l'emprise), puis générer l'objet `hotel_t7` avec ses trois niveaux. Rien n'est encore remplacé dans le circuit.
- Photos : `C:\Projets\RacingGame-ressources\references\sebring\hotel\`. Si elles ne correspondent pas au bâtiment relevé (forme, étages), le dire et rester fidèle à l'emprise du mod.
- Fichiers de départ : `tools/content/blender/trackside/build.py`, `build-trackside-library.ps1`, `content/trackside/assets.json`, `tools/content/glb_geometry.py`, `tools/content/trackside/place_objects.py` (lecture de l'état d'origine, ~271-312).
- Planches Blender : face piste, pignon, vue de trois quarts ; trois itérations au plus.
- Contrôles : test des budgets de triangles ; écart d'emprise p95 < 0,5 m avec l'original.
- Critère de sortie : planche regardée, GLB et emprise générés ; dimensions et triangles par niveau dans « Acquis ».
