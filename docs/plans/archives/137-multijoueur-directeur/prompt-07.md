# Prompt 07 — Fantôme : trace, fichier et lecture dans l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-fantome.md](contrat-fantome.md) (sections « Activation », « Trace », « Lecture », « Fichier »).

- **Objectif** : en contre-la-montre, l'hôte enregistre la trace de chaque tour, garde la meilleure, l'écrit sur disque, la recharge à la composition et calcule à chaque `Tick` la pose interpolée du fantôme (sans encore la publier dans `FrameView` : prompt 08).
- **Fichiers de départ** :
  - `src/RacingGame.Host/OpponentPublisher.cs` (`Fill`, conversion d'une `OpponentState` en `OpponentView`, `blend`) ;
  - `src/RacingGame.Session/OpponentState.cs` (`From(in VehicleFrame)`) ; `src/RacingGame.Session/StageTiming.cs` (`StageStatus`) ;
  - `src/RacingGame.Host/Features/HostFeatures.cs` (`CreateOpponents`, enregistrement des fonctions de l'hôte) ;
  - `src/RacingGame.Host/GameHost.Recording.cs` (`ReplayDirectory`, empreintes du replay) ;
  - `src/RacingGame.Host/Options/OptionCatalog.Session.cs`, `SessionRequest`, `HostOptionsMapping`, `HostOptions`, `src/RacingGame.Launcher/OptionHelp.cs`.
- **Tests** : `tests/RacingGame.Host.Tests/GhostLapTests.cs`, liste du contrat (aller-retour, refus, tour plus lent, interpolation, 0 octet par `Tick`).
- **Règles** : aucune allocation par `Tick` hors de l'écriture du fichier ; écriture hors du thread de simulation ; la simulation ne change pas (références inchangées).
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only GhostLap` ;
  - `-Palier unit -Only Allocations` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.
