# Cadrage : IA de course au top, sur le système multijoueur

**Statut** : décidé (option B, « livrés + repli », en 3 plans)
**Date** : 2026-12-21

**Plan 1 (rythme)** : livré, archive `docs/plans/archives/141-ia-rythme`. Chiffres clés : 10 couples circuit et véhicule sur 20 ont une ligne apprise (Sebring Cup 149,834 s, validation 151,127 s) ; style et niveau 80 calibrés à `LapTimeSensitivity` 0,722 ; S1 151,147 s ; sous la pluie à Sebring (50 mm/h), 266,120 s contre 151,209 s sec (×1,760) ; repli 8,72 s. Plans 2 (perception et évitement) et 3 (course) : à écrire quand le précédent sera livré.

## Symptôme

- **Dans le jeu livré, les IA locales ne roulent pas.** `GameHost.AiOpponentFactory` rend un `ParkedDriver` dès que `HostOptions.OpponentCapability` est nul. Or aucun code de production ne la renseigne : seul `RacingGame.Harness` le fait. Seul le serveur dédié fait rouler ses IA, en mesurant la capacité à chaque démarrage (`DriverCapabilityProbe`, copie de `CalibrationEnvelope` du harnais).
- **Quand elles roulent, elles sont lentes et toutes identiques.** Elles suivent l'axe du couloir (`RacingLine.Constant(…, 0)`) à 80 % de la limite en virage (`OpponentPace = .8`). Elles n'ont ni niveau, ni personnalité, ni variation d'un tour à l'autre.
- **Elles ignorent la pluie.** `WetGripField` existe, mais ni l'hôte ni le serveur ne le passent à `AiDriver`.
- **Elles ne voient pas les autres voitures** (`DriverObservation` ne porte que la cinématique de la voiture). Elles n'évitent, ne dépassent et ne défendent pas, et ignorent les drapeaux. Le cadrage multijoueur avait gardé ce comportement pour la parité et renvoyé l'évitement à ce chantier (« Questions ouvertes », point 4).
- **Les outils d'une IA rapide existent mais ne servent qu'aux tests** : ligne au chrono (`LineOptimizer`), recherche en boucle fermée avec coefficients appris par nœud (`OptimalLapSearch`, méthode `Learning`). Aucun fichier de ligne n'est livré.

## Réussi si

**Plan 1, rythme**

- **Scénario.** Sebring, Porsche 992 GT3 Cup, sec :
  - au niveau 100, le meilleur tour de chaque IA est à 1 % au plus du tour du fichier de ligne ;
  - les niveaux 50, 80 et 100 donnent des chronos dans l'ordre, avec les écarts du tableau de correspondance à ±0,5 point ;
  - 10 tours au niveau 100, erreurs de pilotage comprises : aucune perte de contrôle (pas d'écart de ligne de plus de 4 m, pas de tête-à-queue) ;
  - à niveau égal, les meilleurs tours de 8 IA s'étalent sur au moins 0,3 %.
- **Pluie.** 3 tours au niveau 100 sans perte de contrôle, plus lents que sur le sec.
- **Données.** Les 20 couples voiture et circuit (4 × 5) ont un fichier de ligne validé sur 5 tours, ou bien un repli signalé, avec la raison.
- **Contraintes de non-régression.**
  - Sans adversaire, la sortie reste identique au bit près.
  - Les scénarios qui construisent `AiDriver` sans personnalité restent identiques au bit près.
  - Le banc passe sans `AVERT` à 1 000 et 2 000 Hz avec 31 IA.
- **Essai en jeu.** Sebring, Porsche Cup, 8 IA locales, aux niveaux 50, 80 puis 100, sur le sec puis sous la pluie :
  - les IA roulent ;
  - au niveau 100, elles sont nettement plus rapides qu'aujourd'hui et proches des meilleurs tours de l'utilisateur ;
  - elles ne roulent pas en train identique.

**Plan 2, perception et évitement (à chiffrer à son écriture)**

- Course de 16 IA sur 5 tours : peu de contacts, et pas de carambolage au premier virage.
- Le banc reste sans `AVERT` avec 31 IA.

**Plan 3, course (à chiffrer à son écriture)**

- Les IA dépassent (choix du côté, aspiration, freinage retardé) et défendent par un seul changement de ligne.
- Elles laissent la place quand une voiture est à côté en courbe.
- Elles respectent les drapeaux bleus et jaunes, prennent le départ arrêté et reviennent en piste sans danger.
- Essai contre les IA en local et en réseau, sur le serveur dédié.

## Priorité et hors périmètre

- **Priorité** : le ressenti et la cadence avant la durée du chantier. Les choix du plan 1 sont faits d'abord pour le rythme, parce qu'une IA lente qui sait dépasser n'apporte rien.
- **Hors périmètre** :
  - arrêts aux stands, stratégie de pneus et de carburant ;
  - apprentissage par renforcement ;
  - modification de la physique.
- **Aspiration : dans le périmètre, au plan 3.** La physique modélise le sillage (`AeroWakeField`, `AerodynamicsModel`). Il n'y a rien à modéliser : l'IA doit seulement en tenir compte pour dépasser.
- **Décisions de l'utilisateur (2026-12-21)** :
  - le niveau va de 0 à 100 dans le launcher, et le niveau 100 est à environ 1 % du tour optimal calculé par le jeu ;
  - chaque IA a sa personnalité : rythme, agressivité, régularité, pluie ;
  - les 3 plans s'enchaînent dans l'ordre rythme, perception, course.

## Contraintes dures

- **Physique pure.** L'IA ne commande que le volant, les pédales et les rapports (`DriverInputs`), sans aucune aide physique.
- **Temps réel.**
  - Fréquences par défaut impératives : 1 000 Hz pour le joueur, 550 Hz pour les adversaires.
  - Aucune allocation dans le pas, et banc obligatoire, puisque le coût du pas des adversaires change.
- **Déterminisme.**
  - Personnalités et aléas tirés d'une graine : la même graine donne la même course.
  - La génération des fichiers n'a pas de budget en secondes, seulement en itérations, pour qu'elle ne dépende pas de la machine.
- **Multijoueur.** Les IA sont construites dans le monde des IA du serveur (`LocalRaceComposer`, `DedicatedServer`). Aucun client ne les calcule, et le contrat client ne change pas.
- **Architecture.** `RacingGame.AI` ne dépend que de `Session`. La mesure de capacité et le chargement des fichiers vont dans `Race.Server`, la racine de composition commune à l'hôte et au serveur dédié.

## État existant (repris par /write-plan)

- **Pilote.**
  - `AiDriver(specs, line, capability, pace, speedScale, wetGrip)` : vitesse cible = min(vitesse maximale, limite de virage) × `pace` × `speedScale[nœud]`.
  - Récupération : `StuckSeconds` vaut 2 s et `MaxRecoverySeconds` 4 s.
  - Progression : `ProgressMeters` et `LoopsCompleted`.
  - Il ne lit que `DriverObservation.Kinematics`.
- **Recherche.**
  - `OptimalLapSearch.Run(stage, specs, capability, OptimalLapOptions)` rend un `OptimalLapResult` avec `LineOffsets`, `SpeedScale`, `Pace`, `CorridorOptions`, `Capability`, `WarmupLaps`, `LapSeconds` et `CreateDriver`.
  - Options utiles : `Method` (par défaut `Learning`), `MaxIterations` 30, `MaxSeconds` 120 (budget en temps, qui rend le résultat dépendant de la machine), `Seed`, `MaxParallelism`.
  - Déterministe en parallèle comme en série.
  - Coût documenté : 0,3 à 3,5 s par tour simulé.
- **Format existant.** `OptimalTrajectory` et `OptimalTrajectoryFile` (`content/stages/<circuit>/ai/<véhicule>.optimal.json`) ne servent qu'à la méthode `Trajectory` : ils n'ont pas de `SpeedScale`.
  - Empreinte : `OptimalTrajectoryFile.ComputeSourceHash` (SHA-256 de `vehicle.json`, de `stage.json` et de la révision de l'algorithme). Signature : `PhysicsModelSignature`.
  - `TourOptimalScenarios.VerifyUpToDate` exclut Sebring, et échoue sur une empreinte périmée.
  - Aucun fichier n'est livré.
- **Capacité.**
  - `CalibrationEnvelope.MeasureEnvelope` vit dans `RacingGame.Harness`, avec `AiCapabilities.CapabilityOf`, qui garde le résultat en cache sous verrou. `DriverCapabilityProbe` en est une copie dans `Race.Dedicated`.
  - Coût : « quelques secondes » par véhicule.
- **Pluie.**
  - `WetGripField(line, TrackWaterState, specs)` est rafraîchi toutes les 5 s simulées.
  - `AiDriver.ReadsSharedTrackState` vaut vrai seulement avec ce champ.
  - L'eau n'est connue qu'à la composition : `LocalRaceComposer.ComposeAi` la reçoit par `context.Water`, puis `AiWorld.World.ConfigureTrack`.
- **Câblage.**
  - Hôte : `GameHost.AiOpponentFactory` et `OpponentPace`. `HostOptions.OpponentCapability` et `OpponentDriverFactory` sont internes.
  - Composition : `SessionCompositionRequest.OpponentDriverFactory` (`Func<int, IDriverCommandSource>`), puis `LocalRaceComposer.ComposeAi`, qui enveloppe le pilote dans `StartGateDriver` puis appelle `AiWorld.Add`.
  - Serveur dédié : `DedicatedServer.Create` ; `ServerConfig` lit `ai`, `aiVehicle`, `laps`, `weather`, etc., sans champ de niveau.
  - Launcher : `OptionCatalog.Session`, par exemple `session.raceLaps` et `session.aiPipeline`. L'aide est dans `src/RacingGame.Launcher/OptionHelp.cs`.
- **Serveur, pour les plans 2 et 3.**
  - `RaceServer.OnCarState` garde le dernier `CarStateMessage` de chaque humain : pose, vitesse, commandes.
  - `RaceTracker` fournit `Progress` (en mètres), le classement, les avertissements et `Flags` : jaune pour une voiture à moins de 8 m/s dans les 300 m devant, bleu pour un retardataire.
  - `RaceDirector` fournit les phases `Grid`, `Lights`, `Racing` et `Finishing`, `ProgressOf` et `StandingsTable`.
  - `RaceStartGate` et `StartGateDriver` gèrent le départ.
- **Contenu.**
  - Véhicules : `2024_porsche_992_gt3_r`, `indycar_2026_road`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`.
  - Circuits : `daytona`, `imola_2024`, `long_beach`, `road_atlanta`, `sebring`.
- **Tests.**
  - `AiDriverScenarios` (`Drive`, `VerifySebring`, `CapabilityOf`) et `CourseTroisToursScenarios.Run` : course d'IA à `.8`.
  - `tests/RacingGame.AI.Tests` (`AiOptimalReplayTests`, `Ia/TourOptimalScenarios`).
  - Banc : `RealtimeAdversaireTests`.

## Options (source du rythme, plan 1)

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Fichiers livrés seulement : les 20 fichiers sont générés par un outil ; sans fichier à jour, l'IA garde le comportement actuel. | Plein sur les couples livrés. | 8 prompts, environ 5 Sonnet. | Un circuit importé ou une physique modifiée font retomber l'IA à 80 % sur l'axe. | Non |
| **B. Livrés et repli** (retenue) : comme A, et sans fichier à jour, une ligne au chrono sans apprentissage est calculée au chargement et gardée en cache sur disque. | Plein, et dégradé proprement ailleurs. | 9 prompts, environ 5 Sonnet. | Quelques secondes de plus au premier chargement d'un couple. | Non |
| C. Référence du domaine, l'apprentissage par renforcement (GT Sophy, Wurman et al., *Nature* 2022) : un pilote appris par entraînement sur la physique. | Le meilleur en course, à terme. | Hors d'échelle : infrastructure d'entraînement, des mois. | Non déterministe et opaque, sans réglage de niveau simple. | Oui (déterminisme, coût) |

Les simulations courantes construisent leurs IA comme B :
- une ligne et un profil de vitesse précalculés par circuit ;
- un niveau global ;
- des personnalités par pilote, comme les fiches de talent de rFactor 2 (vitesse, agressivité, régularité, pluie, départ) ou les grilles d'IA d'iRacing (compétence, agressivité, optimisme, régularité).

Les plans 2 et 3 suivent l'architecture hiérarchique du pilotage autonome en course (Betz et al., *IEEE Open Journal of Intelligent Transportation Systems*, 2022 ; TUM, Heilmeier et al., 2019) :
- une ligne globale, celle du plan 1 ;
- un planificateur tactique à basse fréquence, qui choisit le décalage latéral et le plafond de vitesse d'après une vue de course tirée du serveur ;
- `AiDriver` comme régulateur.

## Option retenue et pourquoi

**B**, décidée par l'utilisateur le 2026-12-21.
- Le rythme est maximal sur les 20 couples livrés.
- Un circuit importé garde une IA correcte sans relancer l'outil.
- Le cache sur disque évite de payer le calcul à chaque chargement.

**Découpage en plans.**
1. **Rythme** :
   - fichier de ligne apprise et outil de génération ;
   - capacité et chargement communs dans `Race.Server` ;
   - IA locales enfin branchées ;
   - niveau et personnalités déterministes ;
   - pluie ;
   - options du launcher et du serveur dédié.
2. **Perception et évitement** :
   - vue de course par voiture, construite par le serveur une fois par lot, sans allocation, à partir de ce qu'il connaît (IA, humains, avec leur latence) ;
   - planificateur tactique : décalage latéral et distance de suivi.
3. **Course** :
   - dépassement, défense et côte-à-côte ;
   - drapeaux, départ arrêté et retour en piste ;
   - essai en réseau.

## Mesures préalables (prompt 01 du plan 1)

À Sebring, en Porsche Cup :
1. Mesurer le tour de l'IA actuelle (axe, 0,8).
2. Lancer la recherche `Learning` sans budget en temps : tour, validité, itérations et coût.
3. Faire 10 tours avec le pilote appris, en notant les pertes de contrôle.
4. Mesurer le tour en fonction d'un facteur de vitesse uniforme de 0,90 à 1,00, qui fixe le tableau des niveaux.
5. Mesurer le coût du repli : capacité et ligne au chrono.
6. Refaire les mêmes mesures sous la pluie.
7. Trouver pourquoi `VerifyUpToDate` exclut Sebring.

## Pré-mortem : causes et contre-mesures

| Cause d'une déception | Contre-mesure |
|---|---|
| La recherche ne trouve pas de tour valide sur certains couples (par exemple, la ligne complète d'Imola). | L'outil essaie tous les mélanges de ligne ; s'il échoue, il n'écrit pas de fichier et le repli s'applique. Le compte rendu liste les couples sans fichier. |
| Le pilote appris est au bord : en course, avec des pneus froids, de la gomme ou une perturbation, il sort. | Validation de 5 tours dans l'outil, puis scénario de 10 tours au niveau 100, erreurs comprises. Une marge de niveau 100 inférieure à 1 est fixée par la mesure si besoin. |
| La génération dépend de la machine. | Budget en itérations seulement (`MaxSeconds` désactivé), et un test de déterminisme sur l'ovale. |
| Les fichiers se périment à chaque calibrage de véhicule. | L'empreinte est vérifiée au chargement : un fichier périmé passe au repli avec un `AVERT`. Le test de fraîcheur avertit sans échouer, et la commande de régénération est documentée. |
| Les IA restent immobiles ou le chargement est long. | Scénario d'hôte « les IA roulent » ; capacité gardée en cache sur disque et en mémoire ; coût du repli mesuré au prompt 01. |
| Le niveau ne correspond à rien (100 trop facile, 50 injouable). | Tableau des niveaux mesuré, scénario d'ordre et d'écarts, essai en jeu aux niveaux 50, 80 et 100 contre les tours de l'utilisateur. |
| Les IA roulent en train identique. | Personnalités : rythme, régularité, erreurs, pluie. Scénario d'étalement d'au moins 0,3 %. |
| L'aléa casse le déterminisme ou alloue. | Générateur pseudo-aléatoire par pilote, sans état partagé ; scénario « même graine, même course » ; 0 allocation. |
| Les scénarios existants changent. | La personnalité est facultative : sans elle, `AiDriver` reste identique au bit près. Les scénarios d'IA existants passent inchangés. |
| La pluie rend l'IA trop rapide ou trop lente. | `WetGripField` branché, scénario de pluie, essai en jeu sous la pluie. |
| La cadence se dégrade avec 31 IA. | Banc `RealtimeAdversaire` à 1 000 et 2 000 Hz sans `AVERT` à la finalisation. |
| Plans 2 et 3 : l'IA perçoit les humains en réseau avec retard. | La vue de course utilise l'état prédit du serveur et l'âge de chaque échantillon ; scénario à 100 ms au plan 2. |

## Questions ouvertes

1. **Graine des personnalités dans le launcher.** Graine fixe au plan 1, donc la même grille à chaque course ; une option de graine pourra venir au plan 3.
2. **Marge du niveau 100.** Elle dépend de la mesure 3 du prompt 01.
