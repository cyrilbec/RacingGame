# Prompt 07 — Arbres nus et palettes d'automne de Road Atlanta

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-contenu-saisons.md](contrat-contenu-saisons.md).

- Objectif : 12 variantes nues (`tulip_poplar`, `sweetgum`, `hickory`, `slender_oak`, v0 à v2), avec LOD et imposteurs, et les 5 palettes du plan 91 ; champ `bareVariants` dans `species.json`.
- Outils : `tools/content/blender/vegetation/build-vegetation.ps1` et `impostor.py` (ajout de l'état `bare`) ; sources de forme : `RacingGame-ressources\references\arbres\<essence>\` si présentes. Pas de longue boucle d'aperçus : l'utilisateur juge en jeu.
- Palettes : d'après des photos d'automne de référence citées dans `content/vegetation/README.md` ; dégradés générés par un script (`tools/content/blender/vegetation/make_palettes.py`).
- Imports dans les moteurs : aux prompts 08 et 09, pas ici.
- Scénarios : contrôle de la végétation existant (`python -I tools/content/check_vegetation_wind.py` et le contrôle `check_flore.py` s'il s'applique).
- Critère de sortie : fichiers produits, budgets de triangles des LOD identiques à ceux des variantes feuillues, à ±20 % près.
