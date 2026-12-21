# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- **Objectif** : documentation générale, contrôles d'ensemble, préparation de l'essai en jeu et archivage. Aucune nouvelle fonctionnalité ; une correction de code délicate passe par l'escalade de l'orchestrateur.
- **Documentation** :
  - `docs/ARCHITECTURE.md` : directeur de course (phases, classement par `StandingsMessage`), fantôme dans l'hôte ;
  - `src/RacingGame.Host/README.md` (options `session.raceLaps`, `session.ghost`, `hud.standings`) et `src/RacingGame.Launcher/README.md` (page Partie) ;
  - fiche [cadrage](../../etudes/cadrage-multijoueur-unifie.md) : ligne « Plan 2 » vers ce plan archivé, mode en pipeline reporté au plan 3 (voir `contexte.md`).
- **Contrôles**, chacun lancé une fois :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference` ;
  - `-Palier e2e` ;
  - le banc, machine au repos et session `Console` : `-Palier bench -Only RealtimeAdversaire` et `-Only RealtimeBench` ; signaler tout `AVERT`.
- **Essai en jeu**, à préparer sans le lancer : `dotnet run --project src/RacingGame.Launcher` depuis le worktree ; Sebring, `porsche_992_gt3_cup`, 8 adversaires, 3 tours :
  - feux puis départ, aucune IA ne part avant l'extinction ; démarrer avant l'extinction donne « PÉNALITÉ +5 s — départ anticipé » ;
  - position, tour et écart à jour ; tour du classement masquable par l'option ;
  - 4 roues dans l'herbe 0,5 s : avertissement 1/3 ; drapeau jaune derrière une IA arrêtée ; drapeau bleu quand le leader arrive derrière ;
  - damier, arrivée et position finale ;
  - contre-la-montre de deux tours (0 adversaire, 0 tour) : le fantôme du premier tour apparaît, translucide, au second ; même essai sous Unreal.
- **Archivage** : `python -I tools/check_plans.py` sans erreur ; `git mv` du dossier vers `docs/plans/archives/` ; liens corrigés, dont la ligne « Plan 2 » de la fiche ; commit.
- **Critère de sortie** : les contrôles passent ; les vérifications non faites (essai en jeu, mesure 5 sous Linux, banc si la machine n'était pas au repos) sont listées dans le compte rendu.
