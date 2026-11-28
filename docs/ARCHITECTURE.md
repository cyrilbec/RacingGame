# Architecture

Ce document décrit la structure du code, les dépendances entre projets, les threads et le trajet d’une commande jusqu’à l’écran. Il est la référence d’architecture citée par `CLAUDE.md` et le [README](../README.md).

## Modules

| Projet | Rôle | Dépend de |
|---|---|---|
| `RacingGame.Physics` | Solveur de véhicule, contrats, chargement JSON, requêtes de terrain. Aucune dépendance à Godot. | — |
| `RacingGame.Session` | Session à pas fixe, boucle temps réel, interpolation, aides à la conduite, parcours, chronométrage. | Physics |
| `RacingGame.AI` | Pilote virtuel (`IDriverCommandSource`) : couloir roulable d'un circuit, ligne, profil de vitesse, suivi de ligne. Indépendant de la voiture et du circuit. [Documentation](../src/RacingGame.AI/README.md) | Session |
| `RacingGame.ForceFeedback` | Filtrage du couple de direction, gain, plafond. | Session |
| `RacingGame.Controls` | Profils, calibration, résolution, backend de commandes simulé. | ForceFeedback |
| `RacingGame.Controls.DirectInput` | Adaptateur matériel Windows DirectInput, worker de périphériques et runtime du retour de force. | Controls, ForceFeedback, Session |
| `RacingGame.Audio` | Contrats, conditionnement des signaux, backends Null et Recording. | Session, Physics |
| `RacingGame.Audio.Fmod` | Adaptateur FMOD : couche FMOD Studio (banque du véhicule, chargement non bloquant : seule source du son moteur) et DSP Core qui ne joue que les vibrations des roues et les essuie-glaces. | Audio |
| `RacingGame.Client` | Scène Godot, raccordement des périphériques, caméra, HUD, rendu. | tous les modules ci-dessus, Godot .NET |
| `RacingGame.Physics.Headless` | Validation sans Godot. | Session, Physics, AI, ForceFeedback, Audio, Controls, Controls.DirectInput |

## Principes d’architecture

Le jeu doit pouvoir changer de client tout en conservant le modèle physique, les règles de conduite et le chronométrage de la spéciale. Les responsabilités suivent cette frontière.

- **`RacingGame.Physics` calcule l’évolution du véhicule.** Le solveur reçoit la configuration, les requêtes de terrain et les commandes à travers des contrats C#.
- **`RacingGame.Session` pilote la simulation et prépare les états à présenter.** La session orchestre les commandes, les pas et les tentatives, puis calcule les franchissements et le chrono. La boucle temps réel et l’interpolateur sont réutilisables par un autre client. Les essais headless peuvent avancer la même session directement, pas par pas, avec des commandes scriptées.
- **`RacingGame.Audio` consomme les publications et événements de session.** Il conditionne le dernier état publié à cadence client et fournit les contrats de backend, dont les versions Null et Recording pour le mode headless. Il ne commande jamais le solveur et ne participe pas au chrono ni aux rejeux déterministes.
- **`RacingGame.Audio.Fmod` adapte ces contrats à FMOD.** Le son moteur, les passages, les retours de flamme et les crissements viennent des événements FMOD Studio de la banque du véhicule ; sans banque, il n’y a pas de son moteur. Le DSP Core ne joue que les vibrations des roues (`CabinVibrationSynth`). Le client revient au backend silencieux si FMOD est indisponible. [Architecture audio](../src/RacingGame.Audio/README.md)
- **`RacingGame.ForceFeedback` traite les publications de direction.** Le module filtre le couple et applique le gain et le plafond. La sortie simulée utilise le même traitement que l’adaptateur DirectInput du client. [Architecture FFB](force-feedback.md#du-contact-à-la-base)
- **`RacingGame.AI` fournit des pilotes virtuels, sans toucher au solveur.** Un pilote est une `IDriverCommandSource` : il ne lit que la `DriverObservation` (vitesse, régime et, via `Kinematics`, pose, vitesse et lacet du véhicule) et rend une commande par pas, comme un volant ou une source scriptée. Le couloir roulable est lu depuis le `StageSetup` et la capacité du véhicule se mesure sur le solveur : le module ne contient ni circuit ni voiture. Un seul véhicule par session pour l'instant. [Documentation du module](../src/RacingGame.AI/README.md)
- **`RacingGame.Session.Replay` enregistre et rejoue des commandes, pas des poses.** Un `ReplayRecorder` enveloppe n'importe quelle `IDriverCommandSource` et mémorise une commande par pas ; un `ReplaySource` les rend à une session neuve (headless ou client Godot) qui re-simule le même tour (déterministe à version, véhicule, circuit et fréquence identiques). Fichier binaire versionné et sans perte, avec empreintes des configurations pour détecter une incompatibilité. [Documentation](replay.md)
- **`RacingGame.Controls` gère les profils et les entrées.** Il définit les actions, les calibrations, les identités de périphériques et les règles de résolution. Son backend simulé permet de vérifier ces comportements sans Godot ni matériel. Il gère aussi les réglages utilisateur par véhicule (`VehicleSettingsStore`, `user://vehicle-settings.json`), séparés des profils. [Documentation du module](../src/RacingGame.Controls/README.md)
- **`RacingGame.Controls.DirectInput` isole la pile matérielle Windows.** Le projet possède l’énumération, la lecture DirectInput, le worker FFB et le runtime simulé. Le client fournit la fenêtre et le focus, puis raccorde le service aux commandes et à l’interface.
- **`RacingGame.Client` raccorde le jeu à Godot.** Il raccorde la boucle au cycle de vie de la scène, charge les ressources visuelles, pilote la caméra et affiche le véhicule et le HUD. Chaque client décide des formats de modèles qu’il sait charger. Le manifeste commun décrit la physique et référence le modèle par un chemin relatif au package.

Le temps de simulation avance par pas fixes : 2,5 ms à 400 Hz (défaut), 1,25 ms à 800 Hz et 1 ms à 1 000 Hz. Les règles de la spéciale s’appuient sur les états bruts de ces pas. L’affichage peut manquer des publications et interpoler la pose à sa propre cadence. Le chrono du HUD reste celui de la dernière publication brute de l’essai courant.

## Dépendances des projets

Les flèches pleines vont du projet consommateur vers sa dépendance (références de projet réelles, y compris `Controls → ForceFeedback` et `Headless → Controls`). Le pointillé indique la copie des manifestes JSON pour les essais headless.

```mermaid
flowchart LR
    Client["RacingGame.Client"] --> Godot["Godot .NET"]
    Client --> Controls["RacingGame.Controls"]
    Controls --> FFB
    Client --> DirectInput["RacingGame.Controls.DirectInput"]
    DirectInput --> Controls
    DirectInput --> FFB
    DirectInput --> Session
    Client --> Session["RacingGame.Session"]
    Client --> Physics["RacingGame.Physics"]
    Client --> FFB["RacingGame.ForceFeedback"]
    Client --> Audio["RacingGame.Audio"]
    Client --> AudioFmod["RacingGame.Audio.Fmod"]
    AudioFmod --> Audio
    Audio --> Session
    Audio --> Physics
    Headless["RacingGame.Physics.Headless"] --> Session
    Headless --> Physics
    Headless --> AI
    Headless --> FFB
    Headless --> Controls
    Headless --> DirectInput
    Headless --> Audio
    FFB --> Session
    AI --> Session
    Session --> Physics
    Headless -.-> Manifests["Client/vehicles"]
```

`RacingGameRoot` assemble la piste, le véhicule, le solveur, la source de commandes et les vues. `StagePackage` lit le parcours et la géométrie physique importés. `StageSetup` fournit le parcours et la pose de départ au solveur. Godot instancie la scène visuelle référencée par le même manifeste. Le client charge le modèle désigné par le champ `visual` du manifeste v1. Le headless reçoit ces mêmes manifestes JSON comme données d’exécution et utilise leurs paramètres physiques. [Assemblage du client](../src/RacingGame.Client/RacingGameRoot.cs) · [Assemblage de la piste](../src/RacingGame.Session/StageSetup.cs) · [Chargement des véhicules](../src/RacingGame.Client/Vehicle/VehiclePackageLoader.cs)

## Flux d’une commande et de l’état publié

```mermaid
flowchart TD
    subgraph Capture["Client Godot · capture sur le thread principal"]
        Devices["Clavier et instantanés du service DirectInput"]
        Poll["ControlsHost · résolution des affectations"]
        Devices --> Poll
    end

    subgraph Simulation["RacingGame.Session · thread de RealtimePhysicsLoop à fréquence configurable"]
        Source["IDriverCommandSource"]
        Solver["IVehicleSimulation.Step"]
        Frame["VehicleFrame brut"]
        Stage["StageTiming"]
        Publish["PublishedStep"]
        Source -->|"DriverInputs du pas suivant"| Solver
        Solver --> Frame
        Frame -->|"DriverObservation au pas suivant"| Source
        Frame --> Stage
        Frame --> Publish
        Stage -->|"StageStatus"| Publish
    end

    subgraph Display["Thread principal · présentation dans _Process"]
        Root["RacingGameRoot"]
        Interpolation["VehiclePresentationInterpolator · RacingGame.Session"]
        Views["Voiture et caméra"]
        Hud["HUD"]
        Root --> Interpolation
        Interpolation -->|"StageStatus du dernier PublishedStep"| Hud
        Interpolation -->|"Poses appliquées par Godot"| Views
        Interpolation -->|"Vitesse, régime et rapport"| Hud
    end

    Poll -->|"Valeurs normalisées et demandes de rapport"| Source
    Scripted["Source scriptée"] -.-> Source
    Publish -->|"TripleBuffer à valeur récente"| Adapter["PhysicsRunner · adaptateur Godot"]
    Adapter -->|"Publication de l’essai demandé"| Root
```

1. `RealtimePhysicsLoop` cadence la session à 400 Hz par défaut, ou à 800/1 000 Hz si choisi dans Réglages du volant. La valeur persistante est lue au démarrage; un changement prend effet au lancement suivant. Les pas sont fixes, les échéances monotones, et une échéance manquée ne déclenche pas de rafale de rattrapage. Windows et les pilotes ne garantissent pas ces cadences. [Boucle temps réel](../src/RacingGame.Session/RealtimePhysicsLoop.cs) · [Réglages de fréquence](force-feedback.md#fréquence-de-simulation-et-de-traitement)
2. À partir de l’état brut au tick `n`, la session fournit une observation de conduite et demande une commande pour le pas `n + 1`. Le pointillé indique qu’une source scriptée peut remplacer une politique de conduite et fournir les commandes indexées par pas. [Session à pas fixe](../src/RacingGame.Session/PhysicsSession.cs)
3. Après le pas, `StageTiming` évalue le segment entre les deux positions brutes consécutives. Le temps à l’intersection d’une porte est calculé à l’intérieur du pas. La publication rassemble le véhicule, le statut de la spéciale, le tick, le temps simulé et l’identifiant d’essai. [Chronométrage](../src/RacingGame.Session/StageTiming.cs)
4. Le thread principal peut sauter des publications. L’interpolateur utilise l’écart de temps simulé entre les deux publications retenues et maintient son horloge au plus 5 ms derrière la dernière. Godot applique l’état interpolé à la voiture et à la caméra. Le HUD lit le chrono dans le `StageStatus` brut du dernier `PublishedStep`; les cartes thermiques reprennent l’instantané sûr des cellules pneus de la présentation. Au reset, la boucle écarte les publications de l’ancien essai et publie le nouvel essai au tick zéro. La session conserve le meilleur temps et réinitialise l’état de conduite. La présentation repart de la première publication reçue pour le nouvel essai. [Interpolation](../src/RacingGame.Session/VehiclePresentationInterpolator.cs) · [Présentation Godot](../src/RacingGame.Client/RacingGameRoot.cs)

La simulation emploie le repère ISO 8855 avec **+X vers l’avant**, **+Y vers la gauche** et **+Z vers le haut**. Dans Godot, ces directions correspondent à **−Z**, **−X** et **+Y**. Pour les positions, `CoordinateConverter` applique `(x, y, z) → (-y, z, -x)` et convertit aussi les orientations. [Conversion des repères](../src/RacingGame.Client/CoordinateConverter.cs) · [Documentation du moteur physique](../src/RacingGame.Physics/README.md)

## Signaux du tableau de bord

Le solveur calcule un conteneur unique `DashboardSignals` (booléens et valeurs identifiés par des chaînes stables) dans chaque `VehicleRenderSnapshot`. Il suit le chemin de présentation habituel : `VehicleFrame.Presentation.Dashboard` → `PublishedStep` → `VehiclePresentationInterpolator` → `RacingGameRoot`. Le client y ajoute les signaux de la spéciale (`lapDeltaSeconds` calculé par `StageTiming` à partir de la meilleure course de la session, `stageState`) puis appelle `VehicleView.PresentDashboard`. `VehicleDashboardLights` fait évaluer `DashboardLightsEngine` (pur, dans `RacingGame.Physics`) avec l’heure réelle et écrit l’émission des matériaux dupliqués, sans allocation par image. La configuration vient de la section `dashboardLights` du package ; aucun nom de nœud n’est écrit dans le code. L’action `PitLimiter` bascule dans `ControlsHost`, traverse `NormalizedDrivingControls` et `ConfiguredDriver` jusqu’à `DriverInputs.PitLimiter`.

`RacingGame.Physics.Presentation.VehicleBodyMotion` dérive une seule fois par image la vitesse et la force spécifique de la caisse ; elles alimentent l’essuie-glace, `DriverBodyDynamics` (tête du pilote, harnais) et, via `RacingGameRoot`, la caméra intérieure. L’intensité par véhicule (`VehicleUserSettings.ViewMotionPercent`) est appliquée dans `VehicleView`. **Essuie-glaces** : le mouvement n’est plus calculé à l’image mais par la physique. `PhysicsSession.ConfigureWipers` fait tourner un `WiperSystem` (moteur CC, tringlerie, `WiperDynamics` par balai) à chaque pas physique, à partir du mode de `DriverInputs` (donc enregistré par le replay), et publie ses angles dans `VehiclePresentation.Wipers` (interpolés par `VehiclePresentationInterpolator`) ; `VehicleWiper` les applique. [Détail](../src/RacingGame.Physics/README.md#essuie-glaces--moteur-tringlerie-et-frottement). Ancienne description, valable pour le seul balai passif : `VehicleView.Present` transmet l’état interpolé à `VehicleWiper`, qui dérive la force spécifique (différence de vitesse entre deux images, plus la gravité) et la vitesse de l’air, les exprime dans le repère de la vitre déclaré par le marqueur `WiperPivot` du modèle, et fait avancer `WiperDynamics` (`RacingGame.Physics/Presentation`). Rien n’est renvoyé au solveur.

**Effets visuels du modèle (`IVehicleVisualExtension`).** `VehicleView` ne connaît pas chaque effet : il tient une liste d’`IVehicleVisualExtension` ([contrat](../src/RacingGame.Client/Vehicle/IVehicleVisualExtension.cs)) et appelle `Present` une fois par image (après la mise à jour des roues), `Reset` à chaque nouvel essai et `AttachWheel` pendant `BuildWheel`. `Present` reçoit un `VehiclePresentContext` (struct par référence : trame, `VehicleBodyMotion`, pas de temps, intensité du mouvement du pilote), sans allocation. Effets enregistrés : `VehicleDriverMotion` (corps du pilote et harnais éventuel), `VehicleWiper`, `VehicleWindowNet` (qui porte sa dynamique), `VehicleKeychain`, `VehicleTireDeformation`. Pour en ajouter un : implémenter l’interface, fournir une fabrique statique qui renvoie `null` si le modèle ne convient pas, et l’enregistrer dans `VehicleView._Ready` par `Register` (avant `BuildWheel` s’il a besoin de `AttachWheel`). Restent hors de la liste, car leurs entrées diffèrent : `VehicleDashboardLights` et l’écran du tableau de bord (signaux appelés par `RacingGameRoot`), `VehicleMirrors` (œil de la caméra).

La **déformation visuelle des pneus** suit le même principe. Le solveur publie dans chaque `VehicleRenderSnapshot` un `TireDeformationSet` (contrat `TireDeformation`, en mètres et radians dans le repère de roue, sans notion de modèle de pneus) et le drapeau `HasTireDeformations` ; la présentation porte `null` quand le drapeau est faux. Il traverse `VehiclePresentation.TireDeformations` → `PublishedStep` → `VehiclePresentationInterpolator` (qui l’interpole) → `VehicleView.Present`, où `VehicleTireDeformation` fait avancer `TireDeformationVisualizer` (`RacingGame.Physics/Presentation`, pur : gains, bornes, lissage) puis écrit les uniformes d’instance de `TireDeformation.gdshader` dans le repère local de chaque maillage de pneu ; la même forme (`TireShapeParameters`) alimente le HUD via `VehicleView.TryGetTireShape` et `TireHudProfile`, pour que le pneu du HUD et celui de la voiture restent identiques. Le producteur actuel est `BrushTireDeformation` ; le moteur visuel et le rendu ne référencent que le contrat. Rien n’est renvoyé au solveur. Configuration : `visual.tireDeformation` du manifeste. [Modèle de pneus](tire-model.md#déformation-visuelle)

La **caméra libre** d’inspection (orbite autour d’un pivot attaché à la voiture, ou vol libre) est un état de `ChaseCamera` (partielle `ChaseCamera.Free.cs`, qui garde l’unique caméra courante, son FOV et la pose de départ) ; sa logique pure (bornes, lissage, repères voiture/monde) est dans `FreeCameraRig` (`RacingGame.Controls`, sans Godot, testée en headless). Elle consomme la pose interpolée déjà passée à `Present`, laisse l’audio et les rétroviseurs en comportement « hors intérieur » et n’intercepte la souris que pendant un glisser. [Caméra libre](../src/RacingGame.Controls/FreeCameraRig.cs)

Les réglages du cockpit suivent le chemin du limiteur de stand : `ControlsHost` route les actions vers `CockpitCameraSettings`, qui détient le choix du pilote (stocké par véhicule dans `VehicleUserSettings`), `NormalizedDrivingControls.Cockpit` → `ConfiguredDriver` → `DriverInputs.Cockpit` → solveur, qui publie les valeurs appliquées dans `absLevel`, `tcLevel`, `brakeBiasFrontPercent` et `engineMap`. L’écran du tableau de bord lit ces signaux et ceux de la spéciale ; il est dessiné dans un `SubViewport` seulement en vue intérieure. `VehicleDashboardDisplay` applique l’image au nœud désigné par `dashboardDisplay.node` ; `DashboardScreen` porte la mécanique commune (données, horloge, encadré de valeur modifiée) et ses gabarits dérivés dessinent les pages : `GenericDashboardScreen` pour toute voiture, `Gt3DashboardScreen` pour la 911 GT3 R (992), `AmgDashboardScreen` pour la Mercedes-AMG GT3 Evo, choisis par `dashboardDisplay.layout`.

## Organisation interne du solveur

`VehicleSimulator` est la façade du solveur intégré. Il délègue l'état des sous-systèmes à des classes `internal` de `Simulation/` (groupe motopropulseur, aides à la conduite, aérodynamique, carburant et thermique) et garde la chaîne de pas dans ses partiels. Les API publiques ne changent pas. [Détail des composants et règles de modification](../src/RacingGame.Physics/README.md#organisation-interne-de-vehiclesimulator)

## Brancher un autre solveur

`SessionComposer` accepte une fabrique via `SessionCompositionRequest.SimulationFactory` et utilise `VehicleSimulator` par défaut. [Composition](../src/RacingGame.Session/Hosting/SessionComposer.cs)

Implémenter `IVehicleSimulation` dans un type dont le constructeur reçoit `SimulationSetup`, puis renseigner `RacingGameRoot.SimulationFactory` avant l’entrée de la racine dans l’arbre de scène. Sans fabrique, la racine crée `VehicleSimulator`. [Contrat](../src/RacingGame.Physics/Contracts/IVehicleSimulation.cs)

Pour que les pneus se déforment à l’écran, le solveur remplit `VehicleRenderSnapshot.TireDeformations` avec un `TireDeformationSet` et positionne `HasTireDeformations` ([contrat](../src/RacingGame.Physics/Contracts/TireDeformation.cs), repère et signes décrits dans [Modèle de pneus](tire-model.md#déformation-visuelle)). Sans publication (`HasTireDeformations` faux, présentation `null`), il donne des pneus au repos, sans erreur ; le rendu n’a rien d’autre à connaître. Pour ne changer que la loi d’effort des pneus dans `VehicleSimulator`, implémenter `ITireForceModel` et le passer par `SimulationSetup.TireForceModel` ([détail](tire-model.md#frontière-du-modèle-defforts-itireforcemodel)).

Configurer le véhicule et la piste avant de lancer la session. La session appelle `Reset` et `Step` sur le thread propriétaire du solveur. Les deux opérations retournent un `VehicleFrame` contenant un état brut et des mesures de présentation facultatives. [Contrat du solveur](../src/RacingGame.Physics/Contracts/IVehicleSimulation.cs) · [Racine de composition](../src/RacingGame.Client/RacingGameRoot.cs)

`DriverInputs` transmet l’angle du volant en radians et les valeurs d’accélérateur, de frein, de frein à main et d’embrayage sur une échelle de 0 à 1. Le rapport demandé vaut `-1` en marche arrière, `0` au point mort et un entier positif en marche avant. Le rendu utilise les vitesses angulaires signées des quatre roues lorsqu’elles sont disponibles, ou estime leur rotation à partir de la vitesse longitudinale et du rayon physique. [Commandes](../src/RacingGame.Physics/Contracts/DriverInputs.cs) · [État et présentation](../src/RacingGame.Physics/Contracts/IVehicleSimulation.cs)

## Rejouer des commandes

`SessionComposer` accepte une source injectée avec `DriverOverride` ou un fichier `Replay` : le rejeu est prioritaire et fournit sa pose initiale. Sans les deux, il crée un `ConfiguredDriver`.

## Écrire un autre client

Un client fournit une source de commandes ([`IDriverCommandSource`](../src/RacingGame.Session/IDriverCommandSource.cs)) et, s’il lit des périphériques, un backend ([`IControlBackend`](../src/RacingGame.Controls/ControlDevices.cs)). L’adaptateur [DirectInput](../src/RacingGame.Controls.DirectInput/README.md) couvre le matériel Windows et le retour de force ; un autre client peut fournir son propre backend ou injecter directement les commandes. La composition commune se fait avec [`SessionComposer`](../src/RacingGame.Session/Hosting/SessionComposer.cs), puis [`RealtimePhysicsLoop`](../src/RacingGame.Session/RealtimePhysicsLoop.cs) cadence et publie la session.

Le client consomme les [`PublishedStep`](../src/RacingGame.Session/PhysicsSession.cs) et [`VehicleFrame`](../src/RacingGame.Physics/Contracts/IVehicleSimulation.cs) publiés par la session. [`VehicleRenderSnapshot`](../src/RacingGame.Physics/Contracts/VehicleRenderSnapshot.cs) porte les données de présentation du solveur ; [`VehiclePresentationInterpolator`](../src/RacingGame.Session/VehiclePresentationInterpolator.cs) produit une trame interpolée pour l’affichage. Les calculs réutilisables de présentation résident dans [`RacingGame.Physics/Presentation`](../src/RacingGame.Physics/README.md). Un client audio s’appuie sur les contrats de [`RacingGame.Audio`](../src/RacingGame.Audio/README.md), et le retour de force peut cibler [`IForceFeedbackOutput`](../src/RacingGame.ForceFeedback/IForceFeedbackOutput.cs).

Le cœur exprime les positions en repère ISO 8855 (+X avant, +Y gauche, +Z haut). Convertir les coordonnées uniquement à la frontière du moteur ; le client Godot utilise [`CoordinateConverter`](../src/RacingGame.Client/CoordinateConverter.cs).

Injecter un `IDriverCommandSource` dans `PhysicsSession` ou renseigner `RacingGameRoot.DriverCommandSource` avant l’entrée dans l’arbre de scène. Cette propriété choisit la source à la place des adaptateurs de périphériques. Le numéro de pas repart à 1 à chaque essai. Pour comparer deux cadences d’affichage, garder le même état initial, la même piste et les mêmes commandes indexées par pas. Comparer chaque publication brute côté simulation, y compris les passages et le chrono. [Contrat de conduite](../src/RacingGame.Session/IDriverCommandSource.cs) · [Source scriptée](../src/RacingGame.Physics.Headless/ScriptedDriver.cs) · [Scénario de rejeu](../src/RacingGame.Physics.Headless/StageReplayScenarios.cs) · Enregistrer ces commandes dans un fichier et les rejouer dans une session neuve : [replay](replay.md). En rejeu dans le client (`RacingGameRoot.Replay`, lancé par `--replay` ou le menu), la chaîne de commandes change : un `ReplaySource` remplace le `ConfiguredDriver` (aucun périphérique lu, `ControlsHost` sans pilote), l'état initial est le `VehicleSpawn` du fichier, la boucle temps réel peut être ralentie ou accélérée (`RealtimePhysicsLoop.TimeScale`) sans toucher au pas fixe et le retour de force n'est pas branché.

## Threads

| Thread | Responsabilité |
|---|---|
| Principal Godot | Capture des entrées (`ControlsHost`), présentation dans `_Process`, interpolation, HUD, caméra. |
| Simulation (`RealtimePhysicsLoop`) | `PhysicsSession` : commandes, `IVehicleSimulation.Step`, chrono, publication dans un `TripleBuffer`. Fréquence 400, 800 ou 1 000 Hz. |
| Retour de force | `ForceFeedbackRuntime` traite les publications à sa cadence configurée; `DirectInputWheelService` possède son worker matériel Windows et envoie les commandes à la base. |
| Audio | Mise à jour FMOD Studio sur le thread principal (état publié et événements audio) ; callback DSP FMOD Core, qui ne joue que les vibrations des roues et les essuie-glaces, alimenté par la file `CabinVibrationQueue` des forces de suspension filtrées et par la file `WiperAudioQueue` du moteur et du frottement des balais (un élément par pas physique chacune, anneaux SPSC sans verrou, du thread de simulation au callback DSP : [vibreurs](../src/RacingGame.Audio/README.md#vibrations-des-roues-dans-lhabitacle-vue-intérieure), [essuie-glaces](../src/RacingGame.Audio/README.md#essuie-glaces--moteur-et-frottement)). |

## Couplages à surveiller

- Les constantes `PhysicsSession.Default*` valent 400 Hz. Le pas effectif est `PhysicsSession.Rate`.
- `RacingGame.Physics.Headless` charge les manifestes de `Client/vehicles` comme données d’exécution : un champ de manifeste modifié touche client et validation.
- Le tampon de couple de direction n’a qu’un lecteur, le travailleur FFB.
- Le chargement de la spéciale et du véhicule dans `RacingGameRoot._Ready` quitte le jeu sur toute exception ; une scène à moitié construite est libérée avant la sortie.
- `RacingGameRoot` ordonne les étapes ; le chargement du véhicule (`VehicleAssembler`), la localisation des banques Studio (`StudioBankLocator`) et le décor (`WorldEnvironmentBuilder`) vivent dans `src/RacingGame.Client/Assembly/`. `VehicleView` est découpée en fichiers partiels (`.Cockpit`, `.Dashboard`, `.Wheels`) qui partagent les mêmes champs : un changement de champ touche plusieurs fichiers.
- `VehiclePackageLoader` charge des scènes `.tscn` ; le visuel de la piste, les écrans de tableau de bord, le HUD et les menus restent propres au client Godot.
- Les shaders `TireDeformation`, `AcMultilayer` et `TerrainSurface` sont liés au rendu Godot.
