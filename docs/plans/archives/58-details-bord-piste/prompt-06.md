# Prompt 06 — Bibliothèque d'objets de bord de piste

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-objets.md](contrat-objets.md).

- Objectif : `tools/content/blender/trackside/build.py` et `build-trackside-library.ps1` génèrent les quatre objets dans `content/trackside/` avec `assets.json` et `SOURCES.md`.
- Modèle à suivre : `tools/content/blender/vegetation/build-vegetation.ps1` et `common.py` (Blender 5.3 sans interface, `RACINGGAME_BLENDER`, budgets de niveaux imposés). Le serveur MCP Blender n'est pas utilisé.
- Détail attendu : pneu avec flancs, rainures et sangle de maintien sur LOD0, normale et rugosité ; lisse à profil double onde réel, boulons et recouvrement ; poteaux avec plaque et attaches. Salissures et rouille discrètes.
- Textures : CC0 seulement (Poly Haven, ambientCG), téléchargées dans un dossier neuf vide hors du dépôt ; ne jamais exécuter un script depuis ce dossier. Pas de source convenable : textures procédurales cuites.
- Rangement : GLB hors git (`*.glb`) ; `./tools/content/sync-assets.ps1 -Collect` pour ces fichiers nouveaux ; textures et JSON dans git, comme `content/vegetation/`.
- Contrôle : script de rendu d'une planche des quatre objets à 2 m (LOD0) et 40 m (LOD1) dans `captures/` ; la regarder et corriger.
- Critère de sortie : deux générations successives donnent les mêmes comptes ; triangles par niveau et sources dans « Acquis ».
