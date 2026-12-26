# RacingGame.Host

## Rôle

Façade du moteur pour un client : composition et cycle de vie (`GameHost` : Create, Compose, Start, Tick, Dispose) et données de sortie sous forme de structures simples, sans type Godot. Les clients (jeu Godot, launcher Avalonia) affichent ces données et transmettent leurs entrées ; l'hôte décide de tout : options, commandes, retour de force, pause, FMOD, lancement.

## Surfaces client

Trois surfaces, toutes dans `RacingGame.Host` ; la règle complète est dans [docs/ARCHITECTURE.md](../../docs/ARCHITECTURE.md#règles) (« Frontière client »).

| Surface | Sens | Quand | Types |
|---|---|---|---|
| Image | hôte → client | chaque image | `FrameView`, `HostBuffers` |
| Chargement | hôte → client | une fois, après `Start` | `SessionInfo` |
| Entrées | client → hôte ; hôte → client | à la demande | `HostCommands`, `HostEvents`, `HostSettings`, `HostControls`, touches, focus et souris transmis (`NotifyKeyPress`, `SetFocused`, `NotifyPointer`) |

Aucun type de `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback` ou `Audio` dans une signature publique, sans exception (scénario « frontière : surface de l'hôte »).

## Historique des versions d'API C et de FrameView

| API C | `FrameView` | Plan | Apport |
|---|---|---|---|
| 14 | 11 | 68 | publieurs de présentation (surface, HUD, tableau de bord, météo de présentation, effets, caméra) |
| 15 | 11 | 69 | `rg_content_describe_stage`, `rg_content_describe_vehicle`, `rg_content_free` (description de scène en JSON) |
| 16 | 12 | 71 | sous-vues de parité Unreal, textures d'herbe écrasée et d'ornières de `rg_host_copy_road_texture` |
| 17 | 13 | 71 | complément de contrat natif (prompt 11) |
| 18 | 14 | 71 et 76 | `rg_session_info.last_replay_path`, `rg_host_set_keychain_contacts`, dégâts des adversaires, bloc `scatter` (kind 6) |
| 19 | 15 | 79 | calculs de présentation tenus par l'hôte (pare-brise, voyants, pneus, signaux, météo, sillage, bas-côtés, herbe), exports de commandes et de vérification |
| 20 | 15 | 80 | `materials_look.json` version 2 en vocabulaire générique fermé : objet `look` du JSON de description (`StageSceneInfo.Look`), rôles et valeurs dérivés ; les clés de la version 1 ne sont plus lues |
| 23 | 18 | 64 | oiseaux : `rg_host_birds` (`rg_bird`, capacité 256), `FrameView.BirdCount` ; option « Oiseaux » (None, Few, Normal), `BirdPublisher` dans `Wildlife/` |
| 22 | 15 | 82 | réglages graphiques fins : `rg_host_render_setting`, `RG_RENDER_AUTO`, constantes `RG_HOST_RENDER_SETTING_*` et `RG_HOST_RENDER_EFFECT_*`, champ `settings` de `RenderSettingsFile` |
| 28 | 25 | — | livrée choisie : `rg_vehicle_visual_info.livery_id` (champ ajouté en fin de structure, 456 → 464 octets) ; catalogue dans la description de scène (`visual.liveries`) |
| 29 | 25 | 128 | `rg_host_render_setting_effective` (valeur décidée par l'hôte : choix, sinon préréglage de la qualité pour le moteur ; `-1` si l'hôte ne décide pas, `-2` erreur), rangs 111 à 116 de `HostRenderSetting` |
| — | 27 | 137 | `FrameView.Race` (`RaceHudView`, `rg_race_hud_view`) : statut de course et textes du HUD de course composés par `RaceHudComposer`, dessinés par les deux clients |
| — | 28 | 137 | `FrameView.Ghost` (`OpponentView`) et `FrameView.GhostVisible` : pose du fantôme du meilleur tour (contre-la-montre), écrite par `GhostLap`, montrée en translucide par les deux clients |

Réglages fins (API C 22) : `HostSettings.RenderSetting` et `SetRenderSetting` lisent et écrivent le champ `settings` de `RenderSettingsFile`. `rg_host_render_setting` renvoie `-1` pour le préréglage et `-2` en cas d'erreur ; `Auto` (`RG_RENDER_AUTO`) ne change rien.

Sans changer ces versions (champs ajoutés en fin de structure, testés par `struct_size`, ou clés ajoutées au JSON de description) : plan 72, `rg_session_info.ffb_status_labels` (libellés du retour de force) et, dans la description de spéciale, `grass.pointOrder` (à la place du hachage publié), `multilayerMaterials`, `roadMaterials`, `speciesFoliage`. Température de couleur : `NightLightInfo`, `NightFixtureInfo`, `NightEmissiveInfo` et `HeadlightsInfo` portent `Color` (RVB linéaire 0 à 1, calculé par `ColorTemperature` du cœur, seule conversion K vers couleur) et le JSON de description la clé `color` à côté de `colorK` ; les clients ne convertissent plus. Le plan 72 range aussi `TyresPublisher`, `WeatherPublisher`, `SprayPublisher` et `OpponentPublisher` parmi les publieurs.

## Ajouter un champ à FrameView

1. Ajouter le champ à la structure, l'écrire dans `FrameViewBuilder` ou le publisher concerné (`*Publisher`).
2. Incrémenter `FrameView.CurrentVersion` (29 actuellement) si la disposition change.
3. Lire le champ dans un fichier du client, par `FrameView` seulement.
4. Le scénario « frontière : champs consommés » échoue si un champ n'est jamais écrit (≠ 0 dans la session du client factice) ou jamais lu par le client ; il n'existe aucune exception d'écriture : des sessions factices (`FrontiereClientSessions*.cs`) provoquent chaque état, véhicule de test sous `testdata/vehicules/` compris ; les exceptions de lecture sont la table `ReadElsewhere` de `FrontiereClientScenarios.cs`. Une exception de lecture est `[hôte]` (lue par un publieur, fichier cité) ou `[contrat]` ; toute autre est transitoire, nomme le plan qui la supprime et fait échouer le scénario « frontière : aucune exception transitoire » (plan 73).
5. Relancer `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write` et versionner `rg_frame_view.h` (le build de `Host.Native` échoue sinon, `RG0004`).

## Ajouter une fonctionnalité à l'hôte

Une fonctionnalité de présentation est un module `IHostFeature` ajouté par **une seule entrée** de `HostFeatures.All` (`src/RacingGame.Host/Features/HostFeatures.cs`) : nom, fabrique (null = éteinte), `Writes` (champs de premier niveau de `FrameView` écrits, disjoints de ceux des autres entrées), `Registry` (données sous `content/` ou « aucune », fichier Godot qui lit le bloc ou « dérogation : raison », scénario headless, ancre de documentation) et budgets. Aucun partiel ni champ de `GameHost` : les autres modules s'obtiennent par `HostFeatureContext.Get<T>()`. Vérifié par les scénarios « fonctionnalités complètes », « frontière : écrivain unique », « fonctionnalités : désactivées », « hôte : coût par module » et « architecture » (liste fermée des partiels de `GameHost`).

## Types publics principaux

- `GameHost` : point d'entrée de la composition et de la boucle.
- `HostOptions` : options de lancement (dont `--replay` et `Opponents`, 31 véhicules adverses au plus, sans effet pendant un rejeu ; l'hôte câble l'IA : un `AiDriver` par adversaire, créé une fois à la composition, à partir de la capacité de conduite fournie par `OpponentCapability` ; sans elle ni fabrique explicite, les adversaires restent immobiles). La composition passe par `LocalRaceComposer` (`RacingGame.Race.Server`, plan 136) : `AddOpponent` crée les IA dans un `RaceServer` local en mémoire, relié à la session par `InMemoryRaceLink` ; aucun thread ni réseau ajouté. `RacingGame.Host` référence `RacingGame.AI` ; `Session` ne le référence pas.
- `FrameView.Opponents` / `OpponentCount` et `SessionInfo.Opponents` : adversaires interpolés au même retard que le joueur, rotation des roues intégrée par l'hôte.
- `FrameView.Scatter` / `HostBuffers.ScatterBlob` (kind 6 de `rg_host_copy_road_texture`) : billes et débris de bord de piste posés par `ScatterPublisher` (pavés de 8 m autour du véhicule, rayon selon le préréglage ; la carte des bas-côtés de `VergePublisher` et lui calculent sur un `BackgroundWorker` réutilisé, lecture du préréglage comprise, donc 0 octet par `Tick`) ; `FrameView.OpponentExtras` porte aussi les dégâts des adversaires (poids de zone, roues cassées, aileron et splitter), tirés d'`OpponentState` par `OpponentPublisher`.
- `FrameView.SprayCars` / `SprayPuffs` / `SprayPuffCount` / `WindscreenSprayKgPerM2PerS` : gerbes d'eau écrites par `SprayPublisher` (`SprayPlume`), joueur et adversaires.
- `HostAction` : actions envoyées par le client (identifiants stables).
- `ViewFeelDriver` (`Presentation/`) et `ViewFeelSession` : ressenti de la vue, calculé par l'hôte et publié par la pose de caméra et `FrameView.Inputs.SteeringWheelRadians` (aucun champ de plus pour les clients). Réglages `view-feel.json` écrits par le catalogue d'options (groupe `view`, `OptionCatalog.ViewFeel.cs`), relus à chaque image par révision : volant virtuel (`ControlsService.DisplayedWheelAngle`, volant réel seulement, jamais en rejeu), extrapolation de l'interpolateur (désactivée par défaut), regard vers le virage et stabilisation de l'horizon (0 % par défaut), champ de vision calculé d'après l'écran (option **Calculer le champ de vision** : applique 2·atan(h / 2d) à la vue habitacle ; la valeur réglée à la main reste prioritaire tant qu'on ne calcule pas), suivi de tête OpenTrack.
- `OpenTrackReceiver` (`Presentation/`) : thread à part, socket UDP sur 127.0.0.1 (toutes les interfaces seulement sur demande), port 4242 par défaut, désactivé par défaut ; paquets de mauvaise taille ou non finis rejetés ; dernière pose passée au fil principal par `TripleBuffer`. Recentrage : action assignable **Suivi de tête : recentrer** (`ControlActionKind.HeadTrackRecenter`) ou option du même nom. Sans flux pendant 0,5 s la tête revient au centre.
- Latence logicielle du volant : `FrameView.Ffb.WheelTo*` (moyenne, p99, maximum, en ms, dernière seconde ; version 29) et une ligne du journal de la partie à l'arrêt, voir [Session](../RacingGame.Session/README.md). L'écran et l'actionneur ne sont pas compris.
- `OptionCatalog` (`IOptionCatalog`, `Options/`) : table d'`OptionEntry` (un descripteur par option : borne, défaut, visibilité, écriture) lue par le launcher (`OptionReader`) ; `OptionCatalog.Open(content)` hors partie, `OpenInGame` en partie. `IsReadOnly` quand un jeu tourne.
- `HostUserData` : dossier utilisateur par moteur (`HostPaths`, `UserDataLock`), migration et copie des commandes, `SessionRequest` (fichier de requête de session) ; `GameHost.Create` prend le verrou, `Dispose` le libère. `EngineSession` lance le jeu depuis le launcher, ouvre le lien ([lien avec le launcher](#lien-avec-le-launcher)).
- `HostControls` (`Controls/`) : périphériques, profils, liaisons, capture, calibration, assistant et réglage du retour de force (`FfbTuner`) ; `ControlsService` reste interne.
- `PauseArbiter` : seul appelant de `RealtimePhysicsLoop.SetPaused` (raisons Editing, Replay, User, Countdown) ; Échap en pause, Maj+Échap quitte, reprise en deux temps (décompte de 3 s) ; `InputRouter` traite les touches du rejeu et de la caméra libre.
- FMOD : `HostOptions.Audio = HostAudio.Fmod` fait créer le backend par l'hôte (`Host` référence `Audio.Fmod`).
- `ReplayDirector` : rejeu par `SessionRequest` et par ligne de commande.
- `FrameView`, `HostBuffers`, `FrameViewBuilder` : disposition de l'image et son remplissage.
- `RenderSettingTable` (`Options/`) : catalogue des réglages graphiques fins par moteur et valeurs de préréglage par qualité (`IsDecidedByHost`). `rg_host_render_setting_effective` renvoie la valeur décidée : le choix enregistré s'il existe, sinon le préréglage du moteur et de la qualité. `FrameView.RenderSchedule` (`RenderScheduleFeature`) publie `MirrorsDue`, `ProbeDue` et `Frame` pour que les clients rafraîchissent rétroviseurs et sonde sans compteur propre.
- `HealthView` (`FrameView.Health`) : arrêt de la simulation sur une `SimulationFaultException` (`Faulted`, `FaultTick`), relu à chaque image.
- `HostEventKind.SimulationFault` (`HostEvents`) : événement émis au passage en défaut, avec le message ; le client affiche le bandeau de défaut.
- `SessionInfo`, `SessionInfoBuilder`, `GameHost.Info` : données de chargement du client (véhicule : dynamique, pose de départ, dégâts, section visuelle), lues une fois après `Compose`. `SceneRules` : constantes de la scène statique (bas-côtés, rubans, bord de piste), jumelles de `SceneConstants`. `SessionInfo.StageScene.Look` (`StageLook`) : `materials_look.json` v2 en vocabulaire générique (plan 80). `.Roles` et `.Values` (`StageRolesInfo`, `StageValuesInfo`, plan 74) : mêmes données en listes de noms et réglages, dérivées du vocabulaire, encore lues par Godot et Unreal.

## Lien avec le launcher

Le lien relie le jeu et le launcher par un tube nommé (`src/RacingGame.Host/Link/`). Il ne s'ouvre que si `HostOptions.LinkName` est renseigné : le jeu s'y connecte dans `GameHost.Start` (délai de 5 s). Sans nom, ou en cas d'échec, la partie est autonome ; un nom refusé ou injoignable journalise un avertissement. Le launcher crée le tube avant de lancer le jeu, avec le nom `RacingGame.Link.<pid du launcher>.<compteur>`, et le passe par `{link}` dans les arguments (`EngineLaunch.Build`). Un autre moteur obtient le lien en passant ce nom à `HostOptions.LinkName` : [portage](../../docs/portage-moteur.md).

### Messages

UTF-8, un objet JSON par ligne, champ `type` en tête (`LinkMessages.cs`, contexte JSON source-generated). Lecture sur une tâche de fond ; les messages sont traités sur le thread principal (`GameHost.Tick`, `EngineSession.Update`). Version différente : lien fermé, partie autonome. Ligne inconnue : ignorée.

| Sens | `type` | Champs |
|---|---|---|
| jeu → launcher | `hello` | `version` (1), `engine` (`godot`, `unreal`), `pid`, `window` (poignée de la fenêtre du jeu, 0 sans fenêtre) |
| launcher → jeu | `welcome` | `version` (1), `pid`, `window` (poignée de la fenêtre du launcher, 0 sans fenêtre) |
| jeu → launcher | `state` | `revision`, `options` (`id`, `n`, `c`, `v`, `e`, `choices` pour un choix), `descriptors` (descripteurs du jeu, omis si inchangés) |
| launcher → jeu | `set` | `seq`, `id`, `n`, `c` |
| jeu → launcher | `setResult` | `seq`, `status` (`OptionSetStatus`) |
| jeu → launcher | `paused` | `page` (`session` ou `ffb`) |
| jeu → launcher | `resumed` | — |
| jeu → launcher | `ended` | `reason` (`quit`) |
| launcher → jeu | `resume`, `restart`, `quit` | — |

### Options réseau simulé

- `session.netLatencyMs` (délai aller simple par sens) et `session.netLossPercent` (pertes en %) : lues à `SessionStart`, transmises dans `RaceCompositionContext.Network`. À 0 et 0 %, le solo reste sur `InMemoryRaceLink` (comportement d'avant). Les IA passent alors par le transport simulé, avec prédiction. Essai en jeu : Sebring, `porsche_992_gt3_cup`, 8 IA, 100 ms et 2 %.
- `session.aiPipeline` (bascule, avec adversaires) : lue à `SessionStart`, transmise dans `RaceCompositionContext.AiPipeline`. Le monde des IA tourne dans le thread « AI pipeline », un lot derrière le joueur, avec la piste du serveur séparée et une latence de 2 lots au moins ; sans effet avec une latence ou des pertes simulées.

### Options multijoueur

- `session.multiplayer` : `aucun` (défaut, solo), `heberger` ou `rejoindre`. Les autres options n'apparaissent que selon ce choix.
- `session.hostPort` (défaut 47800) et `session.connectionCode` (lecture seule, affiché après « Héberger ») : options d'hôte.
- `session.newHostKey` (booléen) : tire une nouvelle clé de partie (`host-key.txt`, `Multiplayer.HostKeys.New()`) ; l'ancien code cesse de fonctionner.
- `session.joinCode` : code de connexion à saisir pour « Rejoindre ».

Essai en jeu (non lancé) : voir le plan archivé `docs/plans/archives/140-multijoueur-udp/index.md`. Protocole : [ARCHITECTURE.md, « Multijoueur UDP (plan 140) »](../../../docs/ARCHITECTURE.md#multijoueur-udp-plan-140).

### Adversaires IA

- `session.aiLevel` (0 à 100, défaut 80) : niveau des IA, visible si des adversaires sont demandés et hors « Rejoindre ». Vers `HostOptions.AiLevel`.
- `HostOptions.AiLineCacheDirectory` : dossier du cache des lignes apprises (repli calculé et mis en cache si le couple n'a pas de fichier).
- Les IA locales passent par `AiRoster` (`GameHost.AiOpponentFactory`) et `AiLineSource`, sans `OpponentCapability`.

### Options à distance

Le jeu envoie un `state` après `welcome`, après chaque `set` traité, et chaque fois que `GameHost.Options.Revision` change (réglage au volant, touche cockpit) : c'est toujours l'instantané complet, avec les descripteurs. Le launcher applique le dernier reçu.

- Côté launcher, `RemoteOptionCatalog` est le `IOptionCatalog` d'`EngineSession.Options` pendant une partie liée : `GetState` lit le dernier `state`, `Revision` avance à chaque `state`, `IsReadOnly` vaut faux tant que le lien est connecté.
- `Set` envoie `set` et rend `Pending` avec la valeur demandée ; le jeu applique par son propre catalogue (`GameHost.Options.Set`), donc par le chemin des touches cockpit, et répond par `setResult`.
- Le jeu reste seul écrivain de ses réglages et seul propriétaire du volant (verrou jamais passé). Liaisons, profils, calibration et test d'effet restent hors partie.

### Pause liée

Pendant une partie liée, la pause se règle dans le launcher. `GameHost` (`GameHost.Link.cs`) :

- Échap hors pause, ou pendant le décompte (hors rejeu et hors édition, lien utilisable) : la raison `User` est levée, `WindowFocus.BringToFront` met le launcher devant par ce processus, puis `paused` part avec `page` = `session` ; l'état est `HostPauseState.PausedInLauncher` (couple nul, comme la pause autonome).
- L'action `FfbSettings` fait la même chose avec `page` = `ffb`. Sans lien utilisable, elle reste une notice (`FfbTuner`).
- `resume` (ou Échap dans la fenêtre du jeu) : `resumed` part, puis le décompte de reprise (`ResumeCountdownSeconds`, 3 s) ; `restart` relance l'essai (`QueueReset`) puis reprend.
- `quit` lève `HostEventKind.QuitRequested` ; `ended` part dans `Dispose`.
- Lien rompu pendant la pause : retour à `HostPauseState.Paused` (pause autonome), Échap reprend.
- Le client n'ajoute rien à la pause liée, sauf le bandeau « Pause — réglages dans le launcher » (`MinimalHud.Fault.cs`).

### EngineSession

`EngineSession` (launcher) porte toute la séquence :

- États `EngineSessionState` : `Ready` (aucun jeu), `Running`, `Paused` ; `PausedPage` vaut `session` ou `ffb` en `Paused`. `IsLinked` vaut vrai quand le jeu a ouvert le lien.
- `Options` : catalogue distant si la partie est liée, sinon `ReadOnlyOptionCatalog` sur les options du dossier utilisateur (lecture seule, quel que soit le verrou).
- `Resume()` et `Restart()` (en `Paused`) : `WindowFocus.BringToFront(GameWindow)`, puis envoi de `resume` ou `restart`.
- `Quit()` : envoi de `quit` ; `Ready` à la sortie du processus, ou après 10 s.
- `NewSession()` : `Quit()`, puis relance dès `Ready` avec la requête courante.
- Le lien n'est créé que si les arguments contiennent `{link}`. `WindowHandle` (poignée de la fenêtre du launcher) part dans `welcome`.

## Réglages du garage (groupe `setup`)

`OptionCatalog.Setup.cs` publie le groupe d'options `setup` : `setup.profile` (réglage choisi pour la voiture et le circuit courants), `setup.name`, `setup.saveAs`, `setup.duplicate`, `setup.delete`, `setup.reset`, `setup.status`, et une option réelle `setup.value.<id>` par réglage du catalogue `SetupCatalog` (visible si la voiture le propose ; bornes, pas et origine rafraîchis à chaque changement de voiture). Les réglages nommés sont lus et écrits dans `vehicle-setups.json` (`VehicleSetupStore`, dossier utilisateur). `OptionCatalog.ResolveSetup` donne le réglage de la session ; `HostServices.CreateSession` le place dans `HostOptions.Setup`, et `PlayerSetupReader.ReadManifest` (`Garage/`) l'applique au manifeste du joueur avant le calcul des caractéristiques (même chemin que l'essence et le composé). Origine pour l'IA, un rejeu et toute course en ligne (le protocole ne transmet pas le réglage, `SetupOnlineMessage`). Le contrat de frontière n'est pas touché.

## Racine native (Host.Native)

`RacingGame.Host.Native` donne l'hôte à un client non .NET par une DLL NativeAOT (60 exports `rg_*`, `RG_API_VERSION` 28, `FrameView` version 26, dont `rg_host_settle_soft_parts` (pilote et filet stabilisés), `rg_host_rehearse_dashboard`, `rg_host_rehearse_wipers`, `rg_host_grass_chunk`, `rg_host_set_tire_points` (sommets des pneus envoyés par le client, mesurés par l'hôte), `rg_host_set_keychain_contacts` (volumes de contact de la peluche mesurés par le client), `rg_ffb_sample` de 56 octets (couple mesuré, âge, essai, échantillons manqués, saturation, statut), `rg_content_describe_stage`, `rg_content_describe_vehicle` et `rg_content_free` (description de scène en JSON), en-tête `src/RacingGame.Host.Native/include/rg_host.h`). `NativeHost.Create` ne fait que traduire les options en `HostOptions`. L'API C, les options, les erreurs, les constantes et les touches sont décrites dans [portage](../../docs/portage-moteur.md#3-intégration-unreal-état-réel) ; la construction de la DLL est dans [tools/native](../../tools/native/README.md).

## Règle de dépendance

- Les références de projet sont celles de la table « Modules » de [docs/ARCHITECTURE.md](../../docs/ARCHITECTURE.md#modules), vérifiées par le scénario « architecture ». Ne référence ni Godot ni le client.
- Compatible AOT (`IsAotCompatible`), comme `RacingGame.Frontend`.
- Le client (`RacingGame.Client.Godot`) dépend de cette façade, jamais l'inverse.

## Présentation (Host/Presentation)

Calculs de présentation purs (sans Godot, sans allocation par pas), faits par l’hôte à partir des états publiés par le solveur. Chaque composant est documenté par son `/// <summary>`. Les fonctionnalités de l’hôte (modules `IHostFeature`) s’inscrivent dans `Host/Features/` (`HostFeatures.All`) ; `Host/Presentation/` garde les calculs et publieurs qu’elles appellent.

- Publieurs (plan 68, `FrameView` version 11, API C 14) : `SurfacePublisher` (remplit `view.Surface`, film d'eau), `HudPublisher` (`view.Hud`, libellés du rejeu), `DashboardPublisher` (`view.Dashboard`), `WeatherFxPublisher` (`view.WeatherFx`), `EffectsPublisher` (`view.Effects`), `CameraDirector` (`view.Camera` : poursuite, postes TV, embarquée, capot, arrière, caméras de rejeu). Ils tournent sur le thread principal, une fois par image, jamais dans les boucles 1 000 Hz et 360 Hz.
- `FrameView.Photo` (version 21, `PhotoView`) : mode photo (`GameHost.Photo.cs`, état `PhotoMode` de `RacingGame.Frontend`). Actions de commande `PhotoMode` (F11 par défaut), `PhotoCapture` (Entrée), `PhotoFocal*` (1 / 2), `PhotoAperture*` (3 / 4), `PhotoExposure*` (5 / 6), réglables dans Commandes (groupe « Mode photo ») ; Échap sort. Entrer lève `PauseReason.Photo`, active la caméra libre en orbite et met le rejeu en pause ; sortir rétablit l'état d'avant. Actif : FOV de `Camera` = optique de la focale, `CameraDirector` suspendu (`ReplayShot` 0).
- `FrameView.Season` (version 20, `SeasonView`) : `SeasonPublisher` publie feuillage, couleurs d'automne, floraison, poussée de printemps (32 essences, rang de `species.json`) et verdure de l'herbe ; mode 1 si le ciel est en mode Date, `time.season` vaut `Date` et l'effet `Seasons` (F+22) est actif ; recalculé une fois par jour local.
- `FrameView.Sky` (version 17, `SkyView`) : `SkyPublisher` publie le soleil et le ciel, mode Date seulement si le réglage « Heure » le demande et que `site.json` existe (`SiteData`, `SolarEphemeris`, `SkyGeometry`, `SkyLightModel`) ; sinon mode Actuel. Journal `SITE absent <stage>` une fois par séance.

- `DriverBodyDynamics` : tête et torse du pilote retenus par le harnais (ressorts amortis sur trois axes, déplacement borné). Pilote la caméra intérieure et les sangles d’épaule ; l’hôte applique l’intensité utilisateur et publie `FrameView.Driver`.
- `KeychainPendulumDynamics` (+ `KeychainPendulumSettings`) : peluche suspendue au rétroviseur, pendule sphérique à fil unilatéral, visuel seul.
- `WindowNetDynamics` : filet de vitre, ressorts peu amortis et ondulation excitée par la variation d’accélération. Publié dans `FrameView.WindowNet`, appliqué par le shader de `VehicleWindowNet` et son pendant Unreal.
- `DashboardLightsEngine` : logique pure, signaux et temps réel en entrée, état de chaque LED en sortie. Le clignotement suit l’argument temps, jamais le nombre d’appels. `DashboardPublisher` publie les voyants dans `DashScreen.Lights` (ordre de `VehicleVisualInfo.DashboardLightNodes`, 32 au plus) ; `RehearseDashboard` et `RehearseWipers` les rejouent hors partie, publiés par `Tick` tant qu’ils sont actifs.
- Pare-brise : `WindscreenDrops`, `WindscreenFilm`, `WindscreenWater`, `WindscreenAirflow` et `WindscreenGlass` (section suivante).
- Particules (plan 81) : `ParticlePublisher` publie chaque particule dans `FrameView` (`rg_host_particle_spawns`, cm et cm/s, portée des gerbes 80 m) ; `ParticleLooks` publie la table d'apparences par genre (`rg_host_particle_looks`). `EffectsPublisher` fixe les masses et plafonds par image. Les clients (Godot `GpuParticles3D`, Unreal Niagara `NS_RgParticles`) ne font qu'émettre ces nombres.

### Pare-brise : gouttes simulées

`Host/Presentation/WindscreenDrops` (C# pur, sans Godot, 0 allocation dans `Step`) simule des gouttes persistantes sur la vitre (lagrangien, plafond `Capacity`) et un film eulérien `FilmCellsX × FilmCellsY`. Repère vitre (`WindscreenGlass`) : rectangle [0 ; W] × [0 ; H], origine en bas à gauche, y vers le haut de la pente ; au plus 4 balais (`WindscreenBladeGeometry`).

Ordre d'un pas : sous-pas `SubstepSeconds` avec angles de balai interpolés, puis impacts (Marshall-Palmer, éclatement de Weber), forces (adhérence, gravité, traînée et carte d'écoulement, inertie, vibrations), coalescence (grille de hachage), film (spray, séchage, perlage, sillages), balai (bourrelet, transport centrifuge, dépôt, stries).

| `WindscreenDropSpecs` | Unité | Défaut | Rôle |
|---|---|---|---|
| `Capacity` | gouttes | 4096 | plafond du lagrangien |
| `SubstepSeconds` | s | 1/240 | pas interne |
| `Seed` | — | `0x9E3779B9` | graine du générateur |
| `ContactAngleRad` | rad | 60° | angle de contact, donne le rayon de contact |
| `AdvancingAngleRad` / `RecedingAngleRad` | rad | 70° / 40° | angles d'avancée et de recul |
| `DynamicAdhesionRatio` | — | 0,6 | part de l'adhérence statique retenue en glissement |
| `ViscousCoefficient` | — | 60 | amortissement visqueux |
| `DragCoefficient` / `BoundaryLayerFactor` | — | 1 / 0,5 | traînée et couche limite |
| `SplashDryA` / `SplashWetA` | — | 5264 / 1320 | seuil de Weber d'éclatement, vitre sèche / mouillée |
| `SplashDepositFraction` | — | 0,5 | part de la masse éclatée redéposée près de l'impact |
| `MaxContactRadiusMeters` | m | 0,008 | rayon de contact maximal |
| `TrailThicknessMeters` | m | 8e-6 | épaisseur du film laissé par une goutte qui glisse |
| `FilmCellsX` / `FilmCellsY` | cellules | 128 / 64 | grille du film |
| `BeadUpThicknessMeters` | m | 40e-6 | épaisseur d'un bourrelet de perlage |
| `DryingSeconds` | s | 90 | constante de séchage hors pluie |
| `WiperResidualMeters` | m | 2e-6 | film résiduel laissé par le passage d'un balai |
| `BeadMobilitySeconds` | s | 0,01 | mobilité du bourrelet sous transport centrifuge |

Scénarios `pare-brise simulé : …` (`tests/`, `WindscreenDropScenarios`) : impacts, adhérence et gravité, traînée et écoulement, inertie et vibrations, coalescence, budget (mesure seulement), film et sillages, balai.

## Enregistrement des tours du joueur (GameHost.Recording)

- L'enregistreur est réapprovisionné et préremplis sur le thread principal. Le préremplissage couvre 300 s de commandes à la fréquence de la session, borné à 64 Mo et à au moins 16 blocs ; la réserve de blocs reste égale à ce nombre.
- Le thread principal reprend les essais finis et écrit les tours utiles en tâche de fond. Tant qu'aucun tour n'est écrit, `Tick` ne fait aucune allocation.

## Course et fantôme (options)

- **`session.raceLaps`** (groupe `session`, à la prochaine session) : nombre de tours de la course, 0 pour la partie libre. Avec des tours, la grille s'allume (cinq feux) puis le départ ; les IA restent retenues jusqu'à l'extinction. Le directeur (`RaceDirector`) porte les phases, les drapeaux et les pénalités.
- **`session.ghost`** (groupe `session`, à la prochaine session) : fantôme du meilleur tour. Actif seulement en contre-la-montre (0 adversaire, 0 tour) ; un tour plus lent que le fichier chargé ne le remplace pas.
- **`hud.standings`** (groupe `hud`, immédiate) : tour du classement de course dans le HUD. Affiché par défaut ; le choix est mémorisé dans le profil actif et relu à chaque image par `HudPublisher`.

## Atelier voiture (Host/Workshop)

Lien d'une partie en solo avec [`tools/car_workshop`](../../tools/car_workshop/README.md). Sans atelier ouvert, `VehicleWorkshop.TryConnect` rend null et la partie est composée comme d'habitude ; rejeu, adversaires et multijoueur l'excluent.

- `WorkshopCar` remplace le solveur du joueur : deux `VehicleSimulator` (A et B) échangent leur état entre deux pas. Le couple passe de l'un à l'autre en 40 ms.
- Retour à un point : l'état du solveur est relu, la voiture reste figée `HoldSeconds`, puis `ConfiguredDriver.SyncGear` rend le bon rapport à la boîte.
- `WorkshopSteering` enveloppe le traitement du retour de force ; `ForceFeedbackProcessor.Retune` en change les réglages sans couper la force.
- Messages (`WorkshopMessage`) : une ligne JSON chacun, lus et écrits hors du thread de simulation.

Contrôles : [tests](../../tests/RacingGame.Host.Tests/AtelierVoitureTests.cs), et `verifier jeu` de l'outil avec le client Godot.

## Voir aussi

- [Guide de portage moteur](../../docs/portage-moteur.md) : contrat de `FrameView` et cibles Unreal et Unity.
- [RacingGame.Frontend](../RacingGame.Frontend/README.md) : logique pure consommée par l'hôte.
- [rg_host.h](../RacingGame.Host.Native/include/rg_host.h) : API C de la DLL native (client non .NET).
