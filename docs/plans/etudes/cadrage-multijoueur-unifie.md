# Cadrage : multijoueur unifié (IA locale, IA distante et joueurs derrière une même connexion)

**Statut** : en attente de décision
**Date** : 2026-12-14

## Symptôme

Le jeu ne connaît que « le joueur + des adversaires simulés dans sa propre session ». `PhysicsSession` a un `_playerStep` et un seul `StageTiming`. Les adversaires sont des `VehicleSimulator` internes, pilotés par `AiDriver`. Il n'existe aucun chemin pour des voitures venant d'ailleurs : réseau, serveur ou replay d'une autre voiture. Ajouter le multijoueur plus tard demanderait de réécrire la session. L'objectif est que l'IA locale, l'IA distante et les joueurs humains arrivent tous par **la même interface**, et que le launcher choisisse leur provenance.

Décisions déjà prises par l'utilisateur :
- **Une seule interface côté jeu.** La connexion de course est la même pour l'IA locale, l'IA distante et les humains.
- **Un serveur de course** (directeur de course, monde des IA, relais des joueurs). Il tourne dans le processus du jeu avec un transport en mémoire, ou ailleurs avec un transport UDP.
- **L'IA locale lit les fichiers de circuit locaux.**
- **Un choix exclusif dans le launcher** : aucun adversaire, IA locale, ou serveur. Une partie en ligne ne contient jamais d'IA locale.
- **Le contre-la-montre passe aussi par un serveur de course local.** Il n'y a qu'un seul chemin.

## Réussi si

- **Scénario / mesure.** Les adversaires IA passent par la connexion et le serveur en mémoire. Le pilote reste `AiDriver`, et on mesure sur le même circuit, la même voiture et la même grille.
  - Les temps au tour des IA restent à ±0,5 % de l'existant, sur l'ovale synthétique et sur Sebring.
  - Les contacts entre le joueur et une IA, mesurés dans un scénario de choc (variation de vitesse des deux voitures, impulsion), restent à ±10 % du solveur symétrique actuel.
  - Sans adversaire, la sortie du joueur est identique au bit près à l'existant (empreinte du solveur, `TourOptimalScenarios`).
  - Le banc de cadence passe sans `AVERT` à 1 000 Hz (et 2 000 Hz) avec 31 IA.
- **Essai en jeu.** Sebring, Porsche 992 GT3 Cup, 8 IA locales choisies dans le launcher. On pousse une IA par l'arrière et on la percute sur le côté en courbe. Aucun rebond, accrochage ni téléportation perceptible, et pas de saccade des IA. Le chrono et le classement s'affichent.

## Priorité et hors périmètre

- **Priorité** : le ressenti du solo reste intact, en contacts comme en cadence, quitte à allonger le chantier.
- **Hors périmètre de ce chantier** : le transport UDP et le serveur dédié, qui feront le chantier suivant.
- **Dans le périmètre** (non exclus par l'utilisateur) :
  - le client Unreal, sans doute sans travail puisque le contrat client ne change pas ;
  - le replay de course fondé sur les états ;
  - le directeur de course complet (phases, drapeaux, pénalités).

  Ces deux derniers alourdissent le chantier : voir « Questions ouvertes ».

## Contraintes dures

- **Règles d'architecture.** `Session` ne référence pas `AI`, et seul l'hôte assemble `AI` et `Session`. Le serveur de course référence `Session` et `AI` : c'est donc une racine de composition.
  - Il faut une nouvelle catégorie dans `ProjectGraph.props`. Elle doit être déclarée dans le tableau des modules de `docs/ARCHITECTURE.md` et vérifiée par `ArchitectureScenarios.VerifyProjects`.
- **Temps réel.** Les fréquences par défaut (1 000 Hz pour le joueur, 550 Hz pour les adversaires, retour de force) sont impératives. Le banc est obligatoire, puisque la boucle temps réel change.
- **Déterminisme.**
  - Sans adversaire, la sortie reste identique au bit près.
  - Une course avec IA reste reproductible dans le mode synchrone : scénarios headless et rejeu.
  - Toute nouvelle lecture d'horloge passe par une horloge injectable, ou est inscrite dans `determinisme-adaptateurs.txt` (règle RG2009).
- **Frontière client.** `FrameView`, `OpponentView` et `SessionInfo` restent la seule entrée des clients, et l'interpolation reste dans l'hôte. Les clients Godot et Unreal n'ont pas à connaître la provenance des voitures.
- **Aucune allocation** dans le pas du solveur, et pas de verrou.

## État existant (repris par /write-plan)

- **Requête.**
  - `RacingGame.Host.SessionRequest` porte `Opponents` (une liste d'identifiants de véhicules), `RubberLevel`, `Conditions` et `Birds`.
  - Elle est lue par `HostProcessServices.LoadSessionRequest`, puis appliquée par `SessionRequest.ApplyTo` et `SessionRequestExtensions.ToStart` (`HostOptionsMapping.cs`).
- **Launcher.**
  - Les adversaires sont des descripteurs génériques de `OptionCatalog.Session` : `session.opponents` (de 0 à `OpponentViews.MaxOpponents`) et `session.opponentVehicle`.
  - `OptionCatalog.Session.BuildRequest` répète le véhicule. Il n'y a aucun code propre aux adversaires dans la page Partie.
  - `EngineSession.Launch` écrit la requête et lance le jeu.
- **Composition.**
  - `GameHost.Compose` appelle `SessionComposer.Compose(SessionCompositionRequest)`. Il passe `OpponentRequests()` (grille via `GridSpawns.Behind`) et `HostOptions.OpponentDriverFactory`, ou à défaut `GameHost.AiOpponentFactory`. Celle-ci crée un `AiDriver` avec une `RacingLine` constante et `OpponentPace` = 0,8, ou un `ParkedDriver` sans `OpponentCapability`.
  - `OpponentRequest` contient `Configuration`, `Specs`, `Spawn` et `Driver`. `PhysicsSession.AddOpponent` accepte au plus 31 adversaires (`PhysicsSession.MaxOpponents`).
- **Pas de simulation.**
  - `PhysicsSession.Step` fait avancer le joueur, puis `AdvanceOpponents`, puis `ResolveCarContacts`.
  - `OpponentScheduler` cadence les adversaires à min(550, fréquence du joueur) (`PhysicsModelRevision.OpponentHz`), avec un accumulateur entier décalé (i×618 mod F).
  - `OpponentWorkers` parallélise par grappes (`OpponentClusters.Build`, union-find sur les empreintes des roues). Le résultat est identique au bit près au chemin série. On repasse en série si `IDriverCommandSource.ReadsSharedTrackState` est vrai, ou si la gomme `DepositObserved` est activée.
  - Les adversaires partagent `TrackRubberState` et `TrackWaterState`, avec `AdvancesTrackState` = faux : seul le solveur du joueur fait avancer l'eau.
- **Contacts.**
  - `CarContactSolver.Resolve` traite des paires de sphères via `IChassisCollisionBody`, de façon symétrique. Les impulsions sont appliquées au pas suivant, sans correction de position (SI, ISO 8855).
  - `MobileObjectWorld` gère les objets mobiles.
- **État publié.**
  - `PublishedStep` contient `OpponentStates` (tableau en ligne de 31 `OpponentState`) et passe par `PublishedStepExchange` (un seul emplacement).
  - `OpponentState` contient : la pose, la vitesse, la rotation, le braquage et la suspension de chaque roue, les éclaboussures et la profondeur d'eau, `OffRoadShare01`, `WetTarmac`, `BrakeLightOn`, l'écrasement par zone, les roues cassées, le splitter et l'aileron.
  - Le régime, le rapport et l'accélérateur ne sont pas publiés.
- **Hôte vers clients.**
  - `OpponentPublisher.Fill` interpole entre les deux derniers `PublishedStep` au facteur de mélange du joueur, dans `GameHost.Tick`. `PublishExtras` remplit `FrameView.OpponentExtras`.
  - Le contrat comprend `OpponentView`, `OpponentWheel` et `OpponentExtraView` dans `FrameView.cs` et `FrameView.Parity.cs`. Le miroir C est `rg_opponent_view` dans `rg_frame_view.h`.
  - Côté Godot : `OpponentVehicleView`. Côté Unreal : `ARacingOpponentPawn`. Les deux appliquent les valeurs sans calcul.
- **Son.** Les adversaires n'ont aucun son : `GameHost.UpdateAudio` ne traite que le joueur.
- **IA.**
  - `AiDriver.GetCommand` ne lit que `DriverObservation.Kinematics` : **elle ne perçoit pas les autres voitures**.
  - Côté circuit, elle utilise `DrivableCorridor(StageSetup)`, `RacingLine` (constante ou `LineOptimizer.Optimize`), `SpeedProfile.Compute` et `DriverCapability`, mesurée par `CalibrationScenarios.MeasureEnvelope`.
  - Elle a besoin du `StagePackage` local (`stage.json`, tracé, terrain, visuel).
- **Contrôles existants.**
  - `AdversairesScenarios` vérifie le nombre d'adversaires, l'identité entre un duo et un solo, et l'absence d'allocation. Ses adversaires sont scriptés (`ConstantDriver`, `ManeuverDriver`), pas pilotés par `AiDriver`.
  - `AiDriverScenarios` vérifie l'ovale, les tours et Sebring. `TourOptimalScenarios` fige au bit près les temps de l'ovale et de la chicane.
- **Replay et état.**
  - Le replay ne contient que les commandes du joueur. Au rejeu, les adversaires sont recomposés et leur IA est re-simulée.
  - **Aucun scénario connu ne vérifie le rejeu au bit près d'une course avec IA.**
  - `PhysicsSession.SaveState` et `LoadState` (`ISimulationStateStore`) couvrent le joueur, les adversaires, l'eau, la gomme, le chrono, les pneus, les objets mobiles et l'ordonnanceur, mais pas l'état interne des pilotes.
- **Boucle.**
  - `RealtimePhysicsLoop` reçoit `RealtimeLoopOptions(HighPriority, AffinityCore, MaxCatchUpBatches, Clock)`, avec une horloge injectable.
  - `StartOffline` et `AdvanceOffline` font avancer la simulation sans thread dédié. `GameHost.Start` les choisit si `HostOptions.OfflineStep` est vrai.
- **Règles.**
  - `ProjectGraph.props` est la seule source du graphe des projets (RG0001), et `GardeFous.targets` impose 500 lignes au plus par fichier (RG0008).
  - Les listes `BannedSymbols.*.txt` et `determinisme-adaptateurs.txt` (RG2009, lue par `DeterminismAnalyzer`) restent à respecter.
  - Aucune catégorie « serveur » ni « réseau » n'existe encore.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| **A. Façade minimale.** `IRaceConnection` en mémoire enveloppe les adversaires actuels, qui restent simulés dans `PhysicsSession`. | Parité au bit près, contacts inchangés. | 4 à 5 prompts, tous en Sonnet. | Le solo n'emprunte pas le chemin du réseau (voitures fantômes, échange des contacts) : il faudra le construire et le tester au chantier UDP, sans filet. | Non, mais elle ne répond pas à « pas de distinction ». |
| **B. Demande telle quelle.** Le monde des IA tourne dans `RaceServer` sur **son propre thread**, avec un transport en mémoire asynchrone, des voitures fantômes et des contacts asymétriques. | Même chemin que le réseau. | 9 à 12 prompts, Sonnet avec 1 à 2 prompts délicats. | Gigue entre threads, solo non reproductible en temps réel, contacts retardés d'un temps variable : risque direct sur le ressenti, qui est la priorité. | Non. |
| **C. Référence du domaine.** C'est le schéma du « serveur d'écoute » (*listen server*) avec rebouclage local, utilisé par Quake et par les serveurs d'écoute d'Unreal. Avec un transport en mémoire **synchrone**, le serveur local avance dans le thread de simulation, au même pas que la session, avec une latence fixe d'un lot. Le chemin est le même que le réseau : voitures fantômes, échange des contacts, messages datés au pas. | Même chemin que le réseau, déterministe, latence fixe d'environ 1 ms. Le parallélisme des IA garde `OpponentWorkers`. | 8 à 10 prompts, Sonnet avec 1 prompt délicat (contacts). | Inconnue : la qualité des contacts asymétriques avec 1 ms de retard. Le coût processeur des voitures fantômes en plus du monde des IA. | Non. |

Contrôles éliminatoires :
- **A, B et C respectent les règles d'architecture**, avec `RaceServer` comme racine de composition.
- **Sans adversaire, la sortie reste identique au bit près** dans les trois options.
- **B** est la seule à dégrader la reproductibilité et la stabilité de cadence. Elle n'est pas éliminée, mais elle s'oppose à la priorité « ressenti solo intact ».

## Option retenue et pourquoi

**Recommandation : C**, en attente de la décision de l'utilisateur.
- Elle exerce en solo, à chaque partie, tout ce dont le réseau aura besoin : voitures fantômes, échange des contacts, messages datés, directeur de course.
- Elle garde le déterminisme et la cadence, sans thread supplémentaire.
- Passer plus tard au thread dédié de l'option B reste possible sans changer l'interface : il suffit de changer l'ordonnancement du transport en mémoire. On le fera si le coût processeur l'exige.
- Elle laisse de côté l'exécution réellement parallèle des IA par rapport au joueur.

**Inconnue décisive** : la qualité des contacts asymétriques. Il faut la mesurer avant de figer le reste (voir ci-dessous).

## Mesures préalables (premier prompt du plan)

1. **Contacts.** Un scénario headless de choc arrière et de choc latéral en courbe compare `CarContactSolver` symétrique à un contact asymétrique, en deux variantes :
   - la voiture fantôme est prédite ;
   - l'impulsion est renvoyée au monde des IA avec 1 lot de retard.

   On mesure la variation de vitesse des deux voitures, l'impulsion totale et l'interpénétration maximale. Seuil d'acceptation : ±10 %. Si le seuil n'est pas tenu, on revoit C (par exemple, contacts entre le joueur et une IA locale résolus dans le serveur) avant d'écrire la suite.
2. **Reproductibilité actuelle.** Une course avec 8 `AiDriver` sur l'ovale est rejouée deux fois. Les poses de tous les adversaires sont-elles identiques au bit près ? Le résultat fixe la référence de parité.
3. **Coût.** Le banc mesure le coût du pas avec 31 IA, avant le changement, comme référence.

## Pré-mortem : causes et contre-mesures

| Cause d'une déception | Contre-mesure |
|---|---|
| Les contacts asymétriques semblent mous ou rebondissent. | Scénario de choc (mesure 1), critère de sortie à ±10 %, essai en jeu « pousser une IA ». |
| La cadence se dégrade avec 31 IA (voitures fantômes en plus du monde des IA). | Banc obligatoire à 1 000 et 2 000 Hz, 31 IA, sans `AVERT`. Les voitures fantômes ne simulent pas de physique. |
| Le temps au tour des IA dérive (état de piste partagé, ordonnancement à 550 Hz modifié). | Scénario de parité des temps au tour à ±0,5 %. Le monde des IA en mémoire lit les mêmes `TrackRubberState` et `TrackWaterState`. |
| Le comportement réseau n'est pas testé avant UDP. | Le transport en mémoire accepte une latence, une gigue et des pertes injectées. Un scénario à 100 ms vérifie l'absence de téléportation et de divergence. |
| La frontière client casse Unreal. | `FrameView` est inchangé et l'interpolation reste dans l'hôte. Contrôles « frontière » et `OpponentAlignmentTest`. |
| Les messages d'état ne suffiront pas au son des adversaires ni au réseau. | Le message d'état d'une voiture porte dès maintenant le régime, le rapport, l'accélérateur et le braquage, même s'ils ne sont pas encore affichés. |
| Les replays de course deviennent inutilisables. | Le rejeu reste synchrone et déterministe. Le replay fondé sur les états forme un incrément du plan. |
| Le contre-la-montre est modifié par le passage obligatoire par `RaceServer`. | Contrôle au bit près sans adversaire (`TourOptimalScenarios`, empreinte du solveur). |
| Le fichier `PhysicsSession` grossit au-delà de 500 lignes. | `AdvanceOpponents`, `OpponentWorkers` et `OpponentScheduler` sortent de la session vers le monde des IA. |

## Questions ouvertes

1. **Le découpage.** Le directeur complet (drapeaux, pénalités) et le replay fondé sur les états restent dans le périmètre. Avec le cœur, le total dépasse les 10 prompts d'un seul plan. Proposition : un plan 1 pour la connexion, le serveur en mémoire et l'IA locale à parité, avec un directeur minimal (phases et classement). Puis un plan 2 pour le directeur complet et le replay fondé sur les états, avant le chantier UDP.
2. **Le projet et sa catégorie.** Un seul projet `RacingGame.Race` (contrat de connexion et serveur), ou deux projets séparés : le contrat de connexion, référencé par l'hôte, et le serveur, référencé par l'hôte et plus tard par le serveur dédié ?
3. **L'état de piste en réseau.** En mémoire, le monde des IA partage l'eau et la gomme du joueur. À distance, qui fait foi : le serveur, qui diffuse, ou chaque client localement ? À décider au chantier UDP, mais l'interface doit le permettre.
4. **La perception de l'IA.** Elle ne voit pas les autres voitures. On garde ce comportement pour la parité. L'évitement est un chantier distinct.
