# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : aucun.

- **Objectif** : documentation générale, contrôles d'ensemble, préparation de l'essai en jeu et archivage. Aucune nouvelle fonctionnalité ; une correction de code délicate passe par l'escalade de l'orchestrateur.
- **Documentation** :
  - `docs/ARCHITECTURE.md` : catégorie `transport`, `RacingGame.Race.Udp`, `RacingGame.Race.Dedicated`, fil et signature, héberger et rejoindre, vérification des tours ;
  - `src/RacingGame.Host/README.md` : options `session.multiplayer`, `session.joinCode`, `session.hostPort`, `session.connectionCode` ;
  - `src/RacingGame.Race.Dedicated/README.md` : `server.json` commenté, lancement Windows et Linux (`dotnet run --project src/RacingGame.Race.Dedicated -c Release -- server.json`), pare-feu (port UDP à ouvrir) ;
  - fiche [cadrage](../../etudes/cadrage-multijoueur-unifie.md) : ligne « Plan 4 » vers ce plan archivé, débit mesuré, ce qui reste au plan 5 (réduction du débit, session imposée par le serveur, mesure 5 sous Linux et seuils du mode `Tolerance`).
- **Contrôles**, chacun lancé une fois :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference` ;
  - `-Palier e2e` ;
  - le banc, machine au repos et session `Console` : `-Palier bench -Only RealtimeBench`, `-Only RealtimeAdversaire`, `-Only RollbackBench` ; signaler tout `AVERT` ;
  - `dotnet build src/RacingGame.Race.Dedicated -c Release -r linux-x64`.
- **Essai en jeu**, à préparer sans le lancer (utilisateur, deux PC sur le réseau local, `dotnet run --project src/RacingGame.Launcher` depuis le worktree sur chacun) :
  - PC 1 « Héberger », Sebring, `porsche_992_gt3_cup`, 14 adversaires, 10 tours ; autoriser le jeu dans le pare-feu Windows à la première écoute ; noter le code de connexion ;
  - PC 2 « Rejoindre » avec le code, même circuit et mêmes conditions ;
  - contact roue contre roue entre les deux humains : cohérent sur les deux écrans, sans rebond ni saut du volant ;
  - débrancher le réseau du PC 2 pendant 10 s puis le rebrancher : la course continue, PC 2 revient avec ses tours ;
  - refaire avec le serveur dédié lancé seul sur le PC 1 (`server.json` d'exemple) et les deux PC en « Rejoindre » ;
  - en fin de course : tours vérifiés affichés pour les deux humains.
- **Archivage** : `python -I tools/check_plans.py` sans erreur ; `git mv` du dossier vers `docs/plans/archives/` ; liens corrigés, dont la ligne « Plan 4 » de la fiche ; commit.
- **Critère de sortie** : les contrôles passent ; les vérifications non faites (essai sur deux PC, Linux, banc si la machine n'était pas au repos) sont listées dans le compte rendu.
