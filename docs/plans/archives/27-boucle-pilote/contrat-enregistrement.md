# Contrat — enregistrement des tours

Lu par le prompt 08.

## Enregistreur (`src/RacingGame.Session/Replay/ReplayRecorder.cs`, API publique conservée)

- **Stockage** : blocs de `BlockLength = 1024` `DriverInputs` (au plus 85 000 octets par bloc, donc hors du tas des gros objets).
  - Tableau de références préalloué pour `MaxBlocks = 3600` blocs, soit environ 1 h à 1 000 Hz.
  - `Count` est le nombre de commandes enregistrées.
- **Réserve** : `ConcurrentQueue<DriverInputs[]>` de blocs libres.
  - Le thread principal la remplit par `public void Replenish(int minimumFree = 4)`.
  - `GetCommand` prend un bloc dans la réserve quand le bloc courant est plein. Réserve vide : l'enregistrement s'arrête pour cet essai (`IsTruncated = true`, compté). Il ne fait jamais `new`.
- **Pas redemandé** (`index < Count`, ~l.36) : `Count = index`, sans `RemoveRange`.
- **`Reset()`** (thread de simulation) :
  1. Si `Count > 0`, l'essai fini part dans une file SPSC `ConcurrentQueue<RecordedAttempt>`.
  2. Repart avec un bloc de la réserve.
  - `public readonly record struct RecordedAttempt(long Attempt, DriverInputs[][] Blocks, int BlockCount, int Count, bool IsTruncated)`. Le tableau `Blocks` vient d'un pool de 2 tableaux de références préalloués.
- **Thread principal** :
  - `public bool TryTakeCompleted(out RecordedAttempt attempt)` ;
  - `public void Return(in RecordedAttempt attempt)` rend les blocs à la réserve et le tableau au pool ;
  - `public ReplayFile ToFile(in RecordedAttempt attempt, ReplayHeader header, VehicleSpawn spawn, RubberGrid? rubberStart, float rubberLevel)`.
- `ToFile(header, spawn)` (~l.42) est conservé pour les scénarios existants.

## Hôte

- **Composition** : `SessionComposer`, pour la source du joueur (`ConfiguredDriver`), enveloppe celle-ci dans un `ReplayRecorder`.
  - Seulement si `SessionCompositionRequest.RecordPlayer` est vrai : nouveau champ, faux par défaut.
  - `GameHost` le met à vrai hors rejeu.
  - `ComposedSession.Recorder` expose l'enregistreur.
- **`GameHost.Tick`** :
  - `Recorder.Replenish()` ;
  - puis `TryTakeCompleted`. Si l'essai a franchi l'arrivée (`StageStatus.IsFinished` vu pendant cet essai, suivi par l'hôte par `AttemptId`) ou dure au moins 30 s, l'écriture part en tâche de fond (`Task.Run`), puis `Return`.
- **Fichier** : `<HostContent.UserDataDirectory>/replays/<yyyyMMdd-HHmmss>_<vehicleId>_<stageId>.rgrp`.
  - En-tête rempli comme `ReplayScenarios.cs` ~l.404-435 (`Origin = Player`, sans `Integrity`).
  - Le fichier `last.rgrp` est réécrit à chaque essai.
  - 50 fichiers horodatés au plus : les plus anciens sont supprimés.
- **Scénarios** :
  - `enregistrement : tour du joueur rejoué à l'identique` : session composée, pilote scripté, reset, fichier écrit, `ReplaySource` dans une session neuve, frames identiques au bit.
  - `enregistrement : zéro allocation par pas` : 0 octet sur le thread appelant pendant 20 000 pas, réserve réapprovisionnée tous les 16 pas.
  - `enregistrement : réserve vide` : `IsTruncated`, aucune exception.
