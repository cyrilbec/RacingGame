# Prompt 03 — Cadence des travailleurs FFB

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ffb.md](contrat-ffb.md).

- Nouvelle signature : `ForceFeedbackRuntime(..., SimulationRate rate, ForceFeedbackRate ffbRate = default)`.
  - Si `ffbRate.FollowsBatches(rate)` : chemin actuel inchangé (`WaitForPhysics`, `TryReadSteeringTorque`, une sortie par lot).
  - Sinon : le travailleur DirectInput et le travailleur simulé tournent sur une échéance fixe à `EffectiveFrequencyHz`, sans `WaitForPhysics`, et lisent `TryReadSteeringTorqueMean`.
- `DirectInputWheelService` : l'intervalle de sondage suit la fréquence FFB effective. L'intervalle de publication des entrées garde sa durée actuelle (3 lots physiques), pour ne pas changer la latence des commandes.
- Les noms des threads et le statut « FFB envoyé … Hz » du hub affichent la fréquence effective.
- `RecordSendDelay` mesure toujours le délai depuis l'horodatage du lot le plus récent.
- Scénario « Fréquence FFB temps réel », sur le modèle de `DirectInputRuntimeScenarios` et `FfbRealtimeCadenceBenchmark`, avec la sortie simulée :
  - physique à 2 000 Hz et FFB à 1 000 Hz pendant 1 s : un envoi par lot, soit 1 000 envois/s ± 1 % ;
  - physique à 400 Hz et FFB à 360 Hz pendant 1 s : 360 envois/s ± 3 %, 0 lot sauté, chaque lot compté une fois.
