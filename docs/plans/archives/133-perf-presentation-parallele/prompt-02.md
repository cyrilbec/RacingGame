# Prompt 02 — Mesure du coût de présentation et décision

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-conception.md](contrat-conception.md) (section B), [contrat-preuves.md](contrat-preuves.md) (critère 2).

- Objectif : chiffrer ce que les modules de présentation de l'hôte coûtent sur le fil principal, classer les modules, calculer `G` et trancher `go` ou `abandon`. Aucun code du jeu modifié.
- Fichiers de départ : `src/RacingGame.Host/Features/HostFeatures.cs` (`HostFeatures.All`), `src/RacingGame.Host/Features/HostFeatureEntry.cs`, `src/RacingGame.Host/GameHost.Tick.cs` (`GameHost.Tick`), `src/RacingGame.Host/Presentation/BackgroundWorker.cs`, `src/RacingGame.Physics.Headless/HoteBudgetScenarios.cs` (`HoteBudgetScenarios.Bench`), `tools/godot/perf-ablation.ps1`, `tools/godot/speedscope_top.py`, `tools/godot/nettrace_spikes.cs`. Plus la classe de chaque module (une par entrée), lue pour B1 à B4.
- Étapes (exclusif machine : `qwinsta` montre `>console`, aucun autre Godot ouvert, jamais en fermer un ; attente bornée de 10 min en arrière-plan, sinon `Bloqué (échec : machine occupée)`) :
  1. Noter la charge (`(Get-CimInstance Win32_Processor).LoadPercentage`) et les plans 130 à 132 intégrés (`artifacts/perf-presentation/synchro.md`).
  2. Banc : `./tools/test.ps1 -Palier bench -Only "hôte : coût par module"` ; relever moyenne et p99 (µs) de chaque module.
  3. Jeu : `./tools/godot/perf-ablation.ps1 -MainThread -Trace -Seconds 40` ; relever médiane de `FIL process` et de `FIL image` ; `python tools/godot/speedscope_top.py` sur le fichier `.speedscope.json` produit à côté de la trace (`artifacts/perf-ablation/`) : temps inclusif de `RacingGameRoot._Process`, de `GameHost.Tick` et de chaque `<Classe>.Publish`.
  4. Classer les modules (critères B1 à B4 du contrat), calculer `B`, `T`, `G_banc`, `G_trace`, `G` (formules du contrat) et trancher.
  5. Écrire `artifacts/perf-presentation/mesure.md` (tableau par module : `B`, `T`, classement et critère qui l'exclut ; les trois `G` ; charge ; plans 130 à 132 intégrés). Ajouter la section « perf-presentation-parallele » à `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (créé s'il manque). Ajouter à `docs/plans/133-perf-presentation-parallele/contexte.md` une section « Mesure (prompt 02) » : tableau et conclusion ; commit de ce seul fichier (`docs(plan 133): mesure de la présentation`).
  6. **Abandon** (`Conclusion : abandon` ou liste Worker vide) : réécrire dans `index.md` du plan les entrées 03 à 07 en `- [Prompt NN — <titre>](prompt-NN.md) — Abandonné — gain estimé < 1 ms` (sans « dépend de »), `python -I tools/check_plans.py` (0 erreur), commiter `index.md` avec `contexte.md`. Seule écriture d'index permise à un prompt, et seulement ici ; cas `go` : ne pas toucher l'index.
- Compte rendu (5 lignes) : `Statut : Fait`, `Conclusion : go` ou `Conclusion : abandon`, `G = … µs (banc …, trace …)`, `Modules Worker : <noms de HostFeatures.All>` (liste vide en cas d'abandon), lignes « Acquis ».
- Critère de sortie : critère 2 rempli ; `Fait` dans les deux cas.
