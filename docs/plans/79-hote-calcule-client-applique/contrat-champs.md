# Contrat — champs publiés et commandes (écrit au prompt 01)

Lu par les prompts 02, 06 à 10.

- Versions : `RG_API_VERSION` 19, `FrameView.CurrentVersion` 15, posées au prompt 02 (une seule fois).
- Structures en `Pack = 4`, jumelles dans `rg_host.h`. Nouveaux blocs de `FrameView` ajoutés après `Scatter` ; les blocs existants grandissent en place.
- Tout membre nouveau du contrat porte son `[NativeExport]` (aucune dette nouvelle). Publication : 0 octet par `Tick`.
- Repères : « modèle » = +X droite, +Y haut, +Z arrière (m) ; « moteur » = repère et unités du moteur ; « ISO » = x avant, y gauche, z haut (m). Radians, secondes.
- Toute remise à zéro d'essai remet à zéro les états ci-dessous.

## Session de référence

« Base+ image 400 » : `ProbeScript.Base` (`RunBase`), avec en plus avant le départ :

- `SetBodyBounds(min (-2.30, -1.02, -0.45), max (2.20, 1.02, 0.85))` ;
- `SetWindscreen(1.4 x 0.7 m, inclinaison 0.5, un balai : pivot (0.3, 0.02), zéro (1, 0), sens +1)`.

Image 400 = vue rendue par le 401e `Tick` (indices à partir de 0, 1/60 s) : tick 3334, essai 1, sans pause, 42.15 km/h, rapport 3. Tolérance : 1e-4 (1e-5 sur les petites longueurs). « Appel » = valeur d'une fonction pure à entrées données, indépendante de la session.

## Champs de `FrameView`

| Chemin | Type, unité, taille | Publieur | Lot | Référence (Base+ image 400) |
|---|---|---|---|---|
| `Keychain.PositionMeters`, `VelocityMps`, `TwistRad`, `Squash`, `LengthMeters` | existants | `DriverPublisher` | 06 | pos (0.00927, -0.07667, 0.04622) ; vit (-0.01791, 0.03311, 0.05851) ; torsion 0.48856 ; écrasement 0.03395 ; longueur 0.09 |
| `Keychain.Direction` | `Vector3` unitaire, modèle, 12 o ; -Y si dégénéré | `DriverPublisher` (`Direction`) | 06 | (0.10300, -0.85183, 0.51359) |
| `Keychain.AxisX` | `Vector3` unitaire, modèle, 12 o : `TwistFrame(Direction).E1` tourné de `TwistRad` autour de `Direction` | `DriverPublisher` | 06 | (0.87831, 0.32023, 0.35499) |
| `Keychain.Slackness` | `float` 0..1 (tension : 0 = tendue), 4 o | `DriverPublisher` (`Slackness`) | 06 | 0 |
| `Keychain.LoopDistanceMeters` | `float` m, 4 o : `max(distance - l, 1e-4)`, `l` = boucle-centre reçu, mis à 0 s'il atteint 0.8 x longueur | `DriverPublisher` | 06 | 0.09000 (l = 0) ; 0.04000 (l = 0.05) |
| `Driver.*` | existants (pose du pilote) : rien à ajouter | `DriverPublisher` | 06 | tête (0.00024, -0.00030, 0.01130) |
| `WindowNet.CenterOffsetMeters`, `WindowNet.RippleMeters` | `WindowNetView` : `Vector3` modèle + `float` m, 16 o ; non multiplié par `ViewMotionPercent` | `DriverPublisher` (`WindowNetDynamics`, même force et même pas que le pilote) | 06 | (0.00011, -0.00015, 0.00103) ; 0.001148 |
| `DashScreen.Lights[32]`, `DashScreen.LightCount` | `DashLedView { float R, G, B, Intensity; byte Lit }` (20 o x 32) + `byte` ; ordre de `DashboardLightNodes` ; 0 sans voyants | `DashboardPublisher` (`DashboardLightsEngine` ; temps = cumul des deltas réels de `Tick` depuis la création) | 07 | 17 voyants ; seul l'indice 16 allumé : (1.000, 0.910, 0.753), intensité 2 ; les autres 0 |
| `Stage.HasDelta`, `Stage.HasBest` | deux `byte` 0/1 (écart au meilleur tour, meilleur temps) | `FrameViewBuilder` | 09 | 0, 0 (`Flags` = 4) ; à chaque image égaux aux bits 0 et 1 de `Flags` |
| `BodyAnchors.Hood`, `Rear`, `Valid` | `BodyAnchorsView` : deux `Vector3` moteur dans le repère de la voiture, `byte` (0 avant `SetBodyBounds`), 28 o | `CameraAnchorRules` à la réception de la boîte, recopié à chaque image | 08 | `Valid` 1 ; capot (0.01790, 0.75000, -1.15563), arrière (0.01790, 0.70000, 2.35000) (axes Godot) |
| `Wake.Count`, `Wake.Cars[8]` | `WakeView` : `int` + `WakeCar { Vector3 Position; float Speed; Vector3 Direction }` (28 o x 8), moteur, m/s ; 228 o | nouveau publieur (`WakeSelector.Select`), après la caméra et les gerbes | 09 | 2 voitures : [0] (232.9765, -13.9481, -386.9868), 11.707, (-0.99998, 0.00575, 0.00230) ; [1] (208.2211, -13.9955, -377.1475), 12.623, (-0.82999, -0.00389, 0.55776) |
| `Weather.Look` | existant : Godot le lit, rien à ajouter | `WeatherPublisher` | 09 | voir `WaterFixture.Look` |

Le client garde : le dessin de la ficelle et de la peluche (courbe du mou, échelle d'écrasement), le décalage des ancres avec le centre de masse publié, la coupure de l'effet de sillage.

## Description et tampons

| Chemin | Type, taille | Source | Lot | Référence |
|---|---|---|---|---|
| `VehicleVisualInfo.DashboardLightNodes` (et `rg_vehicle_visual_info`) | noms de nœuds, vide sans voyants ; 32 au plus (refus au chargement au-delà) | `DashboardLightsEngine.Nodes` | 07 | 17 ; premier `Asset/COCKPIT_HR_185/LEDRPM_0_261`, dernier `Asset/COCKPIT_HR_185/LED_LIGHTS_208` (autres véhicules : 10 et 16) |
| `VehicleVisualInfo.DashboardSignals` (et C) | 29 noms, indice = position | `DashboardSignal.All` | 08 | `engineRunning` 0, `rpm` 9, `lapDeltaSeconds` 25, `damageWarning` 28 |
| `GrassInfo.PointOrder` (et C) | `int[PointsPerSide²]` (2304) : ordre mélangé des points d'un pavé, `new Random(5).Shuffle` (celui de Godot) | hôte, à la description | 09 | début : 779, 656, 607, 1441, 1069, 2139, 342, 2190 |
| `GrassInfo.Hash`, `ScatterHashInfo` | retirés (avec `ARacingGrass::Hash`) | — | 09 | — |
| `StageInfo.OverlayReady` | `bool { get; set; }` écrit par l'hôte : faux à la description, vrai au `Tick` où le maillage est construit | hôte | 09 | vrai |
| `IWindscreenBuffer.SweptCoverage`, `UnsweptCoverage`, `FilmVolumeM3` (sortie de `rg_host_windscreen_water`) | `float` 0..1 (moyenne balais x secteurs ; 0 sans balai), `float` 0..1, `float` m³ | `WindscreenBuffer` | 07 | voir répétition des essuie-glaces |
| `IHostBuffers.Windscreen` (existant) | gouttes (m), film µm rangée 0 en haut (l'ancienne `FilmThickness` : m, rangée 0 en bas) | `WindscreenBuffer` | 07 | mouillé, 4088 gouttes, film 128 x 64, somme 307.193 µm, pluie 3.519 mm/h |
| `IHostBuffers.VergeMap`, `VergeOriginMeters`, `VergeRevision` (existants) | rien à ajouter ; triangles de la physique et non plus du maillage client | `VergePublisher` | 09 | appel : triangle (0,0) (10,0) (0,10), origine (-8,-8) : 512², 820 octets à 0, 4656 sous 255, somme 66194771. En session : carte = `BuildVergeMap(triangles de l'hôte, VergeOriginMeters)`, révision ≥ 1 (origine dépendante du fil de travail : ne pas la figer) |
| `WaterFixture.Look` | `WeatherLookView` calculé par `PublishWaterFixture` (base de `SetWeatherBase` ; nuages `(couverture - 0.2) / 0.8`, pluie `intensité / 100`, sol `profondeur / 0.001`, bornés 0..1) | `HostWeatherLook` | 09 | appel (base de `RunBase`, 0.5, 0.7, 1) : soleil 0.9 ; ambiante (0.388, 0.47975, 0.577, 1), 0.752 ; fond 0.775 ; brouillard (0.55, 0.565, 0.635, 1), ciel 0.7, densité 0.0013086 ; ajustement 1, saturation 0.825 ; sol 1 |

## Commandes

| Membre et export | Entrées → sortie | Remplace | Lot | Référence |
|---|---|---|---|---|
| `KeychainContactsCommand.LoopToCenterMeters` (`rg_host_set_keychain_contacts`, un paramètre de plus ; aussi par `AnchorsCommand.KeychainContacts`) | `float` m mesuré par le client sur la peluche | règle des 80 % des deux clients | 06 | voir `LoopDistanceMeters` |
| `IGameSession.SettleSoftParts(Vector3 force, float seconds)` (`rg_host_settle_soft_parts`) | force spécifique modèle (m/s²), à 120 Hz depuis le repos, sans toucher à la partie → `SoftPartsView { DriverMotionView Driver; WindowNetView WindowNet }` | `CreateDriverBody`, `CreateWindowNet` (vérification) | 06 | appel (0, 9.80665, 14.7), 2 s, 100 % : tête (0, 0, -0.03575), torse (0, 0, -0.02145), tangage 0.04290, roulis 0 ; filet (0, 0, -0.00447), ondulation 0 |
| `IHostCommands.SetWindscreen` (existant, `rg_host_set_windscreen`) | `WindscreenFrame` : Godot l'envoie comme Unreal (calcul de `WindscreenRain.Create`) ; vent nul (`SetWind` n'a aucun appelant) | `CreateWindscreenWater` | 07 | voir tampon |
| `IGameSession.RehearseDashboard(in DashboardRehearsalCommand)` (`rg_host_rehearse_dashboard`) | `Active`, `DashboardView Signals`, `StageView Stage`, `int Page`, `double TimeSeconds`, `byte TyrePresence`, quatre `Vector4` (température °C, pression bar, disque °C, optimale °C) → `DashboardScreenView` (voyants compris). Tant qu'active, `Tick` publie ce résultat dans `DashScreen` ; `Active` = 0 libère. Limites du véhicule : celles de l'hôte | `CreateDashboardRehearsal`, `CreateDashboardLights`, `IDashboardLights` | 07 | signaux `engineRunning` 1, `rpm` 6500, `gear` 3, `speedKph` 180, page 0 : 3 pages, textes « 180 », « 3 », « 6500 tr/min ». Voyants : maître à 0 à t = 9, puis ces signaux à t = 10 : 17 allumés ; à t = 12 : seul l'indice 16 |
| `IGameSession.RehearseWipers(in WiperRehearsalCommand)` (`rg_host_rehearse_wipers`) | `Active`, `Restart`, `Passive`, `int Mode` (0..3), `byte SweepFirst`, `Vector3 Air`, `SpecificForce` (ISO), `float StepSeconds`, `int Steps`, `float RainRateMmPerH` → `WiperRehearsalView { WipersView View; byte Parked }`. État gardé entre appels ; chaque pas avance aussi l'eau du pare-brise si décrit ; `Passive` = dynamique passive de la première lame pendant `Steps` pas ; tant qu'active, `Tick` publie `View` dans `Wipers` ; géométrie : `rg_host_set_wiper_geometry` | `CreateWiperRehearsal`, `IWiperRehearsal` (dette `RG1003` retirée), eau locale de `DriveWindscreen` | 07 | géométrie de `RunBase`, force (0, 0, 9.80665), air nul, 1/120 s. Mode 3, 120 pas : angle mené -1.83947, lacet 0, levée 0, non rangé. Mode 3, 240 pas, pluie 50, vitre de Base+ : angle -2.39523, 4096 gouttes, film 7.429e-6 m³, balayé 0.058214, non balayé 0.069444. Passif, air (-40, 10, 0), 240 pas : lacet 0.001472, levée 0 |
| `IGameSession.SetTirePoints(int wheel, ReadOnlySpan<Vector3> pointsAfd, out TireGeometryView)` (`rg_host_set_tire_points`) | sommets bruts, repère de la roue (axial vers la gauche, avant, bas ; m) → `{ float OuterRadiusMeters, RimRadiusMeters, HalfWidthMeters; byte Measured }` ; échec : géométrie de la roue remise à 0. Retire `SetTireGeometry` / `rg_host_set_tire_geometry` | `TryMeasureTire`, `FRacingCarTires::TryMeasure` | 08 | appel, 64 points : a dans {-0.15, 0.15}, r dans {0.3475, 0.22}, 16 angles, (a, r cos, r sin) : 0.3475, 0.22, 0.15, mesuré |
| `IHostCommands.SetBodyBounds` (existant) | boîte ISO ; Godot ne calcule plus les ancres, lit `BodyAnchors` | `ComputeCameraAnchors` | 08 | voir `BodyAnchors` |
| `IGameSession.GrassChunk(int cellX, int cellZ, Span<GrassPointView>)` (`rg_host_grass_chunk`) | pavé → `PointsPerSide²` x `{ float OffsetXMeters, OffsetZMeters, YawRad, Scale, Draw }` (20 o), indice `j * côté + i`, décalage depuis le coin du pavé dans le plan du sol ; `Scale` selon le style de la spéciale (2 : `0.5 + 1.05 u^1.7`, sinon `0.8 + 0.45 u`). Chargement et streaming, sans allocation. Le client pose les points sur ses maillages | `ScatterUnit`, hachage porté d'Unreal | 09 | appel, pavé (0, 0), point 0 (pavé 6 m, 48 par côté) : (0, 0.1092018), lacet 3.270996, échelle 1.10816 (style 2 : 1.05163), tirage 0.4063646 |

## Retraits sans champ de remplacement

- `HashChunk` : aucun appelant dans les clients (billes et débris déjà publiés), retiré au lot 09.
- `ReadDashboardLights` (remplacé par `DashboardLightNodes`), `TryGetDashboardSignalIndex` (par `DashboardSignals`), `KeychainTwistFrame` (par `AxisX`).
- `ToGodotPosition`, `ToIsoPosition`, `ToGodotRotation`, `ToEngineDirection` (lot 10) : conversion locale au client.
- Dettes `RG1005` de `DashboardView` (lot 07) : aucun champ, les clients lisent `Values` et `AvailableMask`. `StageView.IsRunning`, `IsFinished`, `SimulationActive` (lot 09) : lus sur `State` et `Flags` ; `Delta`, `Best` : `HasDelta` + `DeltaSeconds`, `HasBest` + `BestSeconds`.

## État d'Unreal (constaté au prompt 01)

- Voyants : aucune application (aucun nœud de voyant piloté) ; à ajouter au lot 07. Répétitions : aucune.
- Herbe : `RacingGrass.cpp` refait le tirage (`Hash`, paramètres `grass.hash`) et son propre ordre (`FRandomStream(5)`, différent de Godot) : les deux remplacés par `GrassChunk` et `PointOrder` au lot 09.
