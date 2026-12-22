# Prompt 01 — Ligne version 2, empreintes et révisions

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-fichiers.md](contrat-fichiers.md).

- Objectif et périmètre : § 1, 3, 4 et 5 du contrat, sans rien brancher dans le jeu. `LearnedLine` passe en version 2 avec `Limit` et `LimitVerdict` ; `LimitLine`, `LimitCorridor`, `LimitFingerprint`, `LimitRevisions` et le test de garde des révisions sont créés.
- Fichiers de départ : `src/RacingGame.AI/LearnedLine.cs` (`LearnedLine`), `src/RacingGame.AI/LearnedLineFile.cs` (`LearnedLineFile.Check`, `LearnedLineJsonContext`), `src/RacingGame.AI/DrivableCorridor.cs` (`CorridorOptions`), `src/RacingGame.AI/TrackLimits.cs` (`CarHalfWidthMeters`), `src/RacingGame.AI/Limit/LimitProfile.cs` (`LimitUse`), `src/RacingGame.AI/Limit/LimitTuning.cs`, `tests/RacingGame.AI.Tests/Ia/LearnedLineTests.cs`, `tests/RacingGame.AI.Tests/Ia/LignesApprisesTests.cs`.
- Tests, écrits d'abord, dans `tests/RacingGame.AI.Tests/Ia/LimitLineTests.cs` :
  - aller-retour exact d'une ligne avec bloc `limit` ; un fichier livré de version 1 se lit, `Limit` nul, `Check` inchangé ;
  - chaque `LimitStatus` du § 5, dans l'ordre du contrat, une altération à la fois ;
  - **révision** : `Probe`, `Optimizer` et `Pilot` différentes, une par une, donnent `StaleRevision` ;
  - `Physics` : insensible à un blanc et à `dashboardDisplay`, sensible à une valeur de `physics` ;
  - `Course` : change quand `MaxCurbHeightMeters` ou une borne change ; égale pour deux couloirs bâtis pareil ;
  - un JSON tronqué lève seulement les exceptions que `AiLineSource` rattrape déjà.
- Dans `LignesApprisesTests`, l'assertion de version devient « 1 ou 2 ». Rien d'autre n'y change.
- Test de garde : `LimitRevisionTests` et son fichier de données (§ 4), avec les sources qui existent déjà. Prouver qu'il échoue en altérant une empreinte enregistrée, puis la rétablir.
- Aucune règle ni valeur du pilote ne change.
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only LimitLine` ; `-Palier unit -Only LearnedLine` ; `-Palier unit -Only LignesApprises` ; `-Palier architecture -Only LimitRevision`.
- Critère de sortie : ces tests passent ; les fichiers de lignes livrés ne sont pas modifiés.
