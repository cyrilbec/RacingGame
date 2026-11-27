# Chantier « fréquence FFB » — plan par prompts

Orchestrateur : Sonnet, thinking medium

Objectif : physique à 2 000 Hz par défaut dans le jeu, et fréquence d'envoi du FFB réglable dans les options (360, 500 ou 1 000 Hz, 1 000 Hz par défaut).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le prompt en cours (premier prompt « À faire ») du plan `docs/plans/10-frequence-ffb.md`, sur la branche `feature/frequence-ffb`.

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

- [SimulationRate.cs](../../src/RacingGame.Session/SimulationRate.cs) :
  - `DefaultFrequencyHz = 400`, `SupportedFrequenciesHz => [400, 800, 1000, 4000]` ;
  - le constructeur rejette toute autre valeur ;
  - au-delà de `MaxDeadlineHz` = 1 000, `SubStepsPerBatch = FrequencyHz / 1000` ; à 2 000 Hz, cela donne 2 pas par lot et des lots à 1 000 Hz.
- `PhysicsSession.DefaultFrequencyHz` est un alias de `SimulationRate.DefaultFrequencyHz`. Il est utilisé par l'IA (`LapSimulation`), par de nombreux scénarios (Imola, IA, replays, FFB) et par la valeur de repli de `default(SimulationRate)` dans la session, le processeur FFB et l'interpolateur. Changer cette constante changerait tous ces scénarios.
- Synthés audio : `_baseStep` est initialisé avec la valeur par défaut, puis recalé sur `queue.RateHz` à la connexion. Les files audio contiennent 4 096 échantillons, soit environ 2 s à 2 000 Hz.
- Replays : `ReplayFile.MaxSteps` = 5 000 000, soit environ 41 min à 2 000 Hz. Un replay garde sa fréquence d'en-tête, et `ReplayLauncher` revient à la valeur par défaut si la fréquence lue n'est pas supportée.
- Coût mesuré du solveur : environ 25 µs par pas, soit environ 50 µs par lot de 1 ms à 2 000 Hz (voir le tableau des mesures de `docs/force-feedback.md`).
- Option de fréquence de la physique : l'`OptionButton` `SimulationFrequency` de [ForceFeedbackPanel.cs](../../src/RacingGame.Client/Gameplay/ForceFeedbackPanel.cs) (l. 70-84) est rempli depuis `SupportedFrequenciesHz`, avec un texte qui cite 400, 1 000 et 4 000 Hz. Sauvegarde par `ControlsHost.SetSimulationRate` → `SimulationConfiguration.Save` (`[simulation] frequency_hz`). Chargement unique dans `ControlsHost._Ready`, puis `new ForceFeedbackRuntime(..., SimulationRate)`.
- `ForceFeedbackRuntime` passe `rate.BatchFrequencyHz` à `DirectInputWheelService` (intervalle de sondage ; les entrées sont publiées tous les 3 sondages) et au travailleur simulé. Les deux appellent `WaitForPhysics`, qui attend la publication suivante pendant 2 ms au plus.
- `ForceFeedbackProcessor` :
  - lots sautés : `_missed += (tick - lastTick) / SubStepsPerBatch - 1` ;
  - le filtre et la rampe de gain utilisent les horodatages ;
  - la mécanique de direction utilise `StepSeconds × écart de ticks` ;
  - `MaxSampleAgeSeconds` vaut 35 ms.
- `SteeringTorqueAccumulator` (`SteeringTorqueSample.cs`) calcule déjà la moyenne des sous-pas.
- [verify_ffb_ui.gd](../../tools/verify_ffb_ui.gd) couvre le panneau FFB mais ne vérifie pas encore le sélecteur `SimulationFrequency`.
- **Conflit** : le plan [07](07-ffb-physique-pure.md) (prompts 06 à 08 à faire) modifie `ForceFeedbackProcessor`, `SteeringTorqueSample`, `ForceFeedbackSettings` et `ForceFeedbackPanel`. Lancer ce chantier **après la fusion du plan 07 dans `main`**.

## Règles communes (à inclure dans chaque prompt)

- Branche `feature/frequence-ffb` tirée de `main` à jour, après la fusion du plan 07. Commit à la fin de chaque prompt, chemins explicites.
- Aucune allocation par pas ni par envoi FFB : tampons préalloués, pas de LINQ ni de fermeture dans les chemins temps réel.
- Scénarios de référence à 400 Hz inchangés : leurs résultats et leurs seuils ne bougent pas.
- FFB à 1 000 Hz (défaut) : télémétrie FFB identique au bit près à l'actuelle, à toutes les fréquences de la physique. Les scénarios FFB existants restent verts sans changer leurs seuils.
- Itération : `$env:RG_ONLY="Fréquence"` avec `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles`. Fin de prompt : `./tools/verify-quick.ps1 -HeadlessOnly`.
- Documenter dans le même commit, par sections ciblées :
  - `docs/force-feedback.md` : sections « Fréquence de simulation et de traitement » et « Base Direct Drive », diagramme « Du contact à la base » ;
  - `src/RacingGame.Session/README.md` ;
  - `src/RacingGame.Physics.Headless/README.md`, pour les scénarios ajoutés.
- Compte rendu de 5 lignes : fichiers, chiffres clés, contrôles, vérifications restantes, documents.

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

## Prompt 01 — Physique à 2 000 Hz par défaut — À faire

Modèle : Sonnet, thinking medium

- Implémenter le contrat « Fréquence de la physique ». Commencer par le renommage `ReferenceFrequencyHz`, sans changement de valeur, et vérifier que `-HeadlessOnly` reste identique. Passer ensuite le défaut du jeu à 2 000 Hz.
- Contrôler les usages qui supposent la fréquence par défaut :
  - files audio de cabine et d'essuie-glace : fréquence transmise à la construction, capacité en secondes ;
  - repli de `ReplayLauncher` ;
  - interpolation de présentation.
- Ajouter 2 000 Hz aux scénarios qui balaient les fréquences : `RealtimeLoopScenarios` (listes l. 95 et 125, libellé « fréquences configurées »), la cohérence FFB 400/4 000 Hz si elle se généralise sans nouveau seuil, et `FfbPhysicsBenchmark`.
- Scénario « Fréquence physique 2 000 Hz » :
  - `SubStepsPerBatch` = 2, lots à 1 000 Hz ;
  - boucle temps réel pendant 1 s : 1 990 à 2 000 pas/s, aucun lot abandonné ;
  - un replay enregistré à 2 000 Hz se relit à 2 000 Hz ;
  - un replay à 400 Hz reste relu à 400 Hz.
- Reporter dans `docs/force-feedback.md` le coût mesuré par lot à 2 000 Hz (moyenne, p99, dépassements du budget de 1 ms).

## Prompt 02 — Fréquence FFB et lecture décimée du couple — À faire

Modèle : Sonnet, thinking medium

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

## Prompt 03 — Cadence des travailleurs FFB — À faire

Modèle : Sonnet, thinking medium

- Nouvelle signature : `ForceFeedbackRuntime(..., SimulationRate rate, ForceFeedbackRate ffbRate = default)`.
  - Si `ffbRate.FollowsBatches(rate)` : chemin actuel inchangé (`WaitForPhysics`, `TryReadSteeringTorque`, une sortie par lot).
  - Sinon : le travailleur DirectInput et le travailleur simulé tournent sur une échéance fixe à `EffectiveFrequencyHz`, sans `WaitForPhysics`, et lisent `TryReadSteeringTorqueMean`.
- `DirectInputWheelService` : l'intervalle de sondage suit la fréquence FFB effective. L'intervalle de publication des entrées garde sa durée actuelle (3 lots physiques), pour ne pas changer la latence des commandes.
- Les noms des threads et le statut « FFB envoyé … Hz » du hub affichent la fréquence effective.
- `RecordSendDelay` mesure toujours le délai depuis l'horodatage du lot le plus récent.
- Scénario « Fréquence FFB temps réel », sur le modèle de `DirectInputRuntimeScenarios` et `FfbRealtimeCadenceBenchmark`, avec la sortie simulée :
  - physique à 2 000 Hz et FFB à 1 000 Hz pendant 1 s : un envoi par lot, soit 1 000 envois/s ± 1 % ;
  - physique à 400 Hz et FFB à 360 Hz pendant 1 s : 360 envois/s ± 3 %, 0 lot sauté, chaque lot compté une fois.

## Prompt 04 — Options et interface — À faire

Modèle : Haiku, thinking medium

- Implémenter le contrat « Réglage et interface » en reprenant exactement le modèle de l'option `SimulationFrequency`. Transmettre `ForceFeedbackRate` à `new ForceFeedbackRuntime` dans `ControlsHost._Ready`.
- Compléter [verify_ffb_ui.gd](../../tools/verify_ffb_ui.gd) :
  - les sélecteurs `SimulationFrequency` et `ForceFeedbackFrequency` existent ;
  - sans fichier de configuration, 2 000 Hz et 1 000 Hz sont sélectionnés ;
  - un choix FFB écrit `[force_feedback] frequency_hz` sans effacer `[simulation]`.
- Docs : section « Configurer et essayer sous Windows » de `docs/force-feedback.md`, et `README.md` si sa section des options cite la fréquence de la physique.

## Prompt 05 — Documentation, validation complète et archivage — À faire

Modèle : Haiku, thinking low

- Relire les sections touchées par les prompts 01 à 04 et corriger les mentions restantes de « 400 Hz par défaut » et d'un « FFB à la fréquence des lots » : remarques de `SimulationRate`, commentaire d'en-tête de `VehicleSimulator`, `docs/force-feedback.md`, `src/RacingGame.Physics/README.md`.
- Lancer `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si besoin). Si Godot est indisponible, lancer `-HeadlessOnly` et le dire.
- Passer ce prompt à `Fait`, déplacer le plan avec `git mv` vers `docs/plans/archives/10-frequence-ffb.md` et corriger les liens.
- Demander l'essai en jeu sur la Moza R12 V2, circuit Porsche. Supprimer d'abord `[simulation] frequency_hz` de `user://simulation.cfg`, ou choisir 2 000 Hz, car un fichier existant garde sa valeur. Points à tester :
  - physique à 2 000 Hz et FFB à 1 000 Hz : hub F8 à 2 000 pas/s, « FFB envoyé 1 000 Hz », 0 pas sauté, pas de lot abandonné ;
  - FFB à 360 Hz contre 1 000 Hz : ressenti des vibreurs et du plat de pneu, absence de grain ou de battement ;
  - options conservées après redémarrage.

## Décisions

- 2026-11-27 : FFB à 1 000 Hz par défaut (demande de l'utilisateur, au lieu de 360 Hz). Les lots ne dépassent jamais 1 000 Hz : ce défaut garde la sortie par lot actuelle, d'où le retrait du mode « Synchrone », devenu redondant.
- 2026-11-27 : physique à 2 000 Hz par défaut dans le jeu seulement (demande de l'utilisateur). Les scénarios, l'IA et les replays de référence restent à 400 Hz (`ReferenceFrequencyHz`) pour ne changer ni leurs résultats ni leurs seuils.