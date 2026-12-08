# Prompt 08 — Outil de précalcul du champ acoustique

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-champ-acoustique.md](contrat-champ-acoustique.md).

- Objectif : `tools/content/acoustics/bake_acoustics.py <dossier du circuit>` écrit `acoustics.json` et `acoustics.bin` selon le contrat (sections « En-tête », « Couches », « Précalcul »). Python seul : pas de build .NET, parallélisable avec les prompts C#.
- Fichiers de départ : `tools/content/assetto_corsa/import_ac_track.py` (docstring l.1-17 ; `write_visual_glb` ~l.441 : repère et structure du `.glb` à relire à l'envers) ; `content/stages/README.md` (sections « Données d'une spéciale » ~l.11 et « Format physique v1 » ~l.263 : `route.json`, `obstacles.json`) ; `tools/content/trackside/README.md` (`trackside.json`, `dressing.json`). Ne pas ouvrir les `.glb` autrement que par l'outil ; numpy seul (déjà utilisé par `tools/content/`), pas de nouvelle dépendance.
- Mémoire : lire le `.glb` primitive par primitive (jusqu'à 946 Mo), sans charger tous les triangles en même temps.
- Structure : fonction pure `bake(triangles_iso, route_points, solids, cell_size) → couches` séparée de la lecture des fichiers.
- Tests `tools/content/acoustics/test_bake_acoustics.py` (unittest, scènes synthétiques sans `.glb`) : champ ouvert → open 255, cover 0 ; mur de 4 m à 5 m d'un côté → open ≈ (16 − 3 à 5)/16, meanDist 4,5-5,5 m, meanHeight 3,5-4 m ; canyon (deux murs à ±8 m) → open ≤ 0,3 ; pont (dalle à 6 m sur 12 m de long) → cover > 0,5 dessous, 0 à 20 m, coverHeight 6 ± 0,5 ; objet trackside « tyre » → material 3 ; écriture puis relecture de l'en-tête et des couches ; contrôle d'alignement qui échoue sur un maillage décalé de 5 m en z.
- Itération : `python -I -m unittest tools/content/acoustics/test_bake_acoustics.py`. Ne pas lancer sur les vrais circuits (prompt 09).
- Critère de sortie : tests verts ; Acquis : signature de la ligne de commande et repère retenu pour le `.glb`.
