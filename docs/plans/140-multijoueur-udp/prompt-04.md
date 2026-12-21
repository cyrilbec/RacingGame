# Prompt 04 — Héberger et rejoindre dans l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-programmes.md](contrat-programmes.md) (section 1), [contrat-udp.md](contrat-udp.md) (section 2).

- **Objectif** : `LocalRaceComposer.ComposeNetworkServer` ; `MultiplayerMode`, champs de `SessionStart` et `SessionRequest` ; `FixedKeySessionSecrets` ; `HostedLocalServer` ; composition `Host` et `Join` dans `GameHost.Compose` ; `RaceAttachment.ClockRate` et `RealtimePhysicsLoop.TimeScale` en `Join` ; attente de la poignée de main et affichage d'un refus.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/LocalRaceComposer.cs` (`Attach`, `AttachSeparate`, `ComposeDirector`, `ComposeAi`), `SeparateLocalServer`, `SessionSecrets.cs` ;
  - `src/RacingGame.Session/Hosting/RaceComposition.cs` (`RaceCompositionContext`, `RaceAttachment`) ;
  - `src/RacingGame.Host.Contract/HostLaunch.cs` (`SessionStart`), `src/RacingGame.Host/Options/HostOptionsMapping.cs` (`ToOptions`), `src/RacingGame.Host/GameHost.Compose.cs`, `GameHost.Commands.cs` (`SetTimeScale`) ;
  - `src/RacingGame.Session/RealtimePhysicsLoop.cs` (`TimeScale`) ; `src/RacingGame.Race.Protocol/ClockSync.cs` (`Rate`), `ClockedConnection` ;
  - `src/ProjectGraph.props` (Host référence `RacingGame.Race.Udp`).
- **Tests** : `tests/RacingGame.Host.Tests/Multijoueur/HebergerRejoindreTests.cs` (scénario du § 1).
- **Règles** :
  - mode `None` identique au bit près : `CourseConforme`, `Determinisme` et `HoteReference` sans régénération ;
  - contrat de frontière : seuls les champs de `SessionStart` s'ajoutent, aucun client ne change ;
  - compilation AOT de l'hôte : `-Palier e2e` ; avertissement de LiteNetLib = `Bloqué (information manquante : avertissements …)` ;
  - banc obligatoire (boucle temps réel touchée) : `-Palier bench -Only RealtimeBench`, session `Console` vérifiée avant ; tout `AVERT` reconfirmé au repos et signalé.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only HebergerRejoindre` ;
  - `-Palier reference -Only CourseConforme`, `-Only Determinisme` ;
  - `-Palier e2e` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne le `TimeScale` observé du client qui rejoint (min et max) et le résultat du banc.
