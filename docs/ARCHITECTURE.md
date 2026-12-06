# Architecture

Structure du code, règles d'architecture, threads et trajet d'une commande. Les détails propres à un module sont dans son README.

## Modules

Le jeu doit pouvoir changer de client en conservant la physique, les règles de conduite et le chronométrage.

| Projet | Rôle | Dépend de |
|---|---|---|
| `RacingGame.Physics` | Solveur, contrats, chargement JSON, terrain ; `Presentation/` et `Dashboard/` : calculs de présentation purs. [README](../src/RacingGame.Physics/README.md) | — |
| `RacingGame.Session` | Session à pas fixe, boucle temps réel, interpolation, aides, parcours, chrono, rejeu ([replay](replay.md)), composition (`SessionComposer`), adversaires dans la session (`PhysicsSession.AddOpponent`, jusqu'à 31) et collisions entre voitures (`CarContactSolver`). | Physics |
| `RacingGame.AI` | Pilote virtuel (`IDriverCommandSource`) : lit la `DriverObservation` et le couloir du `StageSetup`, ni circuit ni voiture dans le code. Référencé par `Host`, qui en fait le pilote des adversaires ; `Session` ne le référence pas. [README](../src/RacingGame.AI/README.md) | Session |
| `RacingGame.ForceFeedback` | Filtrage du couple de direction, gain, plafond ; même traitement en simulé et sur matériel. [FFB](force-feedback.md#du-contact-à-la-base) | Session |
| `RacingGame.Controls` | Actions, profils (avec leurs réglages FFB), calibration, résolution, backend simulé, réglages par véhicule, runtime FFB (`ForceFeedbackRuntime`) qui reçoit son matériel injecté par `IForceFeedbackHardware`. [README](../src/RacingGame.Controls/README.md) | ForceFeedback, Physics, Session |
| `RacingGame.Controls.DirectInput` | Pile matérielle Windows : énumération, lecture, worker ; implémentation d'`IForceFeedbackHardware`. [README](../src/RacingGame.Controls.DirectInput/README.md) | Controls, ForceFeedback, Session |
| `RacingGame.Audio` | Conditionne l'état publié et les événements de session ; backends Null et Recording. Ne commande jamais le solveur. [README](../src/RacingGame.Audio/README.md) | Session, Physics |
| `RacingGame.Audio.Fmod` | FMOD Studio (banque du véhicule, seule source du son moteur) ; DSP Core pour vibrations des roues et essuie-glaces. Repli silencieux sans FMOD. | Audio |
| `RacingGame.Frontend` | Logique de présentation sans moteur : repères (`EngineCoordinates`), contenu, catalogues, réglages JSON, caméra, météo et gomme. | Controls, Physics, Session |
| `RacingGame.Host` | Façade `GameHost` : composition, cycle de vie, surfaces client (`FrameView`, `HostBuffers`, `SessionInfo`, `HostCommands`, `HostEvents`, `HostSettings`). Câble l'IA : fournit à la composition la fabrique d'`AiDriver` des adversaires (`OpponentDriverFactory`), créés une fois à la composition. Compose le backend FMOD (`HostOptions.Audio`), le catalogue d'options (`OptionCatalog`), les commandes (`HostControls`), la pause (`PauseArbiter`) et le dossier utilisateur par moteur (`HostUserData`, `EngineSession`). | AI, Audio, Audio.Fmod, Controls, Controls.DirectInput, ForceFeedback, Frontend, Physics, Session |
| `RacingGame.Host.Native` | Racine de composition native : DLL NativeAOT et API C pour un client non .NET (Unreal). Ne fait que traduire les options C en `HostOptions`. [README](../src/RacingGame.Host/README.md#racine-native-hostnative) | Host |
| `RacingGame.Client.Godot` | Godot : affiche l'image et transmet les entrées (assemblage `RacingGameRoot`, chargement des ressources, caméra, HUD, rendu) ; ni menu, ni réglage, ni décision sur une touche. | Host |
| `RacingGame.Launcher` | Launcher Avalonia (`WinExe`) : seule interface d'avant-partie (partie, options, commandes, retour de force), client de `Host` comme un autre ; aucune règle dans le projet. Seul projet avec des paquets NuGet (`Avalonia*`). | Host |
| `RacingGame.Physics.Headless` | Validation sans Godot (scénarios, empreinte du solveur). | tous sauf Client, Launcher et Audio.Fmod |

Le manifeste commun (`vehicle.json`) décrit la physique et référence le modèle visuel par un chemin relatif au package ; chaque client choisit les formats qu'il sait charger. Le headless lit les manifestes de `content/vehicles` comme données d'exécution. `StagePackage` lit le parcours et la géométrie physique importés, `StageSetup` fournit parcours et pose de départ au solveur.

## Règles

« Vérifié » renvoie au contrôle qui échoue en cas d'écart ; `ArchitectureScenarios` est le scénario headless « architecture ».

### Dépendances

- Les références de projet sont exactement celles du tableau (vérifié : `ArchitectureScenarios.Graph`). Ajouter un projet ou une référence modifie la table et ce document dans le même changement.
- `Session` ne référence pas `AI` : l'IA est câblée par l'hôte (`Host` → `AI`), la composition reçoit la fabrique de pilotes par `SessionCompositionRequest.OpponentDriverFactory` (vérifié : `Graph`).
- Godot seulement dans `Client` (seul projet en `Godot.NET.Sdk`) ; aucune référence binaire ; `PackageReference` seulement dans `Launcher`, noms commençant par `Avalonia` (vérifié). `Launcher` n'a aucun jeton `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`, `Host.Native`, ni `DllImport`, `LibraryImport`, `Process.Start` (vérifié : scénario « frontière : launcher »).
- Code natif (P/Invoke) seulement dans `Session` (minuteries, affinité), `Audio.Fmod` et `Controls.DirectInput` (vérifié).
- `InternalsVisibleTo` seulement vers `RacingGame.Physics.Headless` (vérifié). L'API publique du solveur passe par `Physics/Contracts`.
- Compatibilité AOT : chaque projet hors `Client` et `Physics.Headless` déclare `IsAotCompatible` et la liste d'avertissements IL traités comme erreurs (vérifié).

### Cœur et client

- `Client` ne contient aucune règle de simulation (physique, chrono, aides) ni composition : il affiche, applique `FrameView` et lit les ressources. `GameHost` (`RacingGame.Host`) compose ; `RacingGameRoot` le crée et assemble la scène Godot.
- Le client ne compose rien : `SessionComposer`, `RealtimePhysicsLoop`, `StagePackage.Read`, `VehicleConfigLoader` et `new AudioRuntime` n'apparaissent dans aucun .cs de `Client`, commentaires compris (vérifié).
- `ConfigFile` (.cfg) n'est lu que par `src/clients/RacingGame.Client.Godot/Assembly/LegacySettingsImporter.cs` (vérifié).
- Repère ISO 8855 (+X avant, +Y gauche, +Z haut) et unités SI dans le cœur ; l'unité en suffixe des noms (`Nm`, `Kph`, `Meters`, `C`). Conversion seulement à la frontière : `EngineCoordinates` porte les préréglages Godot, Unreal et Unity (Godot : `(x, y, z) → (-y, z, -x)`) et `CoordinateConverter` lui délègue. Aucune conversion écrite à la main ailleurs (vérifié : `ArchitectureScenarios`).
- Le solveur (`RacingGame.Physics`, `Contracts`, `Track`, `Threading`) n'utilise de `Presentation/` et `Dashboard/` que des données (structs, enums) ; la présentation ne lit ni `VehicleSimulator` ni ses types internes (vérifié). Rien n'est renvoyé au solveur.

### Frontière client

Stricte pour tous les projets du cœur, sans liste tolérée.

Les deux clients lisent la même vue ; une exception de lecture ou d'écriture est transitoire et nomme le plan qui la supprime.

- `Client` ne référence que `RacingGame.Host` et ne contient aucun jeton `RacingGame.Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`, commentaires compris (vérifié : « frontière : accès directs », « frontière : références du client »).
- Les clients affichent et transmettent : ni menu, ni écran de réglage, ni décision sur une touche, ni audio, ni écriture de réglages, ni composition. Dans `Client`, hors `Controls/ControlsHost.cs`, aucun jeton `InputEventKey`, `InputEventMouse*`, `PhysicalKeycode`, `Input.IsPhysicalKeyPressed`, `Input.IsKeyPressed` ; nulle part `AtomicJsonFile`, `SettingsFile`, `FmodCoreAudioBackend` ; `OptionCatalog` hors `Assembly/SessionSetup.cs` (vérifié : « frontière : client image seule »).
- Tout le reste est dans `Host` : pause et reprise (`PauseArbiter`, un seul appelant de `RealtimePhysicsLoop.SetPaused`, vérifié : « pause : arbitre » et `ArchitectureScenarios`), touches du rejeu et de la caméra libre (`InputRouter`), clavier composé (`HostKeys`), commandes et retour de force (`HostControls`, `FfbTuner`), FMOD, options (`OptionCatalog`). Le launcher est un client de plus (voir « Launcher »).
- Trois surfaces seulement, toutes dans `RacingGame.Host`, sans type de ces projets dans leurs signatures publiques, sans exception (vérifié : « frontière : surface de l'hôte ») : l'image (`FrameView`, `HostBuffers`), le chargement (`SessionInfo`), les entrées (`HostCommands`, `HostEvents`, `HostSettings`, `HostControls`, `GameHost.NotifyKeyPress`, `SetFocused`, `NotifyPointer`). Toute donnée qui change au fil de la session passe par l'image : le client ne lit ni `VehiclePresentation`, ni `StageStatus`, ni météo, ni tampon de l'hôte autrement.
- Un calcul de présentation dont un autre moteur aurait besoin (déformation de pneu, aspect du ciel, texture de gomme, état de la piste du HUD) est fait par l'hôte et publié ; le client applique et ne calcule pas. Chaque transfert est relevé par « frontière : équivalence <domaine> ».
- `RacingGame.Host.Native` compose comme un client et ne référence que `Host` ; aucun client ne le référence. Un client natif (Unreal) transmet touches, focus et souris comme Godot (`rg_host_notify_key`, `rg_host_set_focused`, `rg_host_notify_pointer`) ; la règle de chaque touche ou clic reste dans `Host`.
- **Launcher** : ne référence que `Host`, seuls paquets NuGet `Avalonia*`, ni code natif ni lancement de processus (vérifié : « frontière : launcher », « architecture »). Le jeu est seul écrivain des réglages de son moteur tant qu'il tourne ; un dossier utilisateur par moteur (vérifié : « options : verrou », « options : lecture seule », « options : dossier utilisateur »). Le volant n'est jamais ouvert par deux processus (vérifié : « contrôles : suspension »).
- **Lien launcher** : le client n'a aucune logique de lien. `RacingGameRoot` lit seulement l'argument `--link` (`ReadLinkName`) et le passe à `HostOptions.LinkName` ; le bandeau de pause lit `FrameView.PauseState` (`HostPauseState.PausedInLauncher`). Le jeu reste seul écrivain de ses réglages et seul propriétaire du volant pendant la pause : le launcher ne fait que demander un réglage par `set`, appliqué par le catalogue du jeu. Liaisons, profils, calibration et test d'effet restent hors partie.
- Une donnée manquante au client s'ajoute au contrat de frontière, jamais par un accès direct. Ajouter un champ à `FrameView` : procédure dans [RacingGame.Host](../src/RacingGame.Host/README.md#ajouter-un-champ-à-frameview), vérifiée par « frontière : champs consommés ». Un client qui n'utilise que `RacingGame.Host` doit suffire (« frontière : client factice »).

### Solveur

- `VehicleSimulator` orchestre ; chaque sous-système est un composant `internal sealed` de `Physics/Simulation/` (`*Model`) qui possède son état, expose `Reset` et des méthodes de pas à entrées explicites, des sorties en lecture seule, et ne référence pas `VehicleSimulator` (vérifié). Les partiels de `VehicleSimulator` gardent la chaîne du pas. [Composants et règles de modification](../src/RacingGame.Physics/README.md#organisation-interne-de-vehiclesimulator)
- Aucune allocation dans `Step` : objets créés au constructeur ou au `Reset`, tableaux préalloués ; ni interface, ni méthode virtuelle, ni LINQ, ni fermeture dans le pas (vérifié : 0 octet par pas, `SolverFingerprintScenarios`).
- Déterminisme : à version, véhicule, circuit et fréquence identiques, un même flux de commandes donne le même résultat au bit près (vérifié : `fingerprints/solver.json`, rejeu). Une refactorisation conserve l'ordre des opérations flottantes et les types (`float`/`double`). Un changement de comportement voulu régénère l'empreinte (`--update-fingerprints`) dans un commit qui le justifie.
- Déterminisme des contrôles : voir `docs/regles-agents.md` (« Scénarios et seuils ») ; le contrôle « architecture : déterminisme » le vérifie.
- `SolverRevision.Current` s'incrémente avec chaque changement de comportement qui régénère `fingerprints/solver.json` (vérifié : `SolverFingerprintScenarios`, « incrémenter SolverRevision »). Un rejeu enregistré sous une autre révision est refusé (vérifié : `ReplayCompatibility`).

### Règles de threads

- Chaque état partagé a un seul écrivain. Les échanges entre threads passent par `TripleBuffer` (valeur récente) ou des anneaux SPSC sans verrou.
- Aucun verrou dans le solveur ni dans le callback DSP. Côté session, seuls des verrous courts, sans allocation, protègent la remise des commandes du thread principal (`ConfiguredDriver`, `WheelDriver`) et les métriques de boucle ; ne pas en ajouter d'autres. La phase des adversaires synchronise par compteurs `Interlocked` et un `ManualResetEventSlim` armé une fois par lot, sans verrou. L'API Godot seulement sur le thread principal.

### Données et code

- Contenu commun (véhicules, circuits, surfaces, végétation) dans `content/`, jamais dans un projet de client : aucun `vehicle.json`, `stage.json`, `vegetation.json` ni `species.json` sous `src/`, jonctions non suivies (vérifié : « architecture : contenu hors de src »).
- Une valeur par défaut est définie une seule fois (constante `Default*` ou instance de specs), jamais recopiée entre configuration et specs.
- Un champ de manifeste touche client et validation : il passe par `vehicle.schema.json` et `tools/content/validate_vehicle_schema.py`.
- 500 lignes au plus par fichier de production (hors `Physics.Headless`) ; les exceptions temporaires sont listées avec leur raison (vérifié).
- Les réglages communs dans `src/Directory.Build.props` activent l’optimisation du compilateur pour tous les projets, y compris depuis l’éditeur Godot et dans les exports Debug. Le style est défini dans `.editorconfig`.
- La compilation NativeAOT (`RacingGame.Host.Native`) vise `x86-64-v3` et privilégie la vitesse : la DLL exige un processeur avec AVX2 et FMA. Ne pas abaisser ce niveau : en `x86-64-v2`, l’empreinte du solveur diffère de celle du JIT. Contrôle : `./tools/native/run-bench.ps1`.

## Flux d'une commande

Le client transmet la touche (`ControlsHost` → `GameHost.NotifyKeyPress`, thread principal) ; l'hôte la décide (`HostControls`, `PauseArbiter`, `InputRouter`) puis lit clavier et instantanés DirectInput → `DrivingCommandMapper` (`RacingGame.Controls`, relevés et appuis → commande, effets demandés) → valeurs normalisées → `IDriverCommandSource` → `IVehicleSimulation.Step` → `VehicleFrame` brut → `StageTiming` → `PublishedStep` → `TripleBuffer` → `GameHost.Tick` (`VehiclePresentationInterpolator`) → `FrameView` (et `HostBuffers`) → `RacingGameRoot` applique aux nœuds : voiture, caméra, HUD.

1. `RealtimePhysicsLoop` cadence la session à pas fixes de 2,5 ms à 400 Hz, 1,25 ms à 800 Hz, 1 ms à 1 000 Hz (défaut) et 0,5 ms à 2 000 Hz (deux pas par échéance de 1 ms). Les échéances sont monotones. Après un retard, la boucle conserve jusqu’à quatre lots à rattraper par défaut et compte les lots excédentaires comme abandonnés. Le scénario « Rattrapage borné après un retard à 400 Hz » vérifie ce cas. La fréquence choisie prend effet au lancement suivant. Le pas effectif est `PhysicsSession.Rate`. [Fréquences](force-feedback.md#fréquence-de-simulation-et-de-traitement)
2. À partir de l'état brut du pas `n`, la session fournit une `DriverObservation` et demande la commande du pas `n + 1`. Une source scriptée, l'IA ou un `ReplaySource` peut remplacer les périphériques.
3. `StageTiming` évalue le segment entre deux positions brutes ; le temps de franchissement d'une porte est interpolé dans le pas. La publication rassemble véhicule, statut de la spéciale, tick, temps simulé et identifiant d'essai.
4. Le thread principal peut sauter des publications ; l'interpolateur reste au plus 5 ms derrière la dernière. Le chrono du HUD vient de `FrameView.Stage`, rempli par l'hôte depuis le `StageStatus` brut. Au reset, les publications de l'ancien essai sont écartées et le tick repart à zéro ; la session conserve le meilleur temps.

Les axes analogiques (volant, pédales) peuvent suivre un chemin court : le worker DirectInput publie les axes dans un `FastAxisChannel`, et `ConfiguredDriver` les relit à chaque pas. Une valeur d'une autre génération que la capture de l'image, ou plus vieille que 0,02 s (`FastAxisMaxAgeSeconds`), est ignorée. Pour le numérique (boutons, sélecteurs), la capture de l'image reste prioritaire. Les scénarios « retard de l'axe par l'image » et « par le canal rapide » (`PilotLoopScenarios`, banc) mesurent les deux chemins.

La session peut alimenter à chaque pas une file SPSC `SkidMarks` de points de contact interpolés, consommée par le thread principal. `ConfigureSkidMarks` active le flux : `SpacingMeters` fixe l'espacement (0,05 m), `OnsetSaturation` et `FullSaturation` la saturation du pneu où la trace commence puis devient pleine (1,2 et 2,5 ; 1 = toute l'empreinte glisse), `StartWatts` et `FullWatts` les seuils de puissance de frottement (4 000 et 30 000 W), `FrontWidthMeters` et `RearWidthMeters` la largeur (0,30 et 0,33 m). L'intensité est le produit des deux rampes (`SkidMarkSettings.Intensity`) : un pneu qui tient ne marque pas, quelle que soit l'adhérence qu'il utilise. Les pertes dues à une file pleine sont comptées par `Dropped` ; un nouvel essai ou une interruption de glisse ouvre un nouveau ruban.

La session publie un instantané de la grille de gomme toutes les 0,25 s au plus, après le pas du solveur. La conversion des cellules en octets utilise les instructions vectorielles quand elles sont disponibles. Le scénario « gomme : format, interpolation, adhérence et publication » compare les octets des trois canaux à la conversion scalaire. Le client met à jour sa texture à partir de `HostBuffers` ; la révision `FrameView.Ground.RubberRevision` indique quand la réécrire.

## Threads

| Thread | Responsabilité |
|---|---|
| Principal Godot | Transmission des entrées (`ControlsHost`), présentation dans `_Process`, interpolation, HUD, caméra, mise à jour FMOD Studio. |
| Simulation | `RealtimePhysicsLoop` → `PhysicsSession` : commandes, `Step`, chrono, publication dans un `TripleBuffer`. |
| Lien avec le launcher | Tâche de lecture du tube (`LinkEndpoint`) : les lignes JSON sont rangées dans une `ConcurrentQueue`. Les messages sont traités sur le thread principal, dans `GameHost.Tick` (jeu) et `EngineSession.Update` (launcher). |
| Adversaires (travailleurs) | `PhysicsSession` (`OpponentWorkers.cs`) : threads dédiés, à la priorité du thread de simulation, qui font avancer les grappes d'adversaires pendant la phase des adversaires d'un pas (`Math.Clamp(ProcessorCount / 2 - 2, 0, 6)`, aucun sous 4 adversaires). Le thread de simulation prend des grappes comme eux ; le journal d'eau est rejoué par indice ; ni joueur ni publication. Spin pendant un lot, au plus 50 µs entre deux lots, puis sommeil. Libérés par `Dispose` de la session. |
| Retour de force | `ForceFeedbackRuntime` (`RacingGame.Controls`) traite les publications à sa cadence. Le worker matériel de `DirectInputWheelService` (`RacingGame.Controls.DirectInput`) possède les périphériques ouverts et publie les axes analogiques dans `FastAxisChannel` (compilé par `FastAxisMap`). Un thread de découverte lui transmet la liste des périphériques via un `TripleBuffer`. Le tampon de couple n'a qu'un lecteur. |
| Callback DSP FMOD | Vibrations des roues et essuie-glaces, alimentés par `CabinVibrationQueue` et `WiperAudioQueue` (un élément par pas, SPSC). [Audio](../src/RacingGame.Audio/README.md) |

## Chemins de présentation

Le solveur publie dans `VehicleRenderSnapshot` → `VehicleFrame.Presentation` → `PublishedStep` → `GameHost.Tick` (`VehiclePresentationInterpolator` et calculs de présentation, côté hôte) → `FrameView` / `HostBuffers` → `RacingGameRoot` / `VehicleView`, qui n'appliquent que ces données.

- **Tableau de bord** : `DashboardSignals` (signaux identifiés par des chaînes stables, calculés par l'hôte ; `FrameView.Dashboard` les porte, dont `lapDeltaSeconds` de la spéciale). `VehicleDashboardLights` évalue `DashboardLightsEngine` à l'heure réelle (section `dashboardLights` du package) ; l'écran (`dashboardDisplay.layout` : `GenericDashboardScreen`, `Gt3DashboardScreen`, `AmgDashboardScreen`) est dessiné dans un `SubViewport` en vue intérieure seulement.
- **Télémétrie FFB** : `ForceFeedbackRuntime` → `FfbView` dans `FrameView` (version 7, `Transmission`) → `FfbTelemetryHud` ; la ligne est « périmée » après 0,25 s sans publication. Réglage au volant : actions `FfbTune*` traitées par `FfbTuner` (hôte), pas de panneau dans le client.
- **Pause** : `PauseArbiter` (raisons Editing, Replay, User, Countdown) décide ; `FrameView.PauseState` et `ResumeCountdown` (3 s) sont affichés par `MinimalHud.PresentPause`.
- **Commandes de cockpit** : touche transmise → hôte → `VehicleSettingsSession` (règles dans `CockpitAdjustments`) (choix par véhicule dans `VehicleUserSettings`) → `DriverInputs.Cockpit` → solveur, qui publie les valeurs appliquées (`absLevel`, `tcLevel`, `brakeBiasFrontPercent`, `engineMap`). `PitLimiter` suit le même chemin.
- **Essuie-glaces** : `WiperSystem` avance à chaque pas physique (`PhysicsSession.ConfigureWipers`) à partir du mode de `DriverInputs`, donc rejoué ; angles publiés dans `FrameView.Wipers`, appliqués par `VehicleWiper`. [Détail](../src/RacingGame.Physics/README.md#essuie-glaces--moteur-tringlerie-et-frottement)
- **Caméra capot** : `HoodMountDynamics` avance à chaque pas physique (`PhysicsSession`, après les essuie-glaces) et publie `VehiclePresentation.HoodMount` ; l'hôte en fait une moyenne par image (`HoodMountSampler`) pour `CameraRig`. Présentation seule, rien ne revient au solveur.
- **Mouvements de caisse** : `VehicleBodyMotion` dérive une fois par image vitesse et force spécifique de la caisse pour `DriverBodyDynamics` et la caméra intérieure ; intensité `VehicleUserSettings.ViewMotionPercent`.
- **Déformation des pneus** : `TireDeformationSet` (si `HasTireDeformations`) → `TyresPublisher` (hôte, `TireDeformationVisualizer`) → `FrameView.Tyres.Shapes` → `VehicleTireDeformation` → `TireDeformation.gdshader` ; la même forme alimente le HUD (`TireHudProfile`). [Modèle de pneus](tire-model.md#déformation-visuelle)
- **Effets du modèle** : `VehicleView` appelle chaque `IVehicleVisualExtension` ([contrat](../src/clients/RacingGame.Client.Godot/Vehicle/IVehicleVisualExtension.cs)) par image (`Present`), à chaque essai (`Reset`) et à la construction des roues (`AttachWheel`). Ajouter un effet : implémenter l'interface, une fabrique statique qui rend `null` si le modèle ne convient pas, `Register` dans `VehicleView._Ready`.
- **Émissions des pneus** : `TireEmissionModel` → `VehicleRenderSnapshot.TireEmissions` (si `HasTireEmissions`) → `VehicleFrame.FromSnapshot` → `FrameView.Tyres.Emissions` (publié par `TyresPublisher`, dernier échantillon, sans interpolation). Compteurs de masse cumulés depuis le `Reset` : le client émet la différence entre deux images et repart de zéro si un compteur décroît ou si l'essai change. Côté client : `VehicleTireEmissions` (`IVehicleVisualExtension`) crée par roue des émetteurs de fumée, vapeur (voile léger et bref), gerbe, poussière et projections et convertit la différence en particules par `EmissionParticleBudget` (`RacingGame.Host`, testé en headless : reste, plafond de 48 par image et par émetteur, remise de référence) ; sans requête de surface ni seuil de glissement, la seule donnée par surface est la couleur. [Modèle de pneus](tire-model.md#publication)
- **Eau de la piste** : `TrackWaterState` (pas du solveur) → `WaterSnapshot` (R8, toutes les 0,25 s) → `HostBuffers` (texture d'eau) → `RubberOverlay` (shader). `WeatherLook` applique `FrameView.Weather.Look` (soleil, ciel, brouillard, uniforme global `rg_offroad_wetness`, calculés par l'hôte). Lecture seule côté client. [Détail](../src/clients/RacingGame.Client.Godot/Track/README.md#piste-mouillée)
- **Dégâts** : `FrameView.Damage` (`DamageView`, publié par l'hôte) → `VehicleDamageVisualizer` (formes `dmg_<zone>`, pièces détachées) ; signal `damageWarning` ; force de l'événement audio `Impact` issue de l'énergie ; mode `HostDamageMode` (réglages hôte). [Détail](degats.md#rendu-audio-tableau-de-bord-réglage)
- **Caméra libre** : touches et souris décidées par `InputRouter` (hôte) ; état de `ChaseCamera` (`ChaseCamera.Free.cs`) ; logique pure dans `FreeCameraRig` (`RacingGame.Controls`, testée en headless).

## Points d'extension

- **Autre solveur** : implémenter `IVehicleSimulation` avec un constructeur qui reçoit `SimulationSetup`, puis `SessionCompositionRequest.SimulationFactory` ou `RacingGameRoot.SimulationFactory` avant l'entrée dans l'arbre de scène. Déformation des pneus facultative (`HasTireDeformations` faux : pneus au repos). Pour ne changer que la loi d'effort : `ITireForceModel` via `SimulationSetup.TireForceModel`. [Contrat](../src/RacingGame.Physics/Contracts/IVehicleSimulation.cs) · [Pneus](tire-model.md#frontière-du-modèle-defforts-itireforcemodel)
- **Autre traitement FFB** : implémenter `IForceFeedbackProcessor`, l'enregistrer par `ForceFeedbackProcessorCatalog.Register` ou `HostOptions.ForceFeedbackProcessors` ; le choix (page Retour de force du launcher ou actions de réglage en roulant) est enregistré dans `ProfileFfb.Processor` (défaut « physique », identifiant inconnu résolu en Physical). Le matériel reste injecté par `IForceFeedbackHardware`.
- **Ajouter un message au lien** : un `record` `ILinkMessage` dans `src/RacingGame.Host/Link/LinkMessages.cs`, avec son type en tête et son entrée dans `LinkJsonContext`. Le traitement se range côté jeu dans `PumpLink` (`GameHost.Link.cs`) et côté launcher dans `UpdateLink` (`EngineSession.Link.cs`). Une ligne inconnue est ignorée ; un changement incompatible passe par `LinkProtocol.Version`. [Lien](../src/RacingGame.Host/README.md#lien-avec-le-launcher)
- **Ajouter une option** : un descripteur `OptionEntry` dans `OptionCatalog.<Groupe>.cs` (borne, défaut, visibilité, écriture dans `Host`) ; le launcher la lit par `OptionReader`, sans règle propre.
- **Autre moteur de jeu** : un client n'a qu'à afficher l'image et transmettre les entrées. Fournir `HostOptions` (types de `RacingGame.Host`, `HostContent` : octets, listage, dossier utilisateur et `HostEngine`, d'où vient le repère ; fenêtre ; `HostOptions.Audio`), puis appeler `GameHost.Create`, `Tick` et `Dispose`. Lire `SessionInfo` une fois après la création, appliquer `FrameView` et `HostBuffers`, transmettre touches, focus et souris (`NotifyKeyPress`, `SetFocused`, `NotifyPointer`), recevoir les événements par `HostEvents`. Réglages, commandes, retour de force, pause et FMOD sont dans l'hôte (`HostAudio.Fmod`). Un périphérique s'expose par `IControlBackend`, un pilote virtuel par `IDriverCommandSource` ([contrat](../src/RacingGame.Session/IDriverCommandSource.cs)) ; les règles de commande (boîte, limiteur, essuie-glace, reset) restent dans `DrivingCommandMapper.Map` de `RacingGame.Controls`, appelé par l'hôte. Retour de force via `IForceFeedbackOutput`, audio via les contrats de `RacingGame.Audio`. Un client non .NET passe par l'API C de `RacingGame.Host.Native` ([rg_host.h](../src/RacingGame.Host.Native/include/rg_host.h)). Guide de portage (Unreal, Unity, contrat de rendu des shaders) : [portage-moteur.md](portage-moteur.md).
- **Moteur lancé par le launcher** : une entrée `EngineLaunchSettings` (moteur, exécutable, arguments, dossier de contenu) par moteur dans les réglages du launcher. `EngineSession` remplace `{session}` par la requête écrite par l'hôte, `{content}` par le dossier de contenu, et `{link}` par le nom du tube, seulement si les arguments le contiennent (sinon pas de lien). Le défaut Unreal est `-session={session} -link={link}` ; l'éditeur se trouve par `EngineLaunch.FindUnrealEditor` (variable `RACINGGAME_UNREAL`, sinon la plus haute version UE_5.x ≥ 5.5 sous Epic Games).
- **Instantané d'état** : `ISimulationStateStore` (optionnel, `SaveState` et restauration au bit près, `StateSizeBytes` fixe) ; le solveur du joueur l'implémente.
- **Contacts externes** : `IExternalContactTarget` reçoit les impulsions résolues par la session entre voitures, hors de son propre pas.
- **Adversaires** : `OpponentRequest` (`SessionComposer`) porte la configuration, les specs, le départ et un pilote facultatif ; sans pilote, l'adversaire reste immobile.
- **Commandes** : `DriverInputs` porte l'angle du volant en radians, les pédales et le frein à main de 0 à 1 ; rapport `-1` arrière, `0` neutre, positif en avant. [Commandes](../src/RacingGame.Physics/Contracts/DriverInputs.cs)
- **Rejeu** : `SessionComposer` prend une source injectée (`DriverOverride`) ou un fichier `Replay`, prioritaire, qui fournit sa pose initiale ; sinon un `ConfiguredDriver`. En rejeu dans le client (`--replay` ou `SessionRequest`), aucun périphérique n'est lu, `RealtimePhysicsLoop.TimeScale` ralentit ou accélère sans toucher au pas fixe, et le retour de force n'est pas branché. Comparer deux cadences d'affichage : même état initial, piste et commandes indexées par pas, comparaison des publications brutes. [Replay](replay.md)

## Couplages à surveiller

- `SimulationRate.DefaultFrequencyHz` vaut 1 000 Hz ; le pas effectif est `PhysicsSession.Rate`.
- Le chargement de la spéciale et du véhicule dans `RacingGameRoot._Ready` quitte le jeu sur toute exception ; une scène à moitié construite est libérée avant la sortie.
- `GameHost` (`RacingGame.Host`) ordonne la composition ; `RacingGameRoot` crée l'hôte puis ordonne l'assemblage Godot. `src/clients/RacingGame.Client.Godot/Assembly/` porte le chargement du véhicule (`VehicleAssembler`), la recherche de la banque FMOD (`StudioBankLocator`), l'environnement (`WorldEnvironmentBuilder`) et la migration des réglages (`LegacySettingsImporter`). La racine raccorde la caméra et l'écouteur.
- `VehiclePackageLoader` charge des scènes .tscn ; visuel de la piste, écrans du tableau de bord et HUD restent propres au client Godot (aucun menu : le launcher les remplace).
- Le launcher et le jeu partagent les fichiers de l'utilisateur : `GameHost.Create` prend le verrou, `Dispose` le libère ; `HostUserData.Update` suspend la sortie FFB du launcher quand le jeu tourne. `ControlsService.RefreshSamples` alloue encore à chaque image (écart connu).
- `AdvancesTrackState` (`SimulationSetup`, faux pour les adversaires) : seul le solveur du joueur fait avancer l'état partagé de la piste (eau).
- `MaxOpponents` : `FrameView.MaxOpponents` et `PhysicsSession.MaxOpponents` valent 31 et dimensionnent les tableaux préalloués ; les deux constantes doivent rester égales.
- Les shaders `TireDeformation`, `AcMultilayer` et `TerrainSurface` sont liés au rendu Godot.
