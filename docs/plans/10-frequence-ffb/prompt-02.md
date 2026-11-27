# Prompt 02 — Fréquence FFB et lecture décimée du couple

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ffb.md](contrat-ffb.md).

Créer `ForceFeedbackRate`, la file de lots, `TryReadSteeringTorqueMean`, `SteeringTorqueSample.Batches` et le comptage des lots sautés, selon les contrats. Ne toucher ni aux travailleurs ni au client.

Scénarios `RacingGame.Physics.Headless`, libellés commençant par « Fréquence FFB » :

- `ForceFeedbackRate` : défaut à 1 000, liste des choix, rejet des valeurs hors liste, fréquence effective et `FollowsBatches` pour chaque combinaison (physique 400, 800, 1 000, 2 000 ou 4 000 Hz × FFB 360, 500 ou 1 000 Hz).
- Décimation : session à 400 Hz puis à 2 000 Hz, consommateur à horloge déterministe à 360 Hz, 2 s de simulation sur un couple d'entrée connu. Attendu :
  - la somme des `Batches` lus égale le nombre de lots publiés ;
  - 0 lot sauté ;
  - la moyenne du couple sur la fenêtre égale celle des lots à 1e-5 près ;
  - l'amplitude d'une composante à 19 Hz est conservée à 3 % près.
- Débordement : avec le consommateur arrêté pendant 100 lots, 36 lots sont comptés comme sautés, puis la lecture reprend proprement.
- `Batches` = 1 : la télémétrie du processeur est identique au bit près à celle de la lecture actuelle, sur la manœuvre de `FfbProcessingScenarios`.
