# Prompt 01 — Inventaire des retraits

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-retraits.md](contrat-retraits.md).

- **Objectif** : produire `controles-avant.txt` et `retraits.md` dans le dossier du plan, au format du contrat. Ce prompt ne modifie aucun code.
- **Point de départ** : la section « Nettoyage » de `docs/plans/archives/cadrage-refonte-tests.md`. Vérifier chaque candidat, puis compléter la liste :
  - types jamais cités hors de leur fichier dans `src/RacingGame.Physics.Headless` (recherche par nom de type sur tout le projet) ;
  - scénarios `*Scenarios` dont aucune méthode publique n'est appelée depuis `Program.cs`, `Registres/` ou un registre délégué (`PhysiqueModeleScenarios.Register`, `ParcCouverture`, `ParcIndyCar`, `ComponentCharacterizationScenarios.Variants`) ;
  - double appel de `FfbPhysicsChecks.Register` dans `Program.cs`. Le premier sert à `--ffb-trace` : classer `garder` si les deux appels sont exclusifs, `doublon` sinon ;
  - libellés de `controles-avant.txt` qui contiennent « Imola », « ancien », « anciennes » ou « à réécrire » ;
  - contrôles derrière `RG_TRACKSIDE_STUDY` ;
  - `CalibrationTargetScenarios.Invariants` (non enregistré) : action `rebrancher` ;
  - erreurs actuelles de `python -I tools/check_docs.py` ;
  - fichiers de `testdata/`, `targets/`, `variants/`, `replays/` et `fingerprints/` dont le nom n'apparaît dans aucun `.cs`, `.ps1` ou `.py` ;
  - `tools/godot/verify_trackside_geometry.gd` et `verify_water_film.gd` ;
  - tests Python : `python -I -m pytest tools -q -rfE`, avec un délai de commande de 10 minutes, avec une ligne par fichier en échec et la raison ;
  - `AcousticFieldScenarios` (dossier temporaire).
- **Commandes** :
  - `RG_LIST=1 dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles`, puis la même avec `--bench` ;
  - aucun contrôle exécuté, aucune suite.
- **Critère de sortie** :
  - les deux fichiers existent, `retraits.md` commence par `Validé : non` ;
  - chaque ligne a sa preuve ;
  - le compte rendu donne le nombre de lignes par catégorie et par action ;
  - commit `docs(plan 125): inventaire des retraits`.
- **Fin** : le compte rendu demande à l'utilisateur de relire `retraits.md` et d'y écrire `Validé : oui`.
