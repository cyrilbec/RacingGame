# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- **Docs** :
  - `src/RacingGame.Physics.Headless/README.md` : nombre de contrôles et de bancs d'après `RG_LIST=1` ; retrait des sections d'outils déplacés, remplacées par un renvoi à `src/RacingGame.DevTools` ;
  - créer `src/RacingGame.DevTools/README.md`, avec une ligne par drapeau reprise du README de Headless, et `src/RacingGame.Harness/README.md` (rôle, règle de placement) ;
  - `docs/ARCHITECTURE.md` : les deux projets dans la liste des projets, catégorie outils ;
  - `tools/README.md` : chemins à jour ;
  - `AGENTS.md`, section « Lecture » : ajouter `tests/` aux dossiers de code utile.
- **Contrôles ciblés du chantier** :
  - build Release de Harness, DevTools et Headless ;
  - `./tools/test.ps1 -Palier docs,python` ;
  - `./tools/test.ps1 -Palier headless -Only "gel :|calibrage : bandes bloquantes|contrat des véhicules"` ;
  - `dotnet <dll DevTools> --replay-info <un fichier de replays/>` ;
  - `./tools/rg-only-from-diff.ps1 -Check`.

  Ni la suite complète ni `verify.ps1` (refus de l'utilisateur du 2026-12-15).
- **Fiche de cadrage** : `docs/plans/archives/cadrage-refonte-tests.md` reçoit une ligne « Plan 1 terminé (plan 125) » dans « Découpage en trois plans ».
- **Archivage** :
  - tous les prompts sont `Fait` ;
  - `git mv docs/plans/125-refonte-tests-nettoyage docs/plans/archives/`, puis correction des liens qui citent le dossier ;
  - `python -I tools/check_plans.py` ;
  - commit `docs(plan 125): finalisation et archivage`.
- **Compte rendu** : ce qui reste à vérifier par l'utilisateur. D'abord la suite complète et une passe Godot complète par `./tools/test.ps1 -Palier tout`, avec son accord. Puis l'outil `--build-rubber-map` sur un circuit de test.
