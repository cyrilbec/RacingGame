# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : aucun.

- **Objectif** : documentation générale, contrôles d'ensemble, préparation de l'essai en jeu et archivage. Aucune nouvelle fonctionnalité ; une correction de code délicate passe par l'escalade de l'orchestrateur.
- **Documentation** :
  - `docs/ARCHITECTURE.md` : transport simulé, horloge, prédiction, rollback du joueur, contacts entre humains ;
  - `src/RacingGame.Session/README.md` (rollback, prédiction) et `src/RacingGame.Host/README.md` (options `session.netLatencyMs`, `session.netLossPercent`) ;
  - fiche [cadrage](../../etudes/cadrage-multijoueur-unifie.md) : ligne « Plan 3 » vers ce plan archivé, découpage en 3a et 3b (voir `contexte.md`), chiffres de la prédiction, de l'horloge et du banc de rollback.
- **Contrôles**, chacun lancé une fois :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference` ;
  - `-Palier e2e` ;
  - le banc, machine au repos et session `Console` : `-Palier bench -Only RealtimeAdversaire`, `-Only RealtimeBench` et `-Only RollbackBench` ; signaler tout `AVERT`.
- **Essai en jeu**, à préparer sans le lancer : `dotnet run --project src/RacingGame.Launcher` depuis le worktree ; Sebring, `porsche_992_gt3_cup`, 8 adversaires, `session.netLatencyMs` = 100, `session.netLossPercent` = 2 :
  - les IA roulent sans saut ni saccade visibles, y compris en sortie de virage ;
  - pousser une IA par l'arrière, la percuter sur le côté en courbe : ni rebond, ni accrochage, ni téléportation ;
  - les mêmes manœuvres à 0 ms et 0 % : comportement du plan 2.
- **Archivage** : `python -I tools/check_plans.py` sans erreur ; `git mv` du dossier vers `docs/plans/archives/` ; liens corrigés, dont la ligne « Plan 3 » de la fiche ; commit.
- **Critère de sortie** : les contrôles passent ; les vérifications non faites (essai en jeu, banc si la machine n'était pas au repos) sont listées dans le compte rendu.