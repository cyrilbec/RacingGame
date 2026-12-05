# Prompt 22 — Pin des marais

Modèle : Sonnet, thinking medium

- Objectif : essence `slash_pine` (Pinus elliottii) : fût droit nu, houppier haut et clair, bouquets de longues aiguilles ; au besoin un `kind` conifère dans `build.py` (le plus petit ajout au socle feuillu).
- Fichiers de départ : `tools/content/blender/vegetation/` (`hd_tree.py`, `hd_textures.py`, `build.py`, `impostor.py`), `content/vegetation/species.json`.
- Les essences existantes se reconstruisent à l'identique (ne pas les relancer si le socle ne change pas pour elles).
- Contrôles : planche Blender (trois itérations au plus), `build-vegetation.ps1 -Species slash_pine`, import, `verify-vegetation.ps1`.
- Critère de sortie : planche ; triangles par niveau dans « Acquis ».
