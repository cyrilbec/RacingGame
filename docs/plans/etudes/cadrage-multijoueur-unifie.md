# Cadrage : multijoueur unifié (IA locale, IA distante et joueurs derrière une même connexion, jusqu'au réseau)

**Statut** : décidé (C)
**Date** : 2026-12-14 (mise à jour le 2026-12-20 : état existant revérifié, questions ouvertes 1 et 2 tranchées, découpage du plan 1)
**Plan 1** : [`docs/plans/archives/136-multijoueur-unifie`](../archives/136-multijoueur-unifie/index.md)

**Schémas** (images SVG dans [`docs/schemas/`](../../schemas/)) :
- [vue d'ensemble](../../schemas/multijoueur-01-vue-ensemble.svg)
- [déploiements](../../schemas/multijoueur-02-deploiements.svg)
- [pas à latence fixe](../../schemas/multijoueur-03-pas-latence-fixe.svg)
- [contacts et rollback](../../schemas/multijoueur-04-contact-rollback.svg)
- [replay hybride](../../schemas/multijoueur-05-replay-hybride.svg)
- [feuille de route](../../schemas/multijoueur-06-feuille-de-route.svg)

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
  - **Replay hybride.** Une course de 8 IA avec contacts est enregistrée puis relue.
    - La voiture du joueur, re-simulée à partir de ses commandes et des impulsions extérieures enregistrées, est identique au bit près à la course d'origine.
    - Les poses des IA relues à partir des états restent à moins de 1 cm de l'original, interpolation comprise.
    - Les replays de commandes existants (versions 3 à 6) se relisent sans changement.
- **Essai en jeu.** Sebring, Porsche 992 GT3 Cup, 8 IA locales choisies dans le launcher. On pousse une IA par l'arrière et on la percute sur le côté en courbe. Aucun rebond, accrochage ni téléportation perceptible, et pas de saccade des IA. Le chrono s'affiche (le classement officiel arrive avec le directeur complet du plan 2).
- **Réseau, scénario et mesure (plan 3 sur le transport en mémoire, puis plan 4 en UDP réel).** Un serveur et deux clients sans rendu tournent sur la même machine. Ils sont d'abord reliés par le transport en mémoire, puis par UDP réel en boucle locale, avec une latence injectée de 100 ms ± 20 ms et 2 % de pertes.
  - **Position des voitures distantes** : hors contact, l'écart entre la position affichée et la position réelle reste sous 0,5 m à 250 km/h, prédiction comprise.
  - **Contacts en réseau** : la variation de vitesse et l'impulsion restent à ±20 % du contact symétrique, rollback compris.
  - **Bande passante** : avec 32 voitures, chaque client reçoit moins de 1 Mbit/s. Le serveur envoie moins de 5 Mbit/s au total avec 8 joueurs humains, ce qui permet d'héberger sur une connexion domestique.
  - **Cadence** : le banc passe à 1 000 et 2 000 Hz sans `AVERT` côté client, même pendant un rollback.
  - **Vérification des tours** : le serveur re-simule au bit près un tour envoyé sous forme de replay hybride.
- **Réseau, essai en jeu.** Deux PC sur le réseau local, Sebring, 2 joueurs humains et 14 IA du serveur, une course de 10 tours.
  - Un contact roue contre roue entre les deux humains est cohérent sur les deux écrans.
  - Une déconnexion puis une reconnexion pendant la course ne bloque ni la course ni l'autre joueur.
  - Le même essai est refait avec un serveur dédié lancé seul, et avec un hébergement depuis le launcher.

## Priorité et hors périmètre

- **Priorité** : le ressenti du solo reste intact, en contacts comme en cadence, quitte à allonger le chantier.
- **Dans le périmètre depuis l'ajout de l'utilisateur** : le **multijoueur complet en réseau**, avec le transport UDP, le serveur dédié, l'hébergement, les contacts et le rollback. Sa logique se construit sans réseau au plan 3, puis l'UDP arrive aux plans 4 et 5 (voir la section « Multijoueur en réseau »).
- **Hors périmètre** :
  - la traversée de NAT, les relais et le serveur maître (liste publique des parties) ;
  - la recherche automatique d'adversaires (*matchmaking*), les comptes de joueurs et les classements en ligne ;
  - les grilles de plus de 32 voitures ;
  - l'évitement des autres voitures par l'IA.
- **Dans le périmètre** (non exclus par l'utilisateur) :
  - le client Unreal, sans doute sans travail puisque le contrat client ne change pas ;
  - le **replay hybride**, **dans le plan 1** par décision de l'utilisateur (voir la section « Replay hybride ») ;
  - le directeur de course complet (phases, drapeaux, pénalités), dans le plan 2 (voir « Questions ouvertes »).

## Replay hybride (décidé, plan 1)

On complète le replay de commandes, on ne le remplace pas. Il garde trois usages qu'un replay d'états ne permet pas : la vérification des tours, la re-simulation avec un nouveau solveur (calibration, `--ai-lap --record`, scénarios de rejeu) et une petite taille.

Un même fichier, sous une nouvelle version de format, contient :
1. **les états de toutes les voitures** à environ 60 Hz, quantifiés et compressés comme le flux de commandes. Ils servent à revoir la course et à alimenter les voitures fantômes, y compris le fantôme du meilleur tour ;
2. **les commandes du joueur** à la fréquence de la physique, comme dans le format actuel (`ReplayFile`, `ReplayRecorder`) ;
3. **les impulsions extérieures reçues par la voiture du joueur**, datées au pas : contacts avec les autres voitures et avec les objets mobiles.

La conséquence : la voiture du joueur se re-simule au bit près **même si les autres voitures ne sont pas reproductibles** (IA sur un thread asynchrone dans l'option B, ou réseau plus tard). Le tour reste donc vérifiable.

Deux limites à traiter dans le plan :
- **L'état de piste.** Si les autres voitures modifient l'état de piste lu par le joueur (dépôt de gomme partagé, `DepositObserved`), il faut l'enregistrer ou le figer pendant la session.
- **La re-simulation complète d'une course** à plusieurs voitures n'est garantie que dans le mode synchrone.

**Effet sur la décision entre B et C.** Avec le replay hybride, la reproductibilité ne pèse plus contre l'option B. Le choix ne dépend plus que du ressenti des contacts (latence fixe ou variable) et du coût processeur.

## Contraintes dures

- **Règles d'architecture.** `Session` ne référence pas `AI`, et seul l'hôte assemble `AI` et `Session`. Le serveur de course référence `Session` et `AI` : c'est donc une racine de composition.
  - Il faut une nouvelle catégorie dans `ProjectGraph.props`. Elle doit être déclarée dans le tableau des modules de `docs/ARCHITECTURE.md` et vérifiée par `ArchitectureScenarios.VerifyProjects` (`tests/RacingGame.Architecture.Tests/Projets/ArchitectureScenarios.cs`).
- **Temps réel.** Les fréquences par défaut (1 000 Hz pour le joueur, 550 Hz pour les adversaires, retour de force) sont impératives. Le banc est obligatoire, puisque la boucle temps réel change.
- **Déterminisme.**
  - Sans adversaire, la sortie reste identique au bit près.
  - Une course avec IA reste reproductible dans le mode synchrone : scénarios headless et rejeu.
  - Toute nouvelle lecture d'horloge passe par une horloge injectable, ou est inscrite dans `determinisme-adaptateurs.txt` (règle RG2009).
- **Frontière client.** `FrameView`, `OpponentView` et `SessionInfo` restent la seule entrée des clients, et l'interpolation reste dans l'hôte. Les clients Godot et Unreal n'ont pas à connaître la provenance des voitures.
- **Aucune allocation** dans le pas du solveur, et pas de verrou.
- **Réseau.**
  - Le paquet LiteNetLib est déclaré dans `ProjectGraph.props` (champ `Packages`), dans le seul projet de transport.
  - Les lectures d'horloge et de sockets passent par des adaptateurs inscrits dans `determinisme-adaptateurs.txt` (RG2009).
  - Le thread de simulation ne fait jamais d'entrée-sortie réseau : les échanges passent par des tampons sans verrou, sur le modèle de `PublishedStepExchange`.
  - Le serveur dédié ne dépend d'aucun moteur de rendu, d'aucun son et d'aucun matériel. Il doit compiler et tourner sous Windows et sous Linux.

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
  - `PhysicsSession.AdvanceCore` (appelé par `Advance` et `AdvanceBatch`, une fois par pas du lot) fait avancer le joueur, puis `AdvanceOpponents`, puis `ResolveCarContacts`. Le joueur et les adversaires sont donc entrelacés **pas par pas** (deux fois par lot à 2 000 Hz).
  - `OpponentWorkers.cs` est une partie de `PhysicsSession` (classe partielle), et `PhysicsSession.cs` fait déjà 500 lignes, la limite RG0008.
  - Depuis le plan 123, les adversaires ont 10 éléments de brosse par pneu (`PhysicsModelRevision.OpponentElementCount`), contre 32 pour le joueur.
  - `OpponentScheduler` cadence les adversaires à min(550, fréquence du joueur) (`PhysicsModelRevision.OpponentHz`), avec un accumulateur entier décalé (i×618 mod F).
  - `OpponentWorkers` parallélise par grappes (`OpponentClusters.Build`, union-find sur les empreintes des roues). Le résultat est identique au bit près au chemin série. On repasse en série si `IDriverCommandSource.ReadsSharedTrackState` est vrai, ou si la gomme `DepositObserved` est activée.
  - Les adversaires partagent `TrackRubberState` et `TrackWaterState`, avec `AdvancesTrackState` = faux : seul le solveur du joueur fait avancer l'eau.
  - **Toutes les voitures modifient l'état de piste** : chaque roue dépose de la gomme (`TrackRubberState.DepositFromWheel`) et déplace de l'eau. Les déplacements d'eau des adversaires passent par un `WheelVolumeJournal` par adversaire, rejoué dans l'ordre des indices après la phase des adversaires (`TrackWaterState.ReplayJournal`).
- **Contacts.**
  - `CarContactSolver.Resolve(bodies, centers, radii, count)` traite des paires de sphères via `IChassisCollisionBody`, de façon symétrique et couplée (jusqu'à 8 points par paire, 8 itérations). Il corrige d'abord les positions (tolérance 1 cm, 50 %, à l'horizontale), puis applique les impulsions normales et de frottement, et plafonne l'énergie (SI, ISO 8855).
  - Les effets sont stockés dans `VehicleSimulator` (`_pendingLinearVelocity`, `_pendingAngularVelocity`, `_pendingPositionShift`) et appliqués au début du pas suivant (`ApplyPendingContact`).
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
- **Contrôles existants** (ancienne suite headless supprimée au plan 127 : les scénarios réutilisés restent dans `src/RacingGame.Harness`, appelés par des tests xUnit sous `tests/`).
  - `AdversairesScenarios` vérifie le nombre d'adversaires, l'identité entre un duo et un solo (`SoloIdentical`) et l'absence d'allocation. Ses adversaires sont scriptés (`ConstantDriver`, `ManeuverDriver`), pas pilotés par `AiDriver`. `ParallelismeScenarios` vérifie l'égalité au bit entre les chemins parallèle et série (`tests/RacingGame.Reference.Tests/Ports/RealtimeAdversaireTests.cs`).
  - `AiDriverScenarios` (`ProfileAndLaps`, `VerifyCorridors`) vérifie l'ovale et les couloirs (`tests/RacingGame.AI.Tests/AiOptimalReplayTests.cs`). Aucun test de temps au tour d'IA à Sebring n'existe.
  - `TourOptimalScenarios.VerifyUpToDate` vérifie l'empreinte source des fichiers `*.optimal.json` ; ses constantes de temps figés ne sont pas comparées. L'empreinte du solveur est `SolverFingerprintScenarios` (`fingerprints/solver-m1.json`, `tests/RacingGame.Reference.Tests/Determinisme/DeterminismeTests.cs`).
  - Banc avec 31 adversaires : `RealtimeAdversaireTests.AdversairesScenarios_CircuitLoad` (`tests/RacingGame.Bench/Ports/`, 2 000 Hz, sans seuil).
- **Replay et état.**
  - Format actuel : version 6 (`ReplayFile.CurrentFormatVersion`, lisible depuis la version 3). Le replay ne contient que les commandes du joueur, en blocs de 1 024 pas (`ReplayRecorder`, préremplis pour 300 s par l'hôte), compressés par Brotli. La grille de gomme de départ est un fichier annexe `.rubber.bin`.
  - **Un rejeu ne recrée pas d'adversaires** (`HostReplays`, et l'hôte n'enregistre qu'en l'absence de rejeu) : le replay actuel ne couvre que la voiture du joueur.
  - **Aucun scénario connu ne vérifie le rejeu au bit près d'une course avec IA.**
  - `PhysicsSession.SaveState` et `LoadState` (`ISimulationStateStore`) couvrent le joueur, les adversaires, l'eau, la gomme, le chrono, les pneus, les objets mobiles et l'ordonnanceur, mais pas l'état interne des pilotes.
  - `VehicleSimulator.SaveState` et `LoadState` existent pour une seule voiture, mais sans l'état de piste ni le chrono : la restauration du seul joueur n'est pas cohérente avec la session telle quelle.
- **Boucle.**
  - `RealtimePhysicsLoop` reçoit `RealtimeLoopOptions(HighPriority, AffinityCore, MaxCatchUpBatches, Clock)`, avec une horloge injectable.
  - `StartOffline` et `AdvanceOffline` font avancer la simulation sans thread dédié. `GameHost.Start` les choisit si `HostOptions.OfflineStep` est vrai.
- **Règles.**
  - `ProjectGraph.props` est la seule source du graphe des projets (RG0001), et `GardeFous.targets` impose 500 lignes au plus par fichier (RG0008).
  - Les listes `BannedSymbols.*.txt` et `determinisme-adaptateurs.txt` (RG2009, lue par `DeterminismAnalyzer`) restent à respecter.
  - Aucune catégorie « serveur » ni « réseau » n'existe encore. Catégories en usage : outils, contrat, contrat du launcher, chargeur, client, cœur, hôte, composition, natif.
  - `InternalsVisibleTo` n'est permis que vers `Harness`, `Bench` et les projets de tests : le serveur ne peut pas utiliser les membres internes de `Session`.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| **A. Façade minimale.** `IRaceConnection` en mémoire enveloppe les adversaires actuels, qui restent simulés dans `PhysicsSession`. | Parité au bit près, contacts inchangés. | 4 à 5 prompts, tous en Sonnet. | Le solo n'emprunte pas le chemin du réseau (voitures fantômes, échange des contacts) : il faudra le construire et le tester au chantier UDP, sans filet. | Non, mais elle ne répond pas à « pas de distinction ». |
| **B. Demande telle quelle.** Le monde des IA tourne dans `RaceServer` sur **son propre thread**, avec un transport en mémoire asynchrone, des voitures fantômes et des contacts asymétriques. | Même chemin que le réseau. | 9 à 12 prompts, Sonnet avec 1 à 2 prompts délicats. | Gigue entre threads, solo non reproductible en temps réel, contacts retardés d'un temps variable : risque direct sur le ressenti, qui est la priorité. | Non. |
| **C. Référence du domaine.** C'est le schéma du « serveur d'écoute » (*listen server*) avec rebouclage local, utilisé par Quake et par les serveurs d'écoute d'Unreal. Avec un transport en mémoire **synchrone**, le serveur local avance dans le thread de simulation, au même pas que la session, avec une latence fixe d'un lot. Le chemin est le même que le réseau : voitures fantômes, échange des contacts, messages datés au pas. | Même chemin que le réseau, déterministe, latence fixe d'environ 1 ms. Le parallélisme des IA garde `OpponentWorkers`. | 8 à 10 prompts, Sonnet avec 1 prompt délicat (contacts). | Inconnue : la qualité des contacts asymétriques avec 1 ms de retard. Le coût processeur des voitures fantômes en plus du monde des IA. | Non. |

Contrôles éliminatoires :
- **A, B et C respectent les règles d'architecture**, avec `RaceServer` comme racine de composition.
- **Sans adversaire, la sortie reste identique au bit près** dans les trois options.
- **B** est la seule à exposer la stabilité de cadence et le ressenti des contacts à la gigue entre threads. Elle n'est pas éliminée, mais elle s'oppose à la priorité « ressenti solo intact ». Sa perte de reproductibilité est compensée par le replay hybride : la voiture du joueur reste re-simulable au bit près.

## Option retenue et pourquoi

**Décidé : C** (décision de l'utilisateur du 2026-12-14). L'option B est écartée : sa seule contribution propre, le parallélisme réel du monde des IA, est obtenue de façon reproductible par la variante en pipeline ci-dessous.
- C exerce en solo, à chaque partie, tout ce dont le réseau aura besoin : voitures fantômes, échange des contacts, messages datés, directeur de course.
- Elle garde le déterminisme et la cadence.
- Cette option est aussi la plus proche de la pratique du domaine :
  - les simulations courantes (Assetto Corsa, ACC, iRacing hors ligne) calculent l'IA dans le pas physique du joueur, avec un parallélisme synchronisé à chaque pas ;
  - rFactor 2 et LMU font tourner le solo sur un serveur local ;
  - aucune simulation majeure connue ne fait tourner l'IA sur un thread libre.

  Ces informations viennent de connaissances générales et n'ont pas été vérifiées par une source pendant ce cadrage.

**Inconnue décisive** : la qualité des contacts asymétriques. Il faut la mesurer avant de figer le reste (voir ci-dessous).

### Exigence de conception : une latence fixe paramétrable

Le transport en mémoire livre chaque message **à un pas fixé à l'avance** : le pas d'émission plus L lots, avec L entier et configurable (L = 1 par défaut). Jamais « dès qu'il arrive ». Ce choix garantit la reproductibilité dans tous les modes ci-dessous, et le même code servira le réseau, où L sera estimé et variable, mais daté.

### Variante en pipeline (plan 1 : conception ; mise en service selon le banc)

- **Mode synchrone** (livré en premier) : le monde des IA avance dans le thread de simulation, après le joueur, avec une latence d'un lot.
- **Mode en pipeline** :
  - le monde des IA calcule son pas N sur un thread dédié, pendant que le joueur calcule le sien ;
  - chacun lit l'état de l'autre au pas N−1 ;
  - un rendez-vous a lieu à chaque lot, sur le modèle de la barrière d'`OpponentWorkers`.

  Le résultat doit être **identique au bit près au mode synchrone avec la même latence L**. C'est le critère de sortie.
- **Activation** : seulement si le banc montre que le coût du pas avec 31 IA en mode synchrone menace la cadence à 1 000 ou 2 000 Hz.
  - Le plan 1 prévoit l'interface d'ordonnancement et le scénario d'égalité au bit près.
  - La mise en service peut attendre si le banc ne l'exige pas.
- **Risque** : si le monde des IA prend du retard, le joueur attend au rendez-vous, comme avec les workers actuels. Le banc est obligatoire et aucun `AVERT` n'est toléré.

### Rollback de la voiture du joueur (chantier UDP ; prérequis dans le plan 1)

- **Principe** (*rollback netcode*, GGPO) : quand un événement de contact arrive en retard, la voiture du joueur :
  - restaure son état N pas en arrière (`PhysicsSession.SaveState` et `LoadState`, `ISimulationStateStore`) ;
  - applique l'impulsion au pas où elle a eu lieu ;
  - re-simule jusqu'au présent.
- **Usage** :
  - inutile en solo, puisque la latence fixe d'un lot rend les événements toujours à l'heure ;
  - indispensable en réseau, avec 20 à 150 ms de latence.
- **Prérequis dans le plan 1** :
  - les événements de contact sont datés au pas d'origine et portent l'impulsion complète (point, normale, impulsion) ;
  - la voiture du joueur peut être sauvegardée seule, dans un tampon circulaire et sans allocation ;
  - la mesure du coût est faite (voir « Mesures préalables »).
- **Limites** :
  - le couple de retour de force déjà envoyé ne peut pas être annulé : il faut lisser la correction, et le chantier UDP précisera comment ;
  - l'état de piste partagé (gomme) doit être restauré avec la voiture, ou figé pendant la fenêtre de rollback.
- **Au chantier UDP également** : la prédiction des voitures distantes par leurs commandes, avec un modèle simplifié, plutôt que par simple extrapolation de leur mouvement. Pour la préparer, les messages d'état transportent dès le plan 1 les dernières commandes de chaque voiture.

### Compléments de la revue d'architecture (2026-12-14)

La relecture critique de l'option C a trouvé trois trous de conception et un manque de sécurité. Ils sont tranchés ici pour que `/write-plan` ne parte pas d'inconnues.

#### 1. Arbitrage des contacts (plan 1)

**Problème** : deux jeux peuvent détecter le même contact, chacun avec sa propre prédiction de l'autre voiture. Il y a alors deux risques :
- l'impulsion est appliquée deux fois ;
- les deux impulsions ne sont pas opposées, et la quantité de mouvement n'est plus conservée.

**Règle : un seul résolveur par paire de voitures.** Il envoie à l'autre l'impulsion exactement opposée, datée au pas du contact.

| Paire | Résolveur | Raison |
|---|---|---|
| IA contre IA | Monde des IA, avec `CarContactSolver` symétrique, comme aujourd'hui | Les deux corps sont dans le même monde. |
| Humain contre IA | Jeu de l'humain | L'humain ressent le contact au pas même, retour de force compris. L'IA reçoit l'impulsion opposée L lots plus tard. |
| Humain contre humain (plan 3) | Participant au plus petit `ParticipantId` | Règle connue des deux côtés sans échange. |
| Voiture contre objet mobile ou décor | Propriétaire de la voiture | Inchangé (`MobileObjectWorld`). |

**Ce que fait l'autre côté** (en réseau, plan 3) :
- il peut appliquer une impulsion **provisoire** calculée avec sa propre prédiction, pour ne pas laisser les voitures s'interpénétrer pendant la latence ;
- à l'arrivée de l'impulsion du résolveur, le rollback **remplace** l'impulsion provisoire par celle-ci, au pas du contact ;
- en solo, avec L = 1, ce cas est négligeable, mais le code est le même.

**Message de contact** : identifiants de la paire, pas, point, normale, impulsion normale et tangentielle, identifiant du résolveur.

**Critère de sortie (plan 1)** : dans le scénario de choc, la somme des impulsions sur la paire est nulle à 1e-6 N·s près. Aucune impulsion n'est appliquée deux fois, ce qu'on vérifie avec un compteur par paire et par pas.

#### 2. Déterminisme entre machines (plan 1, mesure 5)

**Problème** : la vérification des tours par le serveur suppose que le serveur obtient les mêmes bits que le PC du joueur. Plusieurs facteurs peuvent faire diverger les résultats :
- des processeurs différents ;
- Windows ou Linux ;
- les choix d'instructions vectorielles (AVX) et de fusion des multiplications-additions (FMA) faits par le compilateur JIT de .NET.

La « signature du mode de calcul » de l'en-tête du replay montre que ce risque est déjà connu.

**Mesure, au plan 1 et non au plan 4.** La même suite tourne sur au moins deux machines :
- Windows x64 et Linux x64, et un processeur ARM64 si on en dispose ;
- la suite comprend l'empreinte du solveur, les temps figés de `TourOptimalScenarios`, et le rejeu d'un tour d'IA et d'un tour avec contacts.

**Décision selon le résultat :**
- **identique au bit près** : la vérification des tours est exacte ;
- **sinon** : on fige un mode de calcul commun (pas de fusion FMA, chemin vectoriel fixe, réglages du runtime documentés), puis on mesure à nouveau ;
- **sinon, en dernier recours** : la vérification se fait avec une tolérance (écart de position par tour, écart de temps au tour). Les seuils seront fixés au plan 4, et la vérification sera documentée comme non exacte.

La mesure est manuelle, faute d'intégration continue. Elle doit être consignée avant d'écrire le plan 4.

#### 3. Rollback hors budget (plan 3)

**Problème** : re-simuler 100 pas de physique complète pendant le reste d'un lot de 1 ms est probablement impossible.

**Stratégie, en trois niveaux, avec les coûts de la mesure 4** (coût c d'un pas re-simulé, temps libre f d'un lot) :
1. **Rollback immédiat** si la re-simulation de D pas tient dans le temps libre du lot en cours (c × D ≤ f).
2. **Rollback étalé** sinon :
   - une **copie fantôme** de la voiture locale est restaurée au pas du contact ;
   - elle re-simule sur un thread de travail, pendant k lots ;
   - pendant ce temps, la voiture principale continue sans correction ;
   - quand la copie a rattrapé le présent, on bascule sur son état **à un pas daté**, puis on lisse l'écart de pose ;
   - la condition de rattrapage est k ≥ c × D / (1 ms − c) ;
   - le pas de bascule est enregistré dans le replay hybride : le résultat reste reproductible.
3. **Au-delà de la profondeur maximale Dmax**, fixée par la mesure 4 : l'impulsion est appliquée au présent, puis lissée.

**Retour de force** : la correction du couple suit une rampe. Critère de sortie : pendant un rollback, la variation de couple due à la correction reste sous 10 % du couple maximal par tranche de 10 ms, et le banc ne montre aucun `AVERT`.

#### 4. Jeton de session (protocole conçu au plan 3, mis en œuvre au plan 4)

**Problème** : LiteNetLib n'authentifie ni ne chiffre par défaut. Avec une connexion par adresse IP, un tiers peut rejoindre une partie ou se faire passer pour un joueur.

**Mesures :**
- **Clé de partie** : à chaque session, le serveur tire une clé aléatoire. Le launcher de l'hôte l'affiche dans un code de connexion (adresse, port et clé). Une demande de connexion sans la bonne clé est refusée dès la poignée de main.
- **Jeton par participant** : à l'arrivée d'un joueur, le serveur émet un jeton et l'associe à la connexion LiteNetLib. Le serveur ignore tout message qui prétend venir d'un autre participant que celui de sa connexion. Le jeton sert aussi à la reconnexion.
- **Messages fiables** : contacts, événements et tours soumis à vérification portent une signature HMAC-SHA256, tronquée, calculée avec une clé dérivée du jeton. Les états à 60 Hz ne sont pas signés, mais ils sont liés à la connexion.
- **Hors périmètre** : le chiffrement des échanges. On le reconsidérera si la traversée de NAT ou les parties publiques arrivent.
- **Déterminisme** : le tirage aléatoire de la clé et du jeton est un adaptateur à inscrire dans `determinisme-adaptateurs.txt` (RG2009).

## Multijoueur en réseau (plans 3 à 5, d'abord sans réseau)

### Choix décidés par l'utilisateur (2026-12-14)

| Sujet | Décision |
|---|---|
| Portée | Réseau local et connexion par adresse IP ou nom. Internet fonctionne si l'hôte ouvre son port. Pas de relais ni de serveur maître. |
| Transport | **LiteNetLib** (licence MIT, C#, sans bibliothèque native) : canaux UDP fiables et non fiables. |
| Grille | **32 voitures au plus**, humains et IA compris : la limite actuelle (31 adversaires et le joueur, `OpponentViews.MaxOpponents`). Le contrat client ne change pas. |
| État de piste | **Le serveur fait foi et diffuse** la météo, l'eau et la gomme. Tous les clients roulent sur la même piste. |

### Architecture

- **Le transport se branche derrière `IRaceConnection`.** Le transport UDP s'ajoute à côté du transport en mémoire. Ni le jeu ni `RaceServer` ne changent de code selon le transport choisi.
- **Le protocole.**
  - Il est versionné, et vérifié à la connexion avec les empreintes SHA-256 des voitures et du circuit, comme `ReplayCompatibility` le fait déjà.
  - Le canal non fiable porte les états des voitures (60 Hz pour les voitures proches, moins pour les lointaines) et les dernières commandes de chaque voiture.
  - Le canal fiable porte les événements de course, les événements de contact datés au pas, les instantanés d'état de piste et les arrivées et départs des participants.
- **L'horloge.**
  - Le serveur donne la référence de pas. Chaque client estime son décalage et l'aller-retour.
  - `RealtimePhysicsLoop` corrige sa dérive par une légère correction de cadence (±0,5 %), sans jamais sauter de pas.
  - La latence L de la section « Exigence de conception » devient estimée, mais tous les messages restent datés au pas.
- **L'autorité.**
  - Chaque client fait foi pour sa propre voiture.
  - Le serveur fait foi pour la course : phases, chrono officiel, classement, pénalités et état de piste.
  - Le serveur vérifie la vraisemblance des états reçus (vitesse, accélération, téléportation, passage des portes). Il peut re-simuler un tour à partir du replay hybride : c'est la vérification des tours.
- **Les voitures distantes.** Elles sont prédites à partir de leurs commandes avec un modèle simplifié, puis la correction est lissée. L'interpolation pour le rendu reste dans l'hôte (`OpponentPublisher`), et le contrat client ne change pas.
- **Les contacts.**
  - Ils sont asymétriques, avec un échange d'impulsions datées.
  - Une impulsion qui arrive en retard déclenche un rollback de la voiture locale, borné par la mesure 4. Au-delà de cette borne, l'impulsion est appliquée au présent et lissée.
- **L'état de piste.** Le serveur fait avancer l'eau et la gomme, et diffuse des instantanés compressés à basse fréquence, ainsi qu'un instantané complet à l'arrivée d'un joueur. Côté client, ces instantanés sont appliqués entre deux pas, sans allocation.
- **Les IA en réseau.** Elles tournent dans le monde des IA du serveur, le même code que l'IA locale, et sont diffusées comme des joueurs.
- **La robustesse.**
  - Un joueur qui rejoint une course en cours reçoit un instantané complet et prend le départ depuis les stands ou en spectateur.
  - Un joueur qui perd la connexion voit sa voiture rangée ou retirée après un délai, sans bloquer la course.
  - Une reconnexion est possible pendant la session.
- **Le serveur dédié.** C'est un nouveau programme console sur le modèle du programme headless. Il compose `RaceServer` avec le transport UDP, à partir d'un fichier de configuration (circuit, grille, IA, sessions).
- **L'hébergement.** Le launcher peut créer un `RaceServer` dans le processus du jeu, avec le transport UDP ouvert : c'est le serveur d'écoute.
- **Le launcher.** Le choix « Adversaires » propose : Aucun, IA locale, Rejoindre (adresse IP ou nom), Héberger (port, nombre d'IA). Ce choix est exclusif.

### Découpage décidé : d'abord sans réseau (2026-12-14)

**Exigence de l'utilisateur** : on écrit et on implémente d'abord des plans **sans connexion réseau**.

- La **phase A** n'utilise que le transport en mémoire. Elle n'ajoute aucun paquet réseau et n'ouvre aucun socket. Tout s'y vérifie par des scénarios headless sur une seule machine.
- Le transport en mémoire **simule** le réseau : latence, gigue et pertes injectées, dérive d'horloge simulée. Toute la logique du multijoueur se construit et se teste donc en phase A.
- La **phase B** ne fait plus que brancher l'UDP et livrer les programmes.

**Phase A — sans réseau**

- **Plan 1 — Connexion et IA locale.**
  - `IRaceConnection`, le transport en mémoire synchrone et `RaceServer` avec un directeur minimal.
  - L'IA locale à parité.
  - Le replay hybride.
  - Les prérequis du pipeline et du rollback.
  - **Résultats des mesures 1 à 3** (prompt 01, « Acquis » du plan) :
    - mesure 1 (porte des contacts) : écarts max de -3,2 % sur le ΔV de B et de +3,8 % sur l'impulsion de A, dans le seuil de ±10 % ; porte franchie ;
    - mesure 2 (peloton) : reproductible au bit sur l'ovale et sur Sebring ;
    - mesure 3 (coût du pas, CircuitLoad, en µs par lot, réparti / peloton) : 1 000 Hz 584,5 / 536,8 ; 2 000 Hz 696,1 / 645,2 ; aucun `AVERT`.
- **Plan 2 — Directeur de course complet.** Phases, drapeaux, pénalités et classement officiel ([plan archivé](../archives/137-multijoueur-directeur/index.md)). Le mode en pipeline reste reporté au plan 3 (voir `contexte.md` du plan).
- **Plan 3 — Comportement réseau simulé en mémoire.** Coupé en deux : **plan 3a** ([plan archivé](../archives/138-multijoueur-reseau-simule/index.md) : défauts du transport, banc à deux clients, horloge, prédiction, rollback, contacts entre humains ; prédiction 0,247 m au plus à Sebring, horloge 5 pas d'erreur max, rollback k = 16,7 à 1 000 Hz) et **plan 3b** (piste partagée, mode en pipeline, arrivée en cours de course, déconnexion, jeton de participant, contrôles de vraisemblance ; s'écrit après le 3a) : **fait**, [plan archivé](../archives/139-multijoueur-reseau-robuste/index.md). Phase A terminée. Banc du pipeline (`RealtimeAdversaire`, `RealtimeBench`, `RollbackBench`) : passé, aucun `AVERT`. Reste au plan 4 : UDP réel, bande passante des journaux de piste (≈ 745 ko/s par client), failles de vraisemblance listées dans [ARCHITECTURE.md](../../ARCHITECTURE.md#multijoueur-réseau-plan-139).
  - **Défauts injectés** : latence, gigue et pertes dans le transport en mémoire.
  - **Voitures distantes** : prédiction par les commandes, avec une correction lissée.
  - **Horloge** : synchronisation et correction de cadence face à une dérive simulée.
  - **Contacts** : échange des impulsions avec latence, rollback de la voiture locale et lissage du retour de force.
  - **Piste partagée** : instantanés diffusés par le serveur.
  - **Robustesse et contrôle** : arrivée en cours de course, déconnexion et reconnexion simulées, contrôles de vraisemblance du serveur.

  Les critères réseau de « Réussi si » (écart de position, contacts, cadence pendant un rollback) se vérifient ici **sur le transport en mémoire**, avec 100 ms ± 20 ms et 2 % de pertes.

**Phase B — réseau.** Ces plans ne s'écrivent qu'après la livraison de la phase A.

- **Plan 4 — UDP et programmes** : [plan archivé](../archives/140-multijoueur-udp/index.md), livré. Débit mesuré : 1,65 Mo/s par serveur (2 humains, 4 IA, pluie) et 6,28 Mo/s (2 humains, 29 IA, sec), sans perte ni débordement en boucle locale. Reste au **plan 5** : réduction du débit (journaux de piste), session imposée par le serveur, mesure 5 sous Linux, seuils du mode `Tolerance` de la vérification, robustesse du contact asymétrique à la gigue (ΔV de B de 0,3 à 2 fois la référence selon la graine, voir le `contexte.md` du plan archivé, « Contact sous gigue ») et banc multijoueur non déterministe d'une exécution à l'autre dès ~96 s (travailleur de rollback cadencé par l'horloge murale, probable). Essai sur deux PC à faire par l'utilisateur avant la fusion.
  - **Transport UDP** : LiteNetLib derrière `IRaceConnection`, encodage binaire du protocole et versions.
  - **Programmes** : le serveur dédié (Windows et Linux), les options « Rejoindre » et « Héberger » du launcher, la vérification des tours sur le serveur.
  - **Vérifications** : le scénario en boucle locale UDP reprend les critères du plan 3, plus les mesures de bande passante.
- **Plan 5, s'il est nécessaire — Essais sur le réseau local et finitions.** Essais sur deux PC, réglage des fréquences d'envoi et de la quantification d'après les mesures réelles, paquet de contenu du serveur.

Ce découpage respecte la règle d'au plus deux plans écrits et non commencés : on écrit le plan 1, puis le 2 quand le 1 démarre, et ainsi de suite.

## Mesures préalables (premier prompt du plan)

Mesures 1 à 3 : prompt 01 du plan 1. Mesures 4 et 5 : premier prompt du plan 2 (décision 4 du 2026-12-20).

1. **Contacts.** Un scénario headless de choc arrière et de choc latéral en courbe compare `CarContactSolver` symétrique à un contact asymétrique, en deux variantes :
   - la voiture fantôme est prédite ;
   - l'impulsion est renvoyée au monde des IA avec 1 lot de retard.

   On mesure la variation de vitesse des deux voitures, l'impulsion totale et l'interpénétration maximale. Seuil d'acceptation : ±10 %. Si le seuil n'est pas tenu, on revoit C (par exemple, contacts entre le joueur et une IA locale résolus dans le serveur) avant d'écrire la suite.
2. **Reproductibilité actuelle.** Une course avec 8 `AiDriver` sur l'ovale est rejouée deux fois. Les poses de tous les adversaires sont-elles identiques au bit près ? Le résultat fixe la référence de parité.
3. **Coût.** Le banc mesure le coût du pas avec 31 IA, avant le changement, comme référence. Ce chiffre décide aussi de la mise en service du mode en pipeline.
4. **Coût du rollback.** On mesure la sauvegarde et la restauration de la seule voiture du joueur, puis la re-simulation de 50, 100 et 150 pas à 1 000 Hz. Cette mesure n'est pas bloquante pour le plan 1. Elle fixe la profondeur maximale de rollback possible pour le chantier UDP, ainsi que le coût c et le temps libre f utilisés par la stratégie de rollback hors budget.
5. **Déterminisme entre machines.** La suite décrite en « Compléments, point 2 » tourne sur Windows x64 et sur Linux x64. Le résultat, identique au bit près ou non, et le mode de calcul retenu sont consignés dans cette fiche avant l'écriture du plan 4.

**Mesure 4 (plan 137, prompt 01, 2026-12-20, `SESSIONNAME=Console`, machine au repos hors ce banc).** `RollbackCoutBench` (Sebring, GT3 R, sec, sans adversaire, 1 000 Hz, IA du joueur, 2 000 pas d'échauffement, 20 répétitions, médiane/max) :
- État : solveur du joueur 7 959 o ; session complète 26 955 101 o (≈ 27 Mo : la session, pas le solveur, porte l'essentiel).
- Solveur seul : SaveState 6,3/7,8 µs, LoadState 4,5/16,2 µs, 0 octet alloué. Session complète : SaveState 1 401,5/2 646,3 µs, LoadState 1 554,4/3 806,5 µs.
- Re-simulation (LoadState de la session puis D pas, 0 octet alloué) : D = 50 : 6 504 µs, c = 130,1 µs ; D = 100 : 9 801 µs, c = 98,0 µs ; D = 150 : 13 162 µs, c = 87,8 µs. c = temps total / D, restauration comprise.
- Dérivées (c(100) = 98,0 µs pour Dimm ; budgets du plan 1) : temps libre 415,5 µs à 1 000 Hz et 303,9 µs à 2 000 Hz, donc Dimm = 4 pas à 1 000 Hz et 3 pas à 2 000 Hz ; rollback étalé k(100) = 11 lots, k(150) = 15 lots.
- Lecture : le rollback immédiat ne couvre que 3 à 4 pas ; la restauration de l'état complet de la session (≈ 1,5 ms) pèse plus que le solveur seul (≈ 5 µs) et domine c aux faibles D. Le chantier UDP devra restaurer le solveur du joueur seul ou étaler le rollback.

**Mesure 5 (plan 137, prompt 01, 2026-12-20).** Windows x64 mesuré (.NET 10.0.16, AVX2 et FMA présents) : deux exécutions de `--determinism-report` donnent des rapports identiques hors `env.*` ; rapport joint : `docs/mesures/determinisme-windows-x64.txt`. Les temps figés de `TourOptimalScenarios` ne sont pas rejouables depuis DevTools (constantes seules dans un projet de tests) : `optimal.skipped`. **Linux x64 à mesurer par l'utilisateur avant le plan 4** : `dotnet run --project src/RacingGame.DevTools -c Release -- --determinism-report docs/mesures/determinisme-linux-x64.txt`, puis comparer hors `env.*` ([docs/determinisme.md](../../determinisme.md)).

## Pré-mortem : causes et contre-mesures

| Cause d'une déception | Contre-mesure |
|---|---|
| Les contacts asymétriques semblent mous ou rebondissent. | Scénario de choc (mesure 1), critère de sortie à ±10 %, essai en jeu « pousser une IA ». |
| La cadence se dégrade avec 31 IA (voitures fantômes en plus du monde des IA). | Banc obligatoire à 1 000 et 2 000 Hz, 31 IA, sans `AVERT`. Les voitures fantômes ne simulent pas de physique. |
| Le temps au tour des IA dérive (état de piste partagé, ordonnancement à 550 Hz modifié). | Scénario de parité des temps au tour à ±0,5 %. Le monde des IA en mémoire lit les mêmes `TrackRubberState` et `TrackWaterState`. |
| Le comportement réseau n'est pas testé avant UDP. | Le transport en mémoire accepte une latence, une gigue et des pertes injectées. Un scénario à 100 ms vérifie l'absence de téléportation et de divergence. |
| La frontière client casse Unreal. | `FrameView` est inchangé et l'interpolation reste dans l'hôte. Contrôles « frontière » et `OpponentAlignmentTest`. |
| Les messages d'état ne suffiront pas au son des adversaires ni au réseau. | Le message d'état d'une voiture porte dès maintenant le régime, le rapport, l'accélérateur et le braquage, même s'ils ne sont pas encore affichés. |
| Les replays de course deviennent inutilisables. | Replay hybride dans le plan 1 : les états de toutes les voitures pour revoir, les commandes et les impulsions extérieures du joueur pour re-simuler. Scénario de re-simulation au bit près de la voiture du joueur. |
| Un replay hybride ne re-simule pas au bit près (état de piste modifié par les autres voitures, impulsion datée au mauvais pas). | Scénario avec 8 IA, contacts et gomme activée. On enregistre ou on fige l'état de piste partagé, et on vérifie que les impulsions sont appliquées au même pas que dans la course d'origine. |
| Les anciens replays ou les outils (`--ai-lap --record`, scénarios de rejeu) cassent. | Les formats des versions 3 à 6 restent lisibles. Le contrôle de compatibilité (`ReplayCompatibility`) reconnaît la nouvelle version. Les scénarios de rejeu existants passent inchangés. |
| Les fichiers de replay deviennent trop gros. | Mesure de taille sur une course d'1 h avec 31 voitures, avec un seuil fixé au plan (ordre de grandeur visé : quelques dizaines de Mo). |
| Le mode en pipeline diverge du mode synchrone (lecture d'un état N au lieu de N−1, ordre des contacts). | Scénario d'égalité au bit près entre le mode synchrone et le mode en pipeline, à latence L égale, avec 8 IA et des contacts. |
| Le rendez-vous du pipeline provoque des saccades quand le monde des IA est en retard. | Banc à 1 000 et 2 000 Hz, 31 IA, sans `AVERT`. Le mode en pipeline n'est mis en service que s'il fait mieux que le mode synchrone au banc. |
| Le rollback est impossible au chantier UDP (état du joueur non séparable, coût trop élevé, allocation). | Prérequis du plan 1 : sauvegarde de la seule voiture du joueur dans un tampon circulaire sans allocation, événements de contact datés et complets, mesure du coût (mesure 4). |
| La bande passante de l'hôte sature : avec 32 voitures à 60 Hz pour 8 joueurs, le flux brut atteint plusieurs dizaines de Mbit/s. | États quantifiés et envoyés en écart à l'état précédent. Fréquence réduite pour les voitures lointaines. Mesure du débit dans le scénario de boucle locale, avec les seuils de « Réussi si ». |
| Les voitures distantes sautent ou dérivent malgré la prédiction. | Prédiction par les commandes et correction lissée. Scénario à 100 ms ± 20 ms et 2 % de pertes, avec un écart de position sous 0,5 m. |
| Un contact en réseau est vu différemment sur les deux écrans (l'un est percuté, l'autre non). | Impulsions datées et échangées, et rollback. Essai en jeu entre deux humains sur le réseau local, et scénario de contact à 100 ms. |
| Le rollback provoque des à-coups du retour de force. | Lissage de la correction du couple et banc du retour de force pendant un rollback. Rollback borné par la mesure 4. |
| L'horloge du client dérive de celle du serveur, ou se corrige par sauts. | Correction de cadence bornée à ±0,5 %, jamais de saut de pas. Scénario de dérive d'horloge de 200 ppm sur 30 minutes. |
| Un client triche sur sa voiture (vitesse, téléportation, coupe de virage). | Contrôles de vraisemblance du serveur et vérification des tours par replay hybride. Un état incohérent entraîne une pénalité ou l'exclusion de la session. |
| Le serveur dédié dépend de Windows ou d'un composant client. | Règle d'architecture sur le projet du serveur dans `ArchitectureScenarios`, et compilation sous Linux. |
| Un joueur qui rejoint ou se reconnecte bloque la course, ou voit une piste différente. | Instantané complet à l'arrivée (état de piste, participants, phase), et scénario « arrivée en cours de course » et « reconnexion ». |
| Un contact est appliqué deux fois, ou de façon non opposée (une voiture est éjectée, l'autre ne sent rien). | Un seul résolveur par paire (« Compléments, point 1 ») et un scénario de conservation à 1e-6 N·s, avec un compteur d'application par paire et par pas. |
| La vérification des tours échoue entre le PC du joueur et le serveur (bits différents). | Mesure 5 au plan 1, mode de calcul commun figé, ou vérification avec tolérance documentée (« Compléments, point 2 »). |
| Le rollback fait saccader la boucle (re-simulation plus longue qu'un lot). | Rollback étalé sur une copie fantôme, avec une bascule datée, et Dmax fixé par la mesure 4 (« Compléments, point 3 »). Banc pendant le rollback. |
| Un tiers rejoint la partie ou usurpe un joueur. | Clé de partie à la poignée de main, jeton par participant lié à la connexion, signature HMAC des messages fiables (« Compléments, point 4 »). Scénario de refus d'une clé fausse et d'un participant usurpé. |
| Le contre-la-montre est modifié par le passage obligatoire par `RaceServer`. | Contrôle au bit près sans adversaire (`TourOptimalScenarios`, empreinte du solveur). |
| Le fichier `PhysicsSession` grossit au-delà de 500 lignes. | `AdvanceOpponents`, `OpponentWorkers` et `OpponentScheduler` sortent de la session vers le monde des IA. |

## Décisions du 2026-12-20 (écriture du plan 1)

1. **Projets** (décision de l'utilisateur) : deux projets.
   - `RacingGame.Race.Protocol`, catégorie cœur, référence `Physics` : messages, `IRaceConnection`, transport en mémoire. `Session` le référence.
   - `RacingGame.Race.Server`, nouvelle catégorie « serveur », racine de composition : il référence `Session`, `AI`, `Physics` et `Race.Protocol`.
   - Le transport UDP du plan 4 ne référencera que `Race.Protocol` et LiteNetLib.
2. **Effets des autres voitures sur la piste** (décision de l'utilisateur) : ils sont enregistrés dès le plan 1.
   - Le monde des IA accumule ses dépôts de gomme et ses déplacements d'eau dans des journaux, livrés par la connexion à des pas datés (tous les quarts de seconde).
   - La session les applique à la livraison. Le replay hybride enregistre les valeurs des cellules modifiées après application, pour un rejeu au bit près.
   - Au plan 3, le message transportera les cellules elles-mêmes au lieu de partager la mémoire.
3. **Mesure 1 en porte** (décision de l'utilisateur) : le plan 1 est écrit en entier. Son prompt 01 s'arrête en « Bloqué » si les contacts asymétriques sortent de ±10 %, et l'option C est alors revue.
4. **Ce qui passe au plan 2** pour tenir en 10 prompts :
   - le mode en pipeline (interface d'ordonnancement et scénario d'égalité au bit) ;
   - le fantôme du meilleur tour ;
   - le classement affiché ;
   - les mesures 4 (coût du rollback) et 5 (déterminisme entre machines), en premier prompt du plan 2, toujours avant l'écriture du plan 4.
5. **Ce qui passe au plan 3** : la sauvegarde de la seule voiture du joueur dans un tampon circulaire. Le plan 3 construit le rollback, et `VehicleSimulator.SaveState` n'est pas cohérent seul (voir « État existant »).
6. **Latence** : dans le mode synchrone, le joueur et le monde des IA restent entrelacés pas par pas, comme aujourd'hui. Avec L = 1 lot à 1 000 Hz, l'IA reçoit l'impulsion au même pas qu'avec le solveur symétrique ; seule la voiture fantôme est prédite.
7. **Launcher** : au plan 1, le choix reste le nombre d'adversaires (0 = aucun, sinon IA locale). Le choix exclusif Aucun, IA locale, Rejoindre ou Héberger arrive au plan 4.

## Questions ouvertes

3. **Le contenu sur le serveur dédié.** Le serveur a besoin des données physiques des voitures et des circuits (`vehicle.json`, tracé, terrain), mais pas des modèles 3D (`.glb`). Un paquet de serveur réduit est-il prévu, ou le serveur lit-il le dossier `content/` complet ? À trancher au plan 4.
4. **La perception de l'IA.** Elle ne voit pas les autres voitures. On garde ce comportement pour la parité. L'évitement est un chantier distinct.
