# Prompt 01 — Inventaire des restes, catalogue de courses et correctifs

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-inventaire.md](contrat-inventaire.md).

- **Objectif** : produire `controles-avant.txt`, `inventaire-restes.tsv`, `courses.md` et `correctifs.tsv` du contrat. Aucune modification de code.
- Fichiers de départ : `docs/plans/archives/126-refonte-tests-unitaires/inventaire.tsv` (lignes `reste`), `src/RacingGame.Physics.Headless/Registres/*Checks.cs` (méthodes `Register`), `src/RacingGame.Physics.Headless/Bench/` (`CostBench`, `RealtimeBench`, `FfbRateBench`, `PilotAxisDelayBench`), `src/RacingGame.Physics.Headless/gel.txt`, `src/RacingGame.Physics.Headless/GardeFousScenarios.cs` (`GardeFousScenarios.Verify`), `src/RacingGame.Harness/SolverFingerprintScenarios.cs` (`SolverFingerprintScenarios.Maneuvers`). Le sous-agent ne cherche rien d'autre, sauf `git log`.
- **Étapes** :
  1. build Release de `RacingGame.Physics.Headless`, puis `RG_LIST=1` de la suite et `RG_LIST=1` avec `--bench` : lister seulement, aucun contrôle exécuté ; sortie dans `controles-avant.txt`.
  2. `inventaire-restes.tsv` : une ligne par site, toutes les colonnes ; un script `inventaire-restes.py` (relançable avec `python -I`) est permis, les cas tranchés à la lecture vont dans `note`.
  3. `courses.md` : au plus 20 courses, regroupant les sites `course:` par domaine et par véhicule ; chaque site `course:<id>` pointe une ligne du catalogue.
  4. `correctifs.tsv` : `git log origin/main --no-merges -i --grep='^fix'` filtré comme le contrat, au moins 14 lignes ; `rejouable` provisoire `oui` (le prompt 09 tranche).
- **Contrôles** : somme de `labels` = nombre de lignes de `controles-avant.txt` ; aucune ligne sans `cible` ; bornes de `courses.md` respectées (courses ≤ 20, lots A et B ≤ 10 chacun, durée totale ≤ 900 s) ; `python -I tools/check_plans.py`.
- **Ne pas** : lancer un contrôle de la suite, `verify*.ps1`, un build de `tests/`, ni choisir de tolérances.
- **Critère de sortie** : commit `docs(plan 127): inventaire des restes, catalogue de courses et correctifs`. Acquis : nombre de sites par cible, nombre de courses par lot, nombre de correctifs candidats, nombre de libellés de `controles-avant.txt` (suite et banc).
