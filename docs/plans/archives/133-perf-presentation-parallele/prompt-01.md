# Prompt 01 — Synchro avec la campagne

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-preuves.md](contrat-preuves.md) (critère 1).

- Objectif : amener la branche à l'état de `campagne/perf-affichage` (plans 128 et 129 intégrés) et vérifier que le code attendu est là. Aucun code écrit.
- Fichiers de départ : aucun ; `git`, `rg`.
- Étapes (dans le worktree, chemins absolus) :
  1. `git status --short` doit être vide. `git merge --no-ff campagne/perf-affichage` (message `merge: campagne/perf-affichage dans feature/perf-presentation-parallele`). « Already up to date » est valable. Conflit : seulement si c'est un fichier de `docs/plans/` ; tout autre conflit = `git merge --abort` puis `Bloqué (échec : conflit <fichiers>)`.
  2. Symboles attendus (recherche `rg -l`, chacun doit exister) : `RenderSchedule` dans `src/RacingGame.Host.Contract/` ; `MirrorCadence` dans `src/RacingGame.Host.Contract/HostRenderData.cs` ; `rg_host_render_setting_effective` dans `src/RacingGame.Host.Native/include/rg_host.h` ; `SmallSceneryMeters` dans `src/RacingGame.Host.Contract/` ; `Utf8TextCache` dans `src/clients/RacingGame.Client.Godot/` ; `TakeWorstProcessMs` dans `src/clients/RacingGame.Client.Godot/Track/GrassBlades.cs` ; `AllocationsHoteTests` dans `tests/RacingGame.Host.Tests/` ; `BackgroundWorker` dans `src/RacingGame.Host/Presentation/`. Un symbole absent : `Bloqué (information manquante : symboles absents <liste>, plans 128/129 non intégrés ?)`.
  3. `dotnet build RacingGame.sln -c Debug` : 0 erreur. `python -I tools/check_plans.py` : 0 erreur.
  4. Écrire `artifacts/perf-presentation/synchro.md` : hash de `HEAD` après fusion (c'est la référence « `<synchro>` » du plan), et pour chacun des plans 130, 131, 132 : intégré ou non (`git log --oneline --grep "plan 13[012]"`).
- Compte rendu : hash de synchro, plans 130 à 132 intégrés ou non, symboles tous présents. Ne pas lancer de test.
- Critère de sortie : critère 1 du contrat de preuves rempli. Le commit de fusion est le commit du prompt.
