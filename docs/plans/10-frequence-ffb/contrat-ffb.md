# Contrat — `ForceFeedbackRate` et lecture décimée du couple

Lu par les prompts 02, 03 et 04.

## `ForceFeedbackRate` (prompt 02)

- `readonly record struct ForceFeedbackRate` dans `RacingGame.Session`, à côté de `SimulationRate`.
- `DefaultFrequencyHz = 1000` ; `SupportedFrequenciesHz => [360, 500, 1000]`. Le constructeur lève `ArgumentOutOfRangeException` pour toute valeur hors de la liste. `default(ForceFeedbackRate)` vaut 1 000 Hz.
- `int EffectiveFrequencyHz(SimulationRate physics)` renvoie `min(FrequencyHz, physics.BatchFrequencyHz)`.
- `bool FollowsBatches(SimulationRate physics)` est vrai quand la fréquence effective égale `BatchFrequencyHz`. Dans ce cas, le chemin actuel est utilisé (voir prompt 03).

## Lecture décimée du couple (prompt 02)

- `PhysicsSession` ajoute chaque échantillon de lot à une file SPSC préallouée de 64 lots, sur le modèle de `CabinVibrationQueue`. Le `TripleBuffer` existant reste en place.
- `RealtimePhysicsLoop.TryReadSteeringTorqueMean(out SteeringTorqueSample mean)` :
  - vide la file et renvoie la moyenne des lots lus avec `SteeringTorqueAccumulator`, avec les mêmes conventions que la moyenne des sous-pas : couples et composantes moyennés ; tick, horodatage et angle du lot le plus récent ;
  - renvoie faux si aucun lot n'est nouveau ;
  - applique les mêmes conditions de validité que `TryReadSteeringTorque` (tentative demandée, boucle active).
- `SteeringTorqueSample.Batches` (`int`, 1 par défaut) donne le nombre de lots moyennés.
- `ForceFeedbackProcessor.Accept` compte les lots sautés comme `écart de ticks / SubStepsPerBatch − Batches`. Le résultat est inchangé quand `Batches` vaut 1.
- Quand la file est pleine, le lot le plus ancien est écrasé et compté comme sauté.
