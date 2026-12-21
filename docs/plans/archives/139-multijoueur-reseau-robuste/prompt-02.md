# Prompt 02 — Piste du serveur, journaux des clients et cellules qui font foi

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-piste.md](contrat-piste.md) (sections 3 à 6).

- **Objectif** : en mode réseau, la piste propre au serveur (eau avancée par lui), les effets des IA appliqués puis sérialisés, les journaux des clients (écrits, rejoués localement, envoyés, relayés), le balayage des cellules qui font foi et leur application chez les clients ; le scénario `PisteReseauScenarios`.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Protocol/TrackEffects.cs` (`TrackEffectsBatch`, `TrackEffectsPool`, `FlushStepsFor`) ;
  - `src/RacingGame.Physics/Track/TrackWaterState.cs` (`Step`, `ReadCell`, `WriteCells`, `CellCount`, `JournalOnThisThread`, `ReplayJournal`), `TrackRubberState.cs` (mêmes membres), `WheelVolumeJournal.cs`, `RubberDepositJournal.cs` ;
  - `src/RacingGame.Session/Race/TrackEffectsApplier.cs` (`Apply`), `CarWorld.cs` (`ConfigureTrack`), `src/RacingGame.Session/Hosting/SessionComposer.cs` (création des états de piste), `src/RacingGame.Session/StageSetup.cs` (`CreateWater`) ;
  - `src/RacingGame.Race.Server/RaceServer.cs` (`AdvanceStep`, `FlushTrackEffects`), `LocalRaceComposer.cs` ;
  - `src/RacingGame.Session/PhysicsSession.cs` (`AdvanceCore`, pas du joueur), `PhysicsSession.Rollback.cs` (re-simulation : ne rien ajouter au lot) ;
  - `src/RacingGame.Harness/NetworkRig.cs`, `WeatherReplayScenarios.cs` (pluie des scénarios).
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/PisteReseauTests.cs` ; cas unitaires des formats `TrackJournals` et `TrackCells` (aller-retour, découpage en plusieurs messages) dans `tests/RacingGame.Race.Tests`.
- **Règles** :
  - solo inchangé au bit près (contrôles de référence sans régénération) ;
  - au plus 16 messages `TrackCells` par pas du serveur ; aucune allocation dans le pas ;
  - ne pas modifier les seuils du contrat ; un écart = `Bloqué (échec : …)` avec les chiffres.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only PisteReseau` ;
  - `-Palier unit -Only TrackJournals` et `-Only TrackCells` ;
  - `-Palier reference -Only CourseConforme`, `-Only Determinisme`, `-Only DeuxClients` ; `-Palier e2e -Only HoteReference` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne les écarts mesurés (gomme, eau) et les octets de charge utile par client et par seconde.