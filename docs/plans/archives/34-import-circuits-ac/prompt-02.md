# Prompt 02 — Mini-mod synthétique et tests de l'import

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-fixture.md](contrat-fixture.md), [contrat-rapport.md](contrat-rapport.md).

- Objectif : écrire `tools/assetto_corsa/ac_track_fixture.py` et `tools/assetto_corsa/test_import_ac_track.py` exactement selon le contrat. Tests d'abord : ceux qui portent sur `--report`, les clés inconnues ou écartées et la rotation **doivent échouer** à ce stade ; ne pas modifier l'outil pour les faire passer.
- Fichiers de départ : `tools/assetto_corsa/kn5.py` (`Kn5` ~68, `_parse` ~96, `_node` ~133, `walk` ~165 : écrire l'inverse exact) ; `tools/assetto_corsa/import_ac_track.py` (`ai_line` ~205 pour le format `.ai`, `find_layout` ~92, `model_files` ~111, `main` ~460) ; `tools/assetto_corsa/test_import_ac_car.py` comme modèle de style unittest. Ne rien lire d'autre.
- Interdit : modifier `import_ac_track.py`, `ac_visual.py`, `kn5.py`.
- Lancer : `python -I -m unittest discover -s tools/assetto_corsa -p "test_import_ac_track.py" -v`. Durée visée < 60 s pour toute la suite.
- Un test qui échoue pour une autre raison que l'absence de `--report` ou des avertissements du contrat (par exemple `test_instances` ou `test_loop_timing`) : vérifier d'abord le mini-mod (relecture par `Kn5`, sens des faces) ; si le mini-mod est conforme, c'est un défaut de l'outil, à noter dans les « Acquis » pour le prompt 03, sans toucher l'outil.
- Validation : seulement ces tests et `python -I tools/check_plans.py` (aucun code du jeu modifié).
- Critère de sortie : `test_kn5_roundtrip`, `test_layouts` et `test_missing_ai` passent ; la liste exacte des tests en échec et leur cause tient dans les « Acquis ». Commit des deux fichiers.
