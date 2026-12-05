# Prompt 01 — Options d'import et listes de circuits

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-import.md](contrat-import.md).

- Objectif : ajouter les deux options de l'importeur, créer `surface-maps/daytona.json`, et faire accepter `daytona` aux outils qui n'acceptent qu'Imola et Sebring. Aucun import réel ici.
- Fichiers de départ : `tools/content/assetto_corsa/import_ac_track.py` (`model_files` ~112, `main` ~475, écriture de `stage.json` ~579) ; `import-ac-track.ps1` (`param` ~14, étape « import » ~97) ; `test_import_ac_track.py` et `ac_track_fixture.py` (mini-mod).
- Tests ajoutés dans `test_import_ac_track.py` : un `.kn5` exclu n'apporte ni face de contact ni maillage visuel ; sans `--tire-follows-slope` la clé est absente, avec elle vaut `true`.
- Listes (ajouter `daytona`, nom affiché « Daytona ») : `tools/godot/bake-far-height.ps1` (`ValidateSet` ~2), `bake_far_height.gd` (`STAGE_NAMES` ~10), `capture-track-render.ps1` (`ValidateSet` ~4, liste `tous` ~20), `capture_track_render.gd` (`STAGE_NAMES` ~12). Les vues de capture viennent au prompt 08.
- Documentation : deux lignes dans le tableau des paramètres de `docs/import-circuit-assetto-corsa.md` (~22) ; mentions « imola_2024|sebring » de `tools/README.md` ~50-52 et du guide ~54.
- Scénarios d'itération : aucun headless ; `python -I -m unittest discover -s tools/content/assetto_corsa -p test_import_ac_track.py`.
- Critère de sortie : tests Python verts.
