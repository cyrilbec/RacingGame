# Prompt 01 — Extraction des arbres de Sebring

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vegetation-json.md](contrat-vegetation-json.md).

- Préalable :
  - si `main` contient `docs/plans/archives/37-rendu-piste/` et `src/RacingGame.Client/Assembly/RenderQualitySettings.cs` mais pas cette branche : `git merge --no-ff main`, l'arbre devant être propre avant ;
  - si `main` ne les contient pas : `Bloqué (plan 37 non fusionné)`, sans rien faire d'autre.
- Objectif : écrire `vegetation.json` pour Sebring à partir des cartes d'arbres du GLB, selon le contrat.
- Fichiers de départ :
  - `tools/glb_geometry.py` (`GlbGeometry`, l.~10) ;
  - `tools/assetto_corsa/test_import_ac_track.py` (`glb_json` l.~57, modèle de lecture et de test) ;
  - `src/RacingGame.Client/stages/sebring/{stage.json, route.json, sebring.glb}` (GLB jamais lu en entier ni affiché).
- Tests d'abord, dans `tools/assetto_corsa/test_extract_card_trees.py` (unittest, GLB synthétique écrit par le test) :
  - 3 feuillus de 2 cartes croisées, avec des UV correspondant à `live_oak`, `laurel_oak` et `slender_oak`, plus 1 palmier en cartes et 1 tronc `PALMTREEBARK_1` ;
  - une bande d'asphalte le long d'un axe `route.json` droit (ISO) et un `stage.json` avec `rubber.halfWidthMeters = 12` ;
  - attendus : essences, pied (`min y − 0,2`), `rMaxM` selon la formule, un arbre à `d < 12` retiré, un feuillu basculé en `slender_oak`, deux exécutions identiques à l'octet, et une erreur (code ≠ 0, aucun fichier) si l'axe est inversé (x ↔ y).
- Implémenter `tools/assetto_corsa/extract_card_trees.py` et `tools/assetto_corsa/vegetation/sebring.json`.
- Exécution sur Sebring, avec `--report artifacts/vegetation/sebring-extraction.json --sheet artifacts/vegetation/sebring-atlas.png` :
  - regarder la planche. Une case mal classée se corrige par les seuils de la configuration ; relancer, puis noter les seuils finaux ;
  - attendu : ≈ 3 470 arbres, ≈ 68 palmiers, contrôle d'asphalte < 8 m.
- Vues de capture : ajouter `arbres` et `arbres-loin` pour Sebring dans `tools/capture_track_views.json`.
  - `arbres` : `station` = abscisse (pas de 10 m) qui maximise le nombre d'arbres situés à 15-60 m de l'axe dans une fenêtre de ±50 m ; `offset` 0, `height` 1,1, `lookAhead` 40, `pitchDeg` 0 ;
  - `arbres-loin` : même `station`, `height` 3, `lookAhead` 400.
- Captures de référence :
  - `./tools/capture-track-render.ps1 -Tag 39-reference -Stage sebring -State sec` ;
  - puis `-Tag 39-reference-ultra -Quality Ultra`, avec les mêmes options.
- Scénarios d'itération : `python -m unittest test_extract_card_trees` dans `tools/assetto_corsa`. Fin de prompt : unittest complet de `tools/assetto_corsa`, puis headless complet (`AGENTS.md`).
- Critère de sortie : tests verts, `vegetation.json` commité, rapport, planche, vues, `gpu.txt` de référence.
- Acquis à proposer :
  - nombre d'arbres par essence, nombre retiré et nombre basculé ;
  - seuils finaux ;
  - `station` des vues ;
  - `gpu_ms` de référence en Haut et en Ultra.
