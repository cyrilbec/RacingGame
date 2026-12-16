# Architecture globale

Vue d'ensemble pour prendre en main le projet : les grands blocs, leur rôle et la façon dont ils communiquent. Les règles précises (dépendances autorisées, threads, contrats) sont dans [ARCHITECTURE.md](ARCHITECTURE.md), qui fait référence en cas de doute ; chaque module a aussi son README.

## L'idée directrice

RacingGame est une simulation de course en C# (.NET 10) affichée par Godot .NET 4.7.2, client principal, ou par Unreal. Le projet sépare strictement deux mondes, répartis sur deux processus : le **launcher** (Avalonia, `RacingGame.Launcher`), qui règle la partie avant et hors du jeu, et le **jeu**, qui n'affiche que l'image. L'un et l'autre sont des clients de `RacingGame.Host`, qui décide de tout :

- **le cœur**, en C# pur, sans moteur de rendu : physique du véhicule, session temps réel, chronométrage, commandes, retour de force, audio, intelligence artificielle ;
- **le client**, Godot ou Unreal, qui charge les ressources (modèles 3D, scènes, shaders), affiche l'image et transmet les entrées (touches, focus, souris), sans règle de simulation, sans menu, sans réglage ni son (FMOD est composé par l'hôte).

Entre les deux, un seul point de passage : la façade `GameHost` du projet `RacingGame.Host`. Cette séparation permet de valider toute la physique sans lancer de moteur (programme headless) et de brancher un autre moteur de rendu sans toucher au cœur : le client Unreal passe par l'API C de `RacingGame.Host.Native` ([guide de portage](portage-moteur.md)).

## Schéma global

Le projet en un coup d'œil : le launcher et le client ne parlent qu'à la façade, qui assemble le cœur ; le matériel et les données entrent par les côtés. Le schéma montre le client Godot ; le client Unreal occupe la même place, à travers `RacingGame.Host.Native`.

```text
 ┌──────────────────────────────────────────────────────────────────────────────┐
 │  CLIENT GODOT                         RacingGame.Client.Godot                │
 │  scène (RacingGameRoot) · rendu · caméra · HUD · effets visuels · entrées    │
 └───────────────▲──────────────────────────────────────────┬───────────────────┘
                 │ FrameView, HostBuffers (chaque image)    │ HostCommands, HostSettings
                 │ SessionInfo (au chargement)              ▼
 ┌───────────────┴──────────────────────────────────────────────────────────────┐
 │  FAÇADE                               RacingGame.Host                        │
 │  GameHost : compose la session, interpole, publie l'image, reçoit les ordres │
 └──────┬──────────────┬──────────────┬──────────────┬──────────────┬───────────┘
        ▼              ▼              ▼              ▼              ▼
 ┌────────────┐ ┌─────────────┐ ┌────────────┐ ┌─────────────┐ ┌──────────────┐
 │ Frontend   │ │ Controls    │ │ AI         │ │ ForceFeed-  │ │ Audio        │
 │ repères,   │ │ profils,    │ │ pilote     │ │ back        │ │ signaux      │
 │ catalogues,│ │ calibration,│ │ virtuel    │ │ filtre,gain,│ │ sonores      │
 │ réglages,  │ │ mapping     │ │ des        │ │ plafond du  │ │      │       │
 │ caméra,    │ │ commandes   │ │ adversaires│ │ couple      │ │      ▼       │
 │ météo      │ │      │      │ │            │ │             │ │ Audio.Fmod   │
 └────────────┘ │      ▼      │ └─────┬──────┘ └──────┬──────┘ └──────┬───────┘
                │ Controls.   │       │               │               │
                │ DirectInput │       │               │               │
                └──────┬──────┘       │               │               │
        ┌──────────────┴──────────────┴───────────────┴───────────────┴───────┐
        │  CŒUR DE SIMULATION (C# pur, sans Godot)                            │
        │                                                                     │
        │  RacingGame.Session   boucle à pas fixe 1 000 Hz · chrono · rejeu   │
        │         │             adversaires · contacts entre voitures         │
        │         ▼                                                           │
        │  RacingGame.Physics   solveur véhicule · pneus · suspension ·       │
        │                       transmission · aéro · dégâts · terrain        │
        └──────────────────────────────▲──────────────────────────────────────┘
                                       │ valide sans Godot
                          ┌────────────┴─────────────┐
                          │ RacingGame.Physics.      │
                          │ Headless (scénarios)     │
                          └──────────────────────────┘

 MATÉRIEL                                   DONNÉES (content/)
 volant, pédalier ⇄ Controls.DirectInput    vehicles/<id>/  vehicle.json, .glb, banque FMOD
 haut-parleurs    ◄ Audio.Fmod (FMOD)       stages/<id>/    tracé, terrain, obstacles, .glb
 écran            ◄ Client Godot            lues par Physics/Session (physique) et le Client (visuel)
```

Les schémas suivants détaillent chaque aspect au format Mermaid, affiché par GitHub et par VS Code avec une extension Mermaid (par exemple « Markdown Preview Mermaid Support »).

## Schéma des modules

Les flèches indiquent « dépend de » ; les dépendances transitives sont omises pour la lisibilité. Les couches du bas ignorent tout des couches du haut.

```mermaid
flowchart TB
    subgraph CLIENT["Clients"]
        Client["RacingGame.Client.Godot<br/>scène, rendu, HUD, caméra, transmission des entrées"]
        Unreal["RacingGame.Client.Unreal<br/>client C++, même rôle"]
        Launcher["RacingGame.Launcher<br/>Avalonia : partie, commandes, retour de force"]
    end

    subgraph HOST["Façade"]
        Host["RacingGame.Host<br/>GameHost : composition, FrameView, commandes"]
        Native["RacingGame.Host.Native<br/>DLL NativeAOT, API C"]
    end

    subgraph PRES["Présentation et entrées"]
        Frontend["RacingGame.Frontend<br/>repères moteur, catalogues, réglages, caméra, météo"]
        Controls["RacingGame.Controls<br/>profils, calibration, mapping des commandes, runtime FFB"]
        DI["RacingGame.Controls.DirectInput<br/>volants et pédaliers Windows"]
        AI["RacingGame.AI<br/>pilote virtuel"]
    end

    subgraph SERVICES["Services temps réel"]
        FFB["RacingGame.ForceFeedback<br/>traitement du couple volant"]
        Audio["RacingGame.Audio<br/>conditionnement des signaux sonores"]
        Fmod["RacingGame.Audio.Fmod<br/>adaptateur FMOD"]
    end

    subgraph CORE["Cœur de simulation"]
        Session["RacingGame.Session<br/>boucle à pas fixe, chrono, rejeu, adversaires"]
        Physics["RacingGame.Physics<br/>solveur véhicule, pneus, terrain, contrats"]
    end

    Headless["RacingGame.Physics.Headless<br/>validation sans Godot"]

    Client --> Host
    Unreal -. "API C" .-> Native
    Native --> Host
    Launcher --> Host
    Host --> Frontend & Controls & DI & AI & Audio & FFB & Fmod
    Frontend --> Controls
    Controls --> FFB
    DI --> Controls
    AI --> Session
    FFB --> Session
    Fmod --> Audio
    Audio --> Session
    Session --> Physics
    Headless -. "tous sauf Client, Launcher et Audio.Fmod" .-> Host
```

Les clients et le launcher ne voient que `RacingGame.Host` (le client Unreal, sa traduction en C). Le tableau exact des références, vérifié automatiquement, est dans [ARCHITECTURE.md, « Modules »](ARCHITECTURE.md#modules).

## Description des composants

### RacingGame.Physics : le solveur

Le cœur physique. `VehicleSimulator` calcule un pas de simulation du véhicule : pneus (modèle à brosse), suspension, transmission, aérodynamique, aides à la conduite, dégâts, carburant, eau et contamination des pneus. Chaque sous-système est un composant isolé dans `Components/<Domaine>/`. Le module contient aussi les contrats publics (`Contracts/`, dont `IVehicleSimulation` et `DriverInputs`), le chargement des manifestes JSON (`Configuration/`), les requêtes de terrain (`Track/`) et des calculs de présentation purs (`Presentation/`, `Dashboard/`).

Trois exigences le caractérisent : aucune allocation mémoire pendant un pas, un déterminisme au bit près (même entrée, même résultat) et le repère ISO 8855 en unités SI. [README de la physique](../src/RacingGame.Physics/README.md) · [Modèle de pneus](tire-model.md) · [Aérodynamique](aerodynamics.md) · [Dégâts](degats.md)

### RacingGame.Session : la boucle temps réel

Fait avancer la simulation à pas fixe (1 000 Hz par défaut) sur un thread dédié (`RealtimePhysicsLoop`, `PhysicsSession`). À chaque pas, elle demande une commande au pilote (humain, IA ou rejeu, tous derrière `IDriverCommandSource`), appelle le solveur, évalue le chrono (`StageTiming`) et publie l'état pour les autres threads. Elle gère aussi les adversaires et les contacts entre voitures (`CarContactSolver`), l'enregistrement et la relecture des tours, et le chargement des circuits (`StagePackage`). `SessionComposer` assemble une session complète. [README](../src/RacingGame.Session/README.md) · [Rejeu](replay.md)

### RacingGame.AI : le pilote virtuel

Pilote les adversaires et sert à enregistrer des tours de référence. Il lit seulement ce qu'un pilote percevrait (`DriverObservation`) et le couloir du circuit : aucune voiture ni aucun circuit n'est codé en dur. [README](../src/RacingGame.AI/README.md)

### RacingGame.ForceFeedback : le retour de force

Transforme le couple de direction calculé par la physique en consigne pour le volant : filtrage, gain, plafond. Le même traitement sert en simulé et sur matériel. Le traitement est interchangeable (`IForceFeedbackProcessor`). [Retour de force](force-feedback.md)

### RacingGame.Controls et Controls.DirectInput : les entrées

`Controls` est indépendant du matériel : actions de jeu, profils de commandes, calibration, réglages par véhicule et traduction des entrées en commandes de conduite (`DrivingCommandMapper` : boîte, limiteur, essuie-glace, reset). Il héberge aussi le runtime du retour de force, qui reçoit le matériel par injection. `Controls.DirectInput` est l'implémentation Windows : découverte et lecture des volants et pédaliers, envoi du couple, sur son propre thread. [README Controls](../src/RacingGame.Controls/README.md) · [README DirectInput](../src/RacingGame.Controls.DirectInput/README.md)

### RacingGame.Audio et Audio.Fmod : le son

`Audio` transforme l'état publié par la session (régime, glissement, impacts) en signaux sonores, sans jamais influer sur la physique. `Audio.Fmod` les envoie à FMOD : FMOD Studio pour le moteur (banque propre à chaque véhicule), DSP Core pour les vibrations des roues et les essuie-glaces. Sans FMOD, le jeu tourne en silence. [README Audio](../src/RacingGame.Audio/README.md)

### RacingGame.Frontend : la présentation indépendante du moteur

Logique d'affichage qui ne dépend d'aucun moteur de rendu : conversion du repère physique vers celui de Godot, Unreal ou Unity (`EngineCoordinates`), catalogues de véhicules et de circuits, réglages utilisateur JSON, comportement de la caméra, météo et gomme sur la piste. [README](../src/RacingGame.Frontend/README.md)

### RacingGame.Host : la façade

Le seul interlocuteur des clients (jeu et launcher). `GameHost` compose la session à partir du véhicule et du circuit choisis, gère son cycle de vie et expose trois surfaces :

- **le chargement** : `SessionInfo`, lu une fois au démarrage (véhicule, circuit, caractéristiques fixes) ;
- **l'image** : `FrameView` et `HostBuffers`, mis à jour à chaque image (pose interpolée de la voiture, pneus, tableau de bord, météo, dégâts, textures d'eau et de gomme) ;
- **les entrées** : `HostCommands`, `HostEvents`, `HostSettings`, `HostControls` et les touches, le focus et la souris transmis (`NotifyKeyPress`, `SetFocused`, `NotifyPointer`).

L'hôte porte aussi le catalogue d'options (`OptionCatalog`), le dossier utilisateur par moteur (`HostUserData`, `EngineSession`), la pause (`PauseArbiter`), les commandes et le réglage du retour de force (`HostControls`, `FfbTuner`) et la composition de FMOD.

Tout calcul dont un autre moteur aurait besoin est fait ici, pas dans le client. [README](../src/RacingGame.Host/README.md)

### RacingGame.Launcher : l'avant-partie

Interface Avalonia (pages Partie, Commandes, Retour de force) qui lit et écrit les options par `Host` et lance le jeu sous le moteur choisi (Godot ou Unreal) ; aucune règle dans le projet. Pendant la partie, un lien avec le jeu permet de régler depuis le launcher, jeu en pause. [README](../src/RacingGame.Launcher/README.md) · [Lien avec le launcher](../src/RacingGame.Host/README.md#lien-avec-le-launcher)

### RacingGame.Client.Godot : le jeu Godot

Assemble la scène (`RacingGameRoot`), charge les modèles et les circuits, et applique à chaque image ce que publie `FrameView` : position de la voiture, caméra, HUD, tableau de bord, effets visuels (déformation des pneus, fumée, projections, piste mouillée, essuie-glaces). Il n'a ni menu ni écran de réglage, et ne contient que ce qui est propre à Godot (scènes, shaders, textures) : les données du jeu sont dans `content/` ([Les données du jeu](#les-données-du-jeu)). [Rendu de la piste](../src/clients/RacingGame.Client.Godot/Track/README.md)

### RacingGame.Host.Native et RacingGame.Client.Unreal : le client Unreal

`Host.Native` publie l'hôte en DLL NativeAOT avec une API C ([rg_host.h](../src/RacingGame.Host.Native/include/rg_host.h)) ; il ne fait que traduire. Le client Unreal (C++) l'appelle pour créer l'hôte, lire l'image et transmettre les entrées, comme le fait Godot en C#. [Guide de portage](portage-moteur.md) · [Client Unreal](../src/clients/RacingGame.Client.Unreal/README.md)

### RacingGame.Physics.Headless : la validation

Programme console qui exécute les scénarios de validation sans Godot : dynamique du véhicule, manifestes, conduite, chrono, rejeu, empreinte du solveur, respect de l'architecture. Il sert aussi aux diagnostics et au calibrage (traces FFB ; `--calibrate`, `--calibration-report` et `--ai-lap` sont dans `RacingGame.DevTools`). C'est le premier contrôle à lancer après une modification. [Catalogue des contrôles](../src/RacingGame.Physics.Headless/README.md)

## Ce qui se passe pendant la course

Quatre threads principaux travaillent en parallèle (plus les travailleurs des adversaires et la lecture du lien avec le launcher). Ils ne partagent rien directement : chaque donnée a un seul écrivain et passe par des tampons sans verrou.

```mermaid
flowchart LR
    Volant(["Volant et pédalier"])
    Ecran(["Écran"])
    HP(["Haut-parleurs"])

    subgraph T1["Thread principal Godot"]
        Inputs["Lecture des entrées<br/>ControlsHost"]
        Tick["GameHost.Tick<br/>interpolation, FrameView"]
        Render["RacingGameRoot<br/>voiture, caméra, HUD"]
    end

    subgraph T2["Thread simulation, 1 000 Hz"]
        Driver["Pilote<br/>humain, IA ou rejeu"]
        Step["Solveur<br/>VehicleSimulator.Step"]
        Timing["Chrono<br/>StageTiming"]
    end

    subgraph T3["Thread retour de force"]
        FFBRun["ForceFeedbackRuntime<br/>filtre, gain, plafond"]
        DIW["Worker DirectInput"]
    end

    subgraph T4["Callback audio FMOD"]
        DSP["Vibrations des roues<br/>essuie-glaces"]
    end

    Volant --> DIW
    DIW -- "axes rapides" --> Driver
    Inputs -- "commandes" --> Driver
    Driver --> Step --> Timing
    Timing -- "état publié" --> Tick
    Step -- "couple de direction" --> FFBRun --> DIW --> Volant
    Step -- "files par pas" --> DSP --> HP
    Tick --> Render --> Ecran
```

Le trajet d'une commande, pas à pas :

1. Le thread principal lit clavier et volant ; `DrivingCommandMapper` en fait une commande de conduite. Les axes analogiques peuvent prendre un chemin plus court, directement depuis le worker DirectInput.
2. Le thread de simulation applique cette commande au pas suivant, fait avancer le solveur puis le chrono, et publie l'état.
3. Le thread principal récupère la dernière publication, l'interpole pour lisser l'affichage, remplit `FrameView`, puis le client met à jour la scène.
4. En parallèle, le retour de force et l'audio consomment les données de chaque pas à leur propre cadence.

Les cadences exactes, les tampons utilisés et les règles de synchronisation sont détaillés dans [ARCHITECTURE.md, « Flux d'une commande »](ARCHITECTURE.md#flux-dune-commande) et [« Threads »](ARCHITECTURE.md#threads).

## Les données du jeu

Véhicules et circuits sont des données, pas du code. Ajouter une voiture ou un circuit ne demande en principe aucune modification C#. Ces données vivent dans `content/`, hors de tout projet de client ; le projet Godot les relie par jonctions (`tools/content/link-content.ps1`) :

- `vehicles/` : un dossier par véhicule (`vehicle.json`, modèle 3D, scène, audio, fiche technique) ; [guide](../content/vehicles/README.md) ;
- `stages/` : un dossier par circuit (tracé, géométrie physique, terrain, obstacles) ; [guide](../content/stages/README.md) ;
- `surfaces/` : matériaux des revêtements ; [README](../content/surfaces/README.md).

```mermaid
flowchart LR
    subgraph V["vehicles/&lt;id&gt;/"]
        VJ["vehicle.json<br/>physique, références"]
        VM["modèle .glb + model.tscn"]
        VA["audio/ : banque FMOD"]
    end
    subgraph S["stages/&lt;id&gt;/"]
        SJ["stage.json, route.json<br/>tracé, portes du chrono"]
        SG["terrain.bin, obstacles.json<br/>géométrie physique"]
        SV["layout .glb<br/>visuel"]
    end

    VJ --> Physique["Physics et Session"]
    SJ --> Physique
    SG --> Physique
    VM --> Rendu["Client Godot"]
    SV --> Rendu
    VA --> Son["Audio.Fmod"]
```

Le manifeste `vehicle.json` est validé par `vehicle.schema.json`. Le programme headless lit les mêmes dossiers que le jeu, ce qui garantit que la physique validée est celle qui roule. Les circuits sont importés depuis Blender ou Assetto Corsa avec les outils de `tools/`. [Créer un véhicule](../content/vehicles/README.md) · [Calibrer un véhicule](vehicle-calibration.md) · [Importer un circuit](../content/stages/README.md#importer-un-circuit-assetto-corsa)

## Outils et validation

| Emplacement | Usage |
|---|---|
| `tools/verify.ps1`, `tools/verify-quick.ps1` | Validation complète : documentation, build, scénarios headless, puis tests Godot (`tests/godot/verify_*.gd`) ; `-Client godot\|unreal\|all` (défaut `godot`) choisit les contrôles client. |
| `tools/content/` | Import et préparation des modèles, circuits et revêtements (Blender, Assetto Corsa) ; analyses (aérodynamique, fiches de pneus, géométrie GLB) ; contrôle des schémas. |
| `tools/godot/` | Tests Godot, captures de rendu, cuissons, mesures de performance, export. |
| `tools/native/`, `tools/unreal/` | Publication de la DLL de l'hôte ; import, build et tests du client Unreal. |
| `tools/check_docs.py`, `tools/check_plans.py` | Contrôle de la documentation et des plans. |

[Outils de développement](../tools/README.md) · [Contribuer](CONTRIBUTING.md)

## Par où commencer

- **Lancer le launcher** : `dotnet run --project src/RacingGame.Launcher`.
- **Lancer le jeu** : [README, « Lancer le jeu »](../README.md#lancer-le-jeu).
- **Comprendre la physique** : [PHYSICS.md](PHYSICS.md), puis le [README de la physique](../src/RacingGame.Physics/README.md).
- **Modifier le rendu ou le HUD** : partir de `RacingGameRoot` et de `FrameView` ; si une donnée manque, l'ajouter à `FrameView` ([procédure](../src/RacingGame.Host/README.md#ajouter-un-champ-à-frameview)) plutôt que de lire la physique depuis le client.
- **Ajouter un véhicule, un circuit ou un scénario de test** : [CONTRIBUTING.md](CONTRIBUTING.md).
- **Avant tout changement structurant** : relire les [règles d'architecture](ARCHITECTURE.md#règles). Le palier `architecture` (`tests/RacingGame.Architecture.Tests`, `tests/RacingGame.Analyzers.Tests`) en vérifie une bonne partie et échoue en cas d'écart.
