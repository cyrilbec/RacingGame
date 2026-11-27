# Chantier « fréquence FFB » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Contexte et résultat attendu

Aujourd'hui, la physique tourne par défaut à 400 Hz (choix 400, 800, 1 000 et 4 000 Hz) et le FFB suit la fréquence des lots physiques (`SimulationRate.BatchFrequencyHz` : 400, 800, 1 000 ou 1 000 Hz). Le travailleur FFB attend chaque publication (`WaitForPhysics`) et envoie une valeur par lot.

Résultat attendu :

- **Physique à 2 000 Hz par défaut dans le jeu** : nouveau choix 2 000 Hz, soit deux pas de 0,5 ms par échéance de 1 ms. Les scénarios headless, l'IA et les replays de référence restent à 400 Hz : seule la valeur par défaut du client change.
- **Fréquence FFB propre, réglable dans les options** comme la fréquence de la physique : nouveau réglage `[force_feedback] frequency_hz` dans `user://simulation.cfg`. Choix : 360 Hz, 500 Hz et **1 000 Hz (défaut)**. Valeur absente ou invalide : 1 000 Hz. Il s'applique au prochain démarrage.
- La fréquence effective ne dépasse jamais celle des lots physiques : `min(FFB, BatchFrequencyHz)`. Par exemple, 1 000 Hz demandés avec la physique à 400 Hz donnent 400 Hz. L'interface affiche la fréquence effective.
- Quand la fréquence effective égale celle des lots, le travailleur FFB garde le chemin actuel (attente de la publication, une sortie par lot). Il n'y a donc pas de battement entre deux horloges. Comme les lots ne dépassent jamais 1 000 Hz, **le défaut de 1 000 Hz reproduit au bit près le FFB actuel**, quelle que soit la fréquence de la physique.
- En dessous de la fréquence des lots, chaque envoi utilise la **moyenne des lots publiés depuis l'envoi précédent**, comme la moyenne actuelle des sous-pas à 4 000 Hz. Aucun lot n'est sauté ni compté deux fois, et aucun effet synthétique n'est ajouté (voir « Principe : physique pure » dans `docs/force-feedback.md`).

Comportements existants touchés :

- `SimulationRate` : liste des fréquences et valeur par défaut, utilisée dans 22 fichiers (session, IA, audio, interpolation, processeur FFB, scénarios) ;
- publication du couple par `PhysicsSession` (`TripleBuffer<SteeringTorqueSample>`, qui ne garde que le dernier échantillon) ;
- cadence du travailleur DirectInput (`DirectInputWheelService`, qui lit aussi les entrées du volant) et du travailleur simulé (`ForceFeedbackRuntime.RunWithoutNativeDevice`) ;
- comptage des pas FFB sautés (`ForceFeedbackProcessor.Accept`, par écart de ticks) ;
- statut « FFB envoyé … Hz » du hub F8 et panneau Réglages du volant.

## Faits établis (2026-11-27)

- [SimulationRate.cs](../../../src/RacingGame.Session/SimulationRate.cs) :
  - `DefaultFrequencyHz = 400`, `SupportedFrequenciesHz => [400, 800, 1000, 4000]` ;
  - le constructeur rejette toute autre valeur ;
  - au-delà de `MaxDeadlineHz` = 1 000, `SubStepsPerBatch = FrequencyHz / 1000` ; à 2 000 Hz, cela donne 2 pas par lot et des lots à 1 000 Hz.
- `PhysicsSession.DefaultFrequencyHz` est un alias de `SimulationRate.DefaultFrequencyHz`. Il est utilisé par l'IA (`LapSimulation`), par de nombreux scénarios (Imola, IA, replays, FFB) et par la valeur de repli de `default(SimulationRate)` dans la session, le processeur FFB et l'interpolateur. Changer cette constante changerait tous ces scénarios.
- Synthés audio : `_baseStep` est initialisé avec la valeur par défaut, puis recalé sur `queue.RateHz` à la connexion. Les files audio contiennent 4 096 échantillons, soit environ 2 s à 2 000 Hz.
- Replays : `ReplayFile.MaxSteps` = 5 000 000, soit environ 41 min à 2 000 Hz. Un replay garde sa fréquence d'en-tête, et `ReplayLauncher` revient à la valeur par défaut si la fréquence lue n'est pas supportée.
- Coût mesuré du solveur : environ 25 µs par pas, soit environ 50 µs par lot de 1 ms à 2 000 Hz (voir le tableau des mesures de `docs/force-feedback.md`).
- Option de fréquence de la physique : l'`OptionButton` `SimulationFrequency` de [ForceFeedbackPanel.cs](../../../src/RacingGame.Client/Gameplay/ForceFeedbackPanel.cs) (l. 70-84) est rempli depuis `SupportedFrequenciesHz`, avec un texte qui cite 400, 1 000 et 4 000 Hz. Sauvegarde par `ControlsHost.SetSimulationRate` → `SimulationConfiguration.Save` (`[simulation] frequency_hz`). Chargement unique dans `ControlsHost._Ready`, puis `new ForceFeedbackRuntime(..., SimulationRate)`.
- `ForceFeedbackRuntime` passe `rate.BatchFrequencyHz` à `DirectInputWheelService` (intervalle de sondage ; les entrées sont publiées tous les 3 sondages) et au travailleur simulé. Les deux appellent `WaitForPhysics`, qui attend la publication suivante pendant 2 ms au plus.
- `ForceFeedbackProcessor` :
  - lots sautés : `_missed += (tick - lastTick) / SubStepsPerBatch - 1` ;
  - le filtre et la rampe de gain utilisent les horodatages ;
  - la mécanique de direction utilise `StepSeconds × écart de ticks` ;
  - `MaxSampleAgeSeconds` vaut 35 ms.
- `SteeringTorqueAccumulator` (`SteeringTorqueSample.cs`) calcule déjà la moyenne des sous-pas.
- [verify_ffb_ui.gd](../../../tools/verify_ffb_ui.gd) couvre le panneau FFB mais ne vérifie pas encore le sélecteur `SimulationFrequency`.
- **Conflit** : le plan [07](../archives/07-ffb-physique-pure.md) (prompts 06 à 08 à faire) modifie `ForceFeedbackProcessor`, `SteeringTorqueSample`, `ForceFeedbackSettings` et `ForceFeedbackPanel`. Lancer ce chantier **après la fusion du plan 07 dans `main`**.

## Décisions

- 2026-11-27 : FFB à 1 000 Hz par défaut (demande de l'utilisateur, au lieu de 360 Hz). Les lots ne dépassent jamais 1 000 Hz : ce défaut garde la sortie par lot actuelle, d'où le retrait du mode « Synchrone », devenu redondant.
- 2026-11-27 : physique à 2 000 Hz par défaut dans le jeu seulement (demande de l'utilisateur). Les scénarios, l'IA et les replays de référence restent à 400 Hz (`ReferenceFrequencyHz`) pour ne changer ni leurs résultats ni leurs seuils.
