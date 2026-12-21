# Contrat — effets des autres voitures sur la piste

Lu par les prompts 06, 07 et 08.

**Décision de l'utilisateur** : les effets des autres voitures sont enregistrés dès le plan 1. Les IA ne modifient plus directement la gomme ni l'eau lues par le joueur. Leurs effets sont livrés par la connexion à des pas datés, et appliqués par la session.

## Journaux (prompt 06, `RacingGame.Physics.Track`)

- L'eau garde le `WheelVolumeJournal` existant (`TrackWaterState.JournalOnThisThread`, `TrackWaterState.ReplayJournal`).
- `RubberDepositJournal`, nouveau, sur le même modèle :
  - `TrackRubberState.JournalOnThisThread` (`[ThreadStatic]`) ;
  - quand il est renseigné, `DepositFromWheel` enregistre ses arguments au lieu de déposer (`DepositObserved` reste appelé au dépôt réel) ;
  - `TrackRubberState.ReplayJournal(RubberDepositJournal)` rejoue les dépôts dans l'ordre, par le même code.
  - Un dépôt différé puis rejoué doit être identique au bit près au dépôt direct : c'est l'objet d'un test unitaire.
- Les capacités sont préallouées : entrées par voiture = 4 roues × ⌈`FlushSteps` × `OpponentHz` / Hz⌉ × 2. Un débordement est compté (`Overflow`) et ignoré. Les tests exigent `Overflow` = 0.

## Lots et emplacements (prompt 06, `RacingGame.Race.Protocol`)

- `TrackEffectsBatch` : un `WheelVolumeJournal` et un `RubberDepositJournal` par voiture (31), plus `long FlushStep`.
- `TrackEffectsPool(int slots, …)` préalloue ses emplacements, avec `int Rent()`, `TrackEffectsBatch this[int slot]` et `void Return(int slot)`.
  - Le nombre d'emplacements est ⌈(`LatencySteps` + `FlushSteps`) / `FlushSteps`⌉ + 2.
  - Un pool vide est compté et le lot est ignoré. Les tests exigent 0.
- `FlushSteps` = max(1, Hz / 4), soit 250 pas à 1 000 Hz.

## Monde des IA (prompt 06)

- `CarWorld` reçoit un mode `DeferTrackEffects`, vrai dans `AiWorld`.
  - Chaque voiture écrit dans les journaux de l'emplacement courant, sur les chemins série comme parallèle. On ne rejoue plus après la phase des adversaires.
  - Mode faux : comportement actuel au bit près, pour la session solo et les tests existants.
- `RaceServer.FlushTrackEffects(s)` : si s % `FlushSteps` == 0 et que l'emplacement n'est pas vide, poster `TrackEffectsMessage(FlushStep = s, Slot)`, puis louer un nouvel emplacement.

## Session (prompt 06)

- `OnTrackEffects` (dans `Drain`, au début du pas) :
  - rejoue les journaux d'eau, puis de gomme, dans l'ordre des voitures 0 à 30, sur la gomme et l'eau partagées ;
  - signale les cellules touchées à `ITrackEffectsObserver.OnApplied(long step, ReadOnlySpan<int> rubberCells, ReadOnlySpan<int> waterCells)`, s'il y en a un. La liste est sans doublon, grâce à un marquage préalloué ;
  - rend l'emplacement.
- `RubberCell` et `WaterCell` : copies brutes de tous les champs persistants d'une cellule (lire `TrackRubberState.SaveState` et `TrackWaterState.SaveState`).
  - `TrackRubberState.ReadCell(int)` et `WriteCells(ReadOnlySpan<int>, ReadOnlySpan<RubberCell>)` ; de même pour l'eau.
  - `WriteCells` met à jour les caches dérivés comme le fait `ReplayJournal`.
  - Écrire les valeurs lues doit laisser l'état identique au bit près, ce que vérifie `SaveState`.
- **Test** (`tests/RacingGame.Race.Tests` ou `Reference.Tests`) : 8 IA sous la pluie, avec gomme, pendant 20 s.
  - Les effets sont bien appliqués : la gomme et l'eau diffèrent d'une course sans IA.
  - Deux exécutions sont identiques au bit près.
  - Il n'y a ni débordement ni allocation dans le pas.
