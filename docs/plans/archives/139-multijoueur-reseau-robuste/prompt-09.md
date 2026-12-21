# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : aucun.

- **Objectif** : documentation générale, contrôles d'ensemble, préparation de l'essai en jeu et archivage. Aucune nouvelle fonctionnalité ; une correction de code délicate passe par l'escalade de l'orchestrateur.
- **Documentation** :
  - `docs/ARCHITECTURE.md` : mode réseau (piste du serveur, charges utiles), pipeline, poignée de main et jeton, robustesse, vraisemblance ;
  - `src/RacingGame.Host/README.md` (option `session.aiPipeline`) ;
  - fiche [cadrage](../../etudes/cadrage-multijoueur-unifie.md) : ligne « Plan 3 » vers les plans 138 et 139 archivés, résultat du banc du pipeline, phase A terminée, ce qui reste au plan 4.
- **Contrôles**, chacun lancé une fois :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference` ;
  - `-Palier e2e` ;
  - le banc, machine au repos et session `Console` : `-Palier bench -Only RealtimeAdversaire`, `-Only RealtimeBench` et `-Only RollbackBench` ; signaler tout `AVERT`.
- **Essai en jeu**, à préparer sans le lancer : `dotnet run --project src/RacingGame.Launcher` depuis le worktree ; Sebring sous la pluie, gomme activée, `porsche_992_gt3_cup` :
  - 8 adversaires, `session.netLatencyMs` = 100 : eau et gomme se comportent comme en solo (traces, éclaboussures, adhérence) ;
  - 31 adversaires, `session.aiPipeline` activé : aucune saccade, IA identiques au mode habituel.
- **Archivage** : `python -I tools/check_plans.py` sans erreur ; `git mv` du dossier vers `docs/plans/archives/` ; liens corrigés, dont la ligne « Plan 3 » de la fiche ; commit.
- **Critère de sortie** : les contrôles passent ; les vérifications non faites (essai en jeu, banc si la machine n'était pas au repos) sont listées dans le compte rendu.