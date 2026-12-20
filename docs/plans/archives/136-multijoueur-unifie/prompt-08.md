# Prompt 08 — Replay hybride : rejeu

Modèle : Sonnet, thinking high (égalité au bit de la re-simulation du joueur)

Contrats à lire : [contrat-replay.md](contrat-replay.md), [contrat-piste.md](contrat-piste.md).

- **Objectif** : relire un replay v7.
  - La voiture du joueur est re-simulée à partir de ses commandes. Les attentes de contact et les cellules de piste enregistrées sont réinjectées aux mêmes pas.
  - Les IA sont affichées à partir de leurs états, interpolés par `ReplayRaceConnection` et le mode replay de `RemoteCarBody`.
  - Aucun serveur ni aucune IA n'est composé.
- **Fichiers de départ** :
  - `src/RacingGame.Host/HostReplay.cs` (`HostReplays.TryPrepare`) ;
  - `src/RacingGame.Host/GameHost.Compose.cs` (la composition du rejeu, `ReplayDirector`) ;
  - `src/RacingGame.Session/Replay/ReplaySource.cs` ;
  - `src/RacingGame.Session/Hosting/SessionComposer.cs` ;
  - `src/RacingGame.Session/Race/RemoteCarSet.cs` et `RemoteCarBody.cs` ;
  - `src/RacingGame.Harness/ReplayScenarios.cs` et `src/RacingGame.Harness/RecordingScenarios.cs`, comme modèles.
- **Tests à écrire** : `tests/RacingGame.Reference.Tests/Multijoueur/ReplayHybrideTests.cs`, selon les critères du contrat (bit près pour le joueur à chaque pas, 1 cm pour les IA, au moins 3 contacts, pluie et gomme). Le scénario va dans `src/RacingGame.Harness/ReplayHybrideScenarios.cs`.
- **Règles** :
  - En rejeu, la résolution contre les fantômes est désactivée : on n'utilise que `WritePendingContact`.
  - Les tests de rejeu v6, leurs seuils et les constantes de `Multijoueur` sont intouchables. Un écart est un `Bloqué (échec : …)`.
  - Le contrat client (`FrameView`, API C) ne change pas.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only ReplayHybride` ;
  - `-Palier reference -Only Replay` ;
  - `-Palier unit -Only Replay` ;
  - `-Palier unit -Only Frontiere`.
- **Critère de sortie** :
  - `ReplayHybrideTests` passe ;
  - les rejeux v6 sont inchangés ;
  - le palier `unit,architecture` passe ;
  - l'écart maximal de pose des IA figure dans le compte rendu.
