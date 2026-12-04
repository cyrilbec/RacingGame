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

## Ajouter un champ à FrameView

1. Ajouter le champ à la structure, l'écrire dans `FrameViewBuilder` ou le publisher concerné (`*Publisher`).
2. Incrémenter `FrameView.CurrentVersion` si la disposition change, et mettre à jour le contrat du plan.
3. Lire le champ dans un fichier du client, par `FrameView` seulement.
4. Le scénario « frontière : champs consommés » échoue si un champ n'est jamais écrit (≠ 0 dans la session du client factice) ou jamais lu par le client ; les exceptions sont listées dans le contrat.
5. Relancer `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --write-native-header` et versionner `rg_frame_view.h` (le scénario « natif : en-tête à jour » échoue sinon).

## Types publics principaux

- `GameHost` : point d'entrée de la composition et de la boucle.
- `HostOptions` : options de lancement (dont `--replay` et `Opponents`, 31 véhicules adverses au plus, sans effet pendant un rejeu ; l'hôte câble l'IA : un `AiDriver` par adversaire, créé une fois à la composition, à partir de la capacité de conduite fournie par `OpponentCapability` ; sans elle ni fabrique explicite, les adversaires restent immobiles). `RacingGame.Host` référence `RacingGame.AI` ; `Session` ne le référence pas.
- `FrameView.Opponents` / `OpponentCount` (version 4) et `SessionInfo.Opponents` : adversaires interpolés au même retard que le joueur, rotation des roues intégrée par l'hôte.
- `FrameView.SprayCars` / `SprayPuffs` / `SprayPuffCount` / `WindscreenSprayKgPerM2PerS` (version 5, plan 40) : gerbes d'eau écrites par `SprayPublisher` (`SprayPlume`), joueur et adversaires.
- `HostAction` : actions envoyées par le client (identifiants stables).
- `OptionCatalog` (`IOptionCatalog`, `Options/`) : table d'`OptionEntry` (un descripteur par option : borne, défaut, visibilité, écriture) lue par le launcher (`OptionReader`) et par `SessionSetup` du client ; `OptionCatalog.Open(content)` hors partie, `OpenInGame` en partie. `IsReadOnly` quand un jeu tourne.
- `HostUserData` : dossier utilisateur par moteur (`HostPaths`, `UserDataLock`), migration et copie des commandes, `SessionRequest` (fichier de requête de session) ; `GameHost.Create` prend le verrou, `Dispose` le libère. `EngineSession` lance le jeu depuis le launcher.
- `HostControls` (`Controls/`) : périphériques, profils, liaisons, capture, calibration, assistant et réglage du retour de force (`FfbTuner`) ; `ControlsService` reste interne.
- `PauseArbiter` : seul appelant de `RealtimePhysicsLoop.SetPaused` (raisons Editing, Replay, User, Countdown) ; Échap en pause, Maj+Échap quitte, reprise en deux temps (décompte de 3 s) ; `InputRouter` traite les touches du rejeu et de la caméra libre.
- FMOD : `HostOptions.Audio = HostAudio.Fmod` fait créer le backend par l'hôte (`Host` référence `Audio.Fmod`).
- `ReplayDirector` : rejeu par `SessionRequest` et par ligne de commande.
- `FrameView`, `HostBuffers`, `FrameViewBuilder` : disposition de l'image et son remplissage.
- `HealthView` (`FrameView.Health`) : arrêt de la simulation sur une `SimulationFaultException` (`Faulted`, `FaultTick`), relu à chaque image.
- `HostEventKind.SimulationFault` (`HostEvents`) : événement émis au passage en défaut, avec le message ; le client affiche le bandeau de défaut.
- `SessionInfo`, `SessionInfoBuilder`, `GameHost.Info` : données de chargement du client (véhicule : dynamique, pose de départ, dégâts, section visuelle), lues une fois après `Compose`.

## Règle de dépendance

- Les références de projet sont celles de la table « Modules » de [docs/ARCHITECTURE.md](../../docs/ARCHITECTURE.md#modules), vérifiées par le scénario « architecture ». Ne référence ni Godot ni le client.
- Compatible AOT (`IsAotCompatible`), comme `RacingGame.Frontend`.
- Le client (`RacingGame.Client`) dépend de cette façade, jamais l'inverse.

## Présentation (Host/Presentation)

Calculs de présentation purs (sans Godot, sans allocation par pas), faits par l’hôte à partir des états publiés par le solveur. Chaque composant est documenté par son `/// <summary>`.

- `DriverBodyDynamics` : tête et torse du pilote retenus par le harnais (ressorts amortis sur trois axes, déplacement borné). Pilote la caméra intérieure et les sangles d’épaule ; l’intensité utilisateur est appliquée côté client.
- `KeychainPendulumDynamics` (+ `KeychainPendulumSettings`) : peluche suspendue au rétroviseur, pendule sphérique à fil unilatéral, visuel seul.
- `WindowNetDynamics` : filet de vitre, ressorts peu amortis et ondulation excitée par la variation d’accélération. Pilote le shader de `VehicleWindowNet` côté client.
- `DashboardLightsEngine` : logique pure, signaux et temps réel en entrée, état de chaque LED en sortie. Le clignotement suit l’argument temps, jamais le nombre d’appels.
- Pare-brise : `WindscreenDrops`, `WindscreenFilm`, `WindscreenWater`, `WindscreenAirflow` et `WindscreenGlass` (section suivante).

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

Scénarios `pare-brise simulé : …` (`src/RacingGame.Physics.Headless/WindscreenDropScenarios.cs`) : impacts, adhérence et gravité, traînée et écoulement, inertie et vibrations, coalescence, budget (mesure seulement), film et sillages, balai.
## Voir aussi

- [Guide de portage moteur](../../docs/portage-moteur.md) : contrat de `FrameView` et cibles Unreal et Unity.
- [RacingGame.Frontend](../RacingGame.Frontend/README.md) : logique pure consommée par l'hôte.
- [rg_host.h](../RacingGame.Host.Native/include/rg_host.h) : API C de la DLL native (client non .NET).
