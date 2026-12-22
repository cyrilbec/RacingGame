# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- **Contrôles**, à lancer une fois chacun :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference` ;
  - `-Palier bench -Only RealtimeAdversaire` puis `-Only RealtimeBench`, pour vérifier qu'aucun `AVERT` n'apparaît à 1 000 et 2 000 Hz avec 31 IA. Un `AVERT` se confirme au repos avant d'être signalé.
  - Pas de `verify.ps1`, de `verify-quick.ps1` ni de `-Palier tout`.
- **Documentation.**
  - `src/RacingGame.AI/README.md` : ligne apprise, `LearnedLine`, style, niveau, personnalités, pluie. Retirer la phrase qui dit que l'hôte câble l'IA au centre à 0,8.
  - `src/RacingGame.Host/README.md` : `AiLevel`, `AiLineCacheDirectory`, et les IA locales qui passent par `AiRoster`.
  - `src/RacingGame.Race.Server/README.md` : `AiLineSource`, `AiRoster`, `DriverCapabilityProbe`.
  - `src/RacingGame.DevTools/README.md` : commandes `--ai-lines` et `--ai-rhythm-report`.
  - `docs/ARCHITECTURE.md` : une ligne dans la section du serveur de course.
  - `docs/plans/etudes/cadrage-ia-course.md` : ligne « Plan 1 » vers l'archive, avec les chiffres clés des Acquis.
- **Archivage.**
  - `git mv docs/plans/141-ia-rythme docs/plans/archives/`.
  - Liens relatifs corrigés (`../etudes/` devient `../../etudes/`).
  - `python -I tools/check_plans.py` sans erreur, puis commit.
- **Critère de sortie.**
  - Contrôles passés. Les échecs préexistants sont signalés comme tels, notamment `RollbackTests.NoAllocationInTheStep`, qui dépend de l'environnement.
  - Docs à jour et plan archivé.
