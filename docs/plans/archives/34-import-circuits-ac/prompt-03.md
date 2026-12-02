# Prompt 03 — Rapport, avertissements et instances dans l'outil

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-fixture.md](contrat-fixture.md), [contrat-rapport.md](contrat-rapport.md).

- Objectif : faire passer tous les tests de `tools/assetto_corsa/test_import_ac_track.py`, puis les brancher dans `tools/verify.ps1`.
- Fichiers de départ : `tools/assetto_corsa/import_ac_track.py` : `Report` ~75, `model_files` ~111 (lire `ROTATION`, avertir si différente de `0,0,0`), `keep_physical` ~157 (noter les clés écartées), `collect_geometry` ~163 (le dictionnaire `unknown` n'est jamais rempli : appeler `classify` avec lui pour chaque pièce), `main` ~460 (`--report`, chronométrage `time.perf_counter()`, comptes déjà calculés `counts`). Si `test_instances` échoue : `tools/assetto_corsa/ac_visual.py` `export_textured_glb` ~291 (un jeu de nœuds par entrée de `models`, même fichier répété).
- Interdit : modifier `ac_track_fixture.py`, `test_import_ac_track.py` ou leurs valeurs ; une attente fausse = `Bloqué (échec : <test>, <raison>)`.
- Ne pas changer le contenu des fichiers produits pour un mod sans clé inconnue ni rotation (même `terrain.bin`, `route.json`, `stage.json`, `obstacles.json` qu'avant) : seuls s'ajoutent le rapport et les avertissements.
- `tools/verify.ps1` : juste après l'appel `check_docs.py` (~l.120), ajouter `Invoke-Checked python @('-I', '-m', 'unittest', 'discover', '-s', 'tools/assetto_corsa', '-p', 'test_import_ac_track.py')`.
- Validation : les tests du fichier, puis `./tools/verify-quick.ps1 -HeadlessOnly`.
- Critère de sortie : tous les tests passent ; « Acquis » cite les fonctions ajoutées ou modifiées.
