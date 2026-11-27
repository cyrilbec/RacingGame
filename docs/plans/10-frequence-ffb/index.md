# Chantier « fréquence FFB » — index

Orchestrateur : aucun (une session par prompt)

Objectif : physique à 2 000 Hz par défaut dans le jeu, et fréquence d'envoi du FFB réglable dans les options (360, 500 ou 1 000 Hz, 1 000 Hz par défaut).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/10-frequence-ffb/index.md`, sur la branche `feature/frequence-ffb`. Lis seulement cet index et le fichier du prompt ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/frequence-ffb` tirée de `main` à jour, après la fusion du plan 07. Commit en fin de prompt.
- Aucune allocation par pas ni par envoi FFB (tampons préalloués, pas de LINQ ni de fermeture).
- Scénarios à 400 Hz et FFB à 1 000 Hz : résultats et seuils inchangés ; télémétrie FFB identique au bit près.
- Itération : `$env:RG_ONLY="Fréquence"` avec `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles`.
- Documentation, par sections ciblées : `docs/force-feedback.md` (« Fréquence de simulation et de traitement », « Base Direct Drive », diagramme « Du contact à la base »), `src/RacingGame.Session/README.md`, `src/RacingGame.Physics.Headless/README.md`.

## Contrats figés

### Fréquence de la physique (prompt 01)

- `SimulationRate.SupportedFrequenciesHz => [400, 800, 1000, 2000, 4000]`. Le constructeur accepte 2 000 Hz.
- `SimulationRate.DefaultFrequencyHz = 2000` : valeur par défaut **du jeu**, lue seulement par la configuration du client (`SimulationConfiguration`) et par le repli de `ReplayLauncher`.
- `SimulationRate.ReferenceFrequencyHz = 400` : fréquence de référence des scénarios, de l'IA (`LapSimulation`) et du repli de `default(SimulationRate)` (session, processeur FFB, interpolateur, files audio).
- `PhysicsSession.DefaultFrequencyHz` et `DefaultStepSeconds` sont renommés `ReferenceFrequencyHz` et `ReferenceStepSeconds`. Tous leurs usages actuels passent à la référence : c'est un renommage mécanique, sans changement de valeur.
- `user://simulation.cfg` : sans clé `[simulation] frequency_hz`, le jeu démarre à 2 000 Hz. Un fichier existant garde sa valeur. Le message d'une valeur invalide cite la liste complète et 2 000 Hz.

### `ForceFeedbackRate` (prompt 02)

- `readonly record struct ForceFeedbackRate` dans `RacingGame.Session`, à côté de `SimulationRate`.
- `DefaultFrequencyHz = 1000` ; `SupportedFrequenciesHz => [360, 500, 1000]`. Le constructeur lève `ArgumentOutOfRangeException` pour toute valeur hors de la liste. `default(ForceFeedbackRate)` vaut 1 000 Hz.
- `int EffectiveFrequencyHz(SimulationRate physics)` renvoie `min(FrequencyHz, physics.BatchFrequencyHz)`.
- `bool FollowsBatches(SimulationRate physics)` est vrai quand la fréquence effective égale `BatchFrequencyHz`. Dans ce cas, le chemin actuel est utilisé (voir prompt 03).

### Lecture décimée du couple (prompt 02)

- `PhysicsSession` ajoute chaque échantillon de lot à une file SPSC préallouée de 64 lots, sur le modèle de `CabinVibrationQueue`. Le `TripleBuffer` existant reste en place.
- `RealtimePhysicsLoop.TryReadSteeringTorqueMean(out SteeringTorqueSample mean)` :
  - vide la file et renvoie la moyenne des lots lus avec `SteeringTorqueAccumulator`, avec les mêmes conventions que la moyenne des sous-pas : couples et composantes moyennés ; tick, horodatage et angle du lot le plus récent ;
  - renvoie faux si aucun lot n'est nouveau ;
  - applique les mêmes conditions de validité que `TryReadSteeringTorque` (tentative demandée, boucle active).
- `SteeringTorqueSample.Batches` (`int`, 1 par défaut) donne le nombre de lots moyennés.
- `ForceFeedbackProcessor.Accept` compte les lots sautés comme `écart de ticks / SubStepsPerBatch − Batches`. Le résultat est inchangé quand `Batches` vaut 1.
- Quand la file est pleine, le lot le plus ancien est écrasé et compté comme sauté.

### Réglage et interface (prompt 04)

- `SimulationConfiguration.LoadForceFeedbackRate()` et `Save(ForceFeedbackRate)` :
  - section `[force_feedback]`, clé `frequency_hz` (entier), défaut 1 000 ;
  - une valeur invalide déclenche `GD.PushWarning` et revient au défaut ;
  - la sauvegarde conserve les autres clés du fichier.
- `ControlsHost.ForceFeedbackRate` et `SetForceFeedbackRate(int hz)`, sur le modèle de `SetSimulationRate`.
- `OptionButton` `ForceFeedbackFrequency`, sous `SimulationFrequency` dans Réglages du volant. Choix : « 360 Hz », « 500 Hz », « 1 000 Hz (défaut) ».
- Libellé : fréquence enregistrée et redémarrage nécessaire. Si la physique borne la fréquence, le libellé l'indique, par exemple « 1 000 Hz demandés, 400 Hz effectifs avec la physique à 400 Hz ».
- Sélecteur de la physique : 2 000 Hz est marqué « (défaut) ». Son texte décrit 2 000 Hz (pas de 0,5 ms, 2 pas par échéance de 1 ms) et ne dit plus que le FFB suit la physique.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Physique à 2 000 Hz par défaut](prompt-01.md) — À faire
- [Prompt 02 — Fréquence FFB et lecture décimée du couple](prompt-02.md) — À faire
- [Prompt 03 — Cadence des travailleurs FFB](prompt-03.md) — À faire
- [Prompt 04 — Options et interface](prompt-04.md) — À faire
- [Prompt 05 — Documentation, validation complète et archivage](prompt-05.md) — À faire
