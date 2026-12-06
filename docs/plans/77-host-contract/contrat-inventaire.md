# Contrat — inventaire mesuré et découpage

Lu par les prompts 02 à 14. Écrit au prompt 01 : les sections ci-dessous sont remplacées par la liste exhaustive mesurée. Un prompt suivant ajoute une ligne de décision, ne renomme pas une entrée.

## Types publics de `RacingGame.Host`

Une ligne par type public (244 mesurés à la rédaction, 142 lus par le client Godot, 37 par l'adaptateur natif).

| Type | Genre | Famille | Lu par (fichiers Godot, Native ; Launcher) | Devenir | Prompt |
|---|---|---|---|---|---|
| AnchorsCommand | record | donnée | G:1 N:1 L:0 | D | 04 |
| AudioBackendContext | record | hôte | G:0 N:0 L:0 | H - | - |
| BodyMotionView | struct | vue | G:1 N:0 L:0 | D | 03 |
| CabinLightingInfo | record | vue | G:1 N:0 L:0 | D | 03 |
| CameraAnchorRules | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| CameraAnchors | record | donnée | G:1 N:0 L:0 | D | 04 |
| CameraView | struct | vue | G:2 N:0 L:0 | D | 03 |
| CenterMirrorInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| ConditionsInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| DamageView | struct | vue | G:1 N:0 L:0 | D | 03 |
| DamageWeights10 | struct | hôte | G:0 N:0 L:0 | H - | - |
| DashSlot | enum | vue | G:5 N:0 L:0 | D | 03 |
| DashSlotView | struct | vue | G:1 N:0 L:0 | D | 03 |
| DashSlots | struct | hôte | G:0 N:0 L:0 | H - | - |
| DashWheelView | struct | vue | G:3 N:0 L:0 | D | 03 |
| DashWheels | struct | hôte | G:0 N:0 L:0 | H - | - |
| DashboardColor | record | hôte | G:0 N:0 L:0 | H - | - |
| DashboardDisplayInfo | record | donnée | G:3 N:1 L:0 | D | 04 |
| DashboardElementConfiguration | class | hôte | G:0 N:0 L:0 | H - | - |
| DashboardElementKind | class | hôte | G:0 N:0 L:0 | H - | - |
| DashboardLayoutId | class | donnée | G:1 N:0 L:0 | D | 04 |
| DashboardLightsConfiguration | class | présentation | G:3 N:0 L:0 | S IPresentationServices | 08 |
| DashboardLightsEngine | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| DashboardPageId | class | donnée | G:3 N:0 L:0 | D | 04 |
| DashboardRehearsal | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| DashboardScreenView | struct | vue | G:3 N:0 L:0 | D | 03 |
| DashboardSignal | class | hôte | G:0 N:0 L:0 | H - | - |
| DashboardSignalId | enum | vue | G:5 N:0 L:0 | D | 03 |
| DashboardSignalIds | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| DashboardSignalValues | struct | hôte | G:0 N:0 L:0 | H - | - |
| DashboardSignals | struct | hôte | G:0 N:0 L:0 | H - | - |
| DashboardValues29 | struct | hôte | G:0 N:0 L:0 | H - | - |
| DashboardView | struct | vue | G:6 N:0 L:0 | D | 03 |
| DirectoryHostContent | class | hôte | G:1 N:3 L:1 | H IHostFactory.OpenContent | 07 |
| DiscGlow4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| DriverBodyDynamics | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| DriverBodySettings | record | hôte | G:0 N:0 L:0 | H - | - |
| DriverMotionView | struct | vue | G:1 N:0 L:0 | D | 03 |
| DynamicsView | struct | vue | G:1 N:0 L:0 | D | 03 |
| EffectsView | struct | vue | G:4 N:0 L:0 | D | 03 |
| EmissionParticleBudget | class | hôte | G:0 N:0 L:0 | H - | - |
| EmissionSpawnView | struct | vue | G:1 N:0 L:0 | D | 03 |
| EmissionSpawns4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| EngineLaunch | class | hôte | G:0 N:0 L:1 | H - | - |
| EngineLaunchSettings | record | hôte | G:0 N:0 L:2 | H - | - |
| EngineSession | class | hôte | G:0 N:0 L:2 | H - | - |
| EngineSessionState | enum | hôte | G:0 N:0 L:2 | H - | - |
| EngineTransform | struct | hôte | G:0 N:0 L:0 | H - | - |
| FfbView | struct | vue | G:1 N:0 L:0 | D | 03 |
| FrameView | struct | vue | G:17 N:2 L:0 | D | 03 |
| FreeCameraCommand | record | donnée | G:2 N:0 L:0 | D | 04 |
| FreeCameraOp | enum | donnée | G:2 N:0 L:0 | D | 04 |
| GameHost | class | interface | G:12 N:2 L:0 | I IGameSession/IHostServices | 05 |
| GrassInfo | record | donnée | G:2 N:0 L:0 | D | 04 |
| GroundView | struct | hôte | G:0 N:0 L:0 | H - | - |
| HealthView | struct | hôte | G:0 N:0 L:0 | H - | - |
| HoodCameraInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| HoodMountInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| HostAction | enum | donnée | G:2 N:1 L:0 | D | 04 |
| HostActionBindings | record | hôte | G:0 N:0 L:1 | H - | - |
| HostActionInfo | record | hôte | G:0 N:0 L:1 | H - | - |
| HostAudio | enum | donnée | G:1 N:1 L:0 | D | 04 |
| HostBindingSlot | enum | hôte | G:0 N:0 L:1 | H - | - |
| HostBindingView | record | hôte | G:0 N:0 L:1 | H - | - |
| HostBuffers | class | interface | G:6 N:1 L:0 | I IHostBuffers | 05 |
| HostCaptureCandidate | record | hôte | G:0 N:0 L:1 | H - | - |
| HostCapturePhase | enum | hôte | G:0 N:0 L:1 | H - | - |
| HostCaptureState | record | hôte | G:0 N:0 L:1 | H - | - |
| HostCommands | class | interface | G:3 N:0 L:0 | I IHostCommands | 06 |
| HostConditions | record | donnée | G:3 N:0 L:0 | D | 04 |
| HostContent | class | interface | G:1 N:2 L:0 | I IContentSource | 07 |
| HostControls | class | hôte | G:0 N:0 L:7 | H - | - |
| HostControlsResult | enum | hôte | G:0 N:0 L:6 | H - | - |
| HostCoordinates | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| HostDamageMode | enum | hôte | G:0 N:0 L:0 | H - | - |
| HostDevice | record | hôte | G:0 N:0 L:1 | H - | - |
| HostDeviceIssue | record | hôte | G:0 N:0 L:1 | H - | - |
| HostDeviceSample | record | hôte | G:0 N:0 L:0 | H - | - |
| HostDiagnostics | class | présentation | G:0 N:1 L:0 | S IHostServices (empreinte FFB) | 08 |
| HostDisplayMode | enum | donnée | G:1 N:0 L:0 | D | 04 |
| HostDrivingPreview | record | hôte | G:0 N:0 L:1 | H - | - |
| HostEngine | enum | donnée | G:2 N:5 L:3 | D | 04 |
| HostEvent | struct | vue | G:1 N:1 L:0 | D | 03 |
| HostEventKind | enum | vue | G:1 N:0 L:0 | D | 03 |
| HostEvents | class | hôte | G:0 N:0 L:0 | H - | - |
| HostFfbOutput | record | hôte | G:0 N:0 L:1 | H - | - |
| HostFfbPoint | record | vue | G:2 N:1 L:0 | D | 03 |
| HostInitialWater | enum | donnée | G:1 N:0 L:0 | D | 04 |
| HostInputInfo | record | hôte | G:0 N:0 L:1 | H - | - |
| HostKeys | class | hôte | G:0 N:0 L:1 | H - | - |
| HostLogLevel | enum | donnée | G:1 N:1 L:0 | D | 04 |
| HostMirror | enum | donnée | G:1 N:0 L:0 | D | 04 |
| HostOptions | record | hôte | G:2 N:1 L:0 | H HostLaunch/SessionStart | 04 |
| HostPaths | class | interface | G:2 N:1 L:2 | I IHostUserData | 08 |
| HostPauseState | enum | hôte | G:0 N:0 L:0 | H - | - |
| HostPointerEvent | enum | vue | G:1 N:1 L:0 | D | 03 |
| HostProfileInfo | record | hôte | G:0 N:0 L:1 | H - | - |
| HostRainTrend | enum | hôte | G:0 N:0 L:0 | H - | - |
| HostRates | class | hôte | G:0 N:0 L:0 | H - | - |
| HostRenderEffect | enum | donnée | G:1 N:0 L:0 | D | 04 |
| HostRenderQuality | enum | donnée | G:2 N:0 L:0 | D | 04 |
| HostReplayPlayback | record | donnée | G:1 N:0 L:0 | D | 04 |
| HostReplayVerdict | enum | donnée | G:2 N:0 L:0 | D | 04 |
| HostReplays | class | interface | G:1 N:0 L:0 | I IHostReplays | 08 |
| HostSceneDescriptions | class | présentation | G:0 N:2 L:0 | S IPresentationServices | 08 |
| HostSettings | class | interface | G:6 N:0 L:0 | I IHostSettings/IHostCatalog | 07 |
| HostSimulatedControls | class | interface | G:1 N:0 L:0 | I IHostSimulatedControls | 06 |
| HostSurfaceKind | enum | vue | G:6 N:0 L:0 | D | 03 |
| HostTextureFolding | class | hôte | G:0 N:0 L:0 | H - | - |
| HostTextureFormat | enum | vue | G:0 N:1 L:0 | D | 03 |
| HostTireGeometry | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| HostUserData | class | interface | G:1 N:0 L:2 | I IHostUserData | 08 |
| HostWaterLevel | enum | hôte | G:0 N:0 L:0 | H - | - |
| HostWeatherLook | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| HostWeatherPreset | enum | donnée | G:1 N:0 L:0 | D | 04 |
| HostWind | record | hôte | G:0 N:0 L:0 | H - | - |
| HostWindMode | enum | hôte | G:0 N:0 L:0 | H - | - |
| HubWheels4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| HudColor | struct | vue | G:2 N:0 L:0 | D | 03 |
| HudColor4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| HudColorF | struct | vue | G:1 N:0 L:0 | D | 03 |
| HudTireBands | struct | hôte | G:0 N:0 L:0 | H - | - |
| HudView | struct | vue | G:2 N:0 L:0 | D | 03 |
| IOptionCatalog | interface | hôte | G:0 N:0 L:5 | H - | - |
| InputHudState | record | hôte | G:0 N:0 L:0 | H - | - |
| InputsView | struct | vue | G:1 N:0 L:0 | D | 03 |
| KeychainBox | record | donnée | G:1 N:0 L:0 | D | 04 |
| KeychainInfo | record | vue | G:1 N:0 L:0 | D | 03 |
| KeychainPendulumDynamics | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| KeychainPendulumSettings | record | donnée | G:3 N:0 L:0 | D | 04 |
| KeychainPlane | record | donnée | G:1 N:0 L:0 | D | 04 |
| KeychainView | struct | hôte | G:0 N:0 L:0 | H - | - |
| LedState | struct | donnée | G:1 N:0 L:0 | D | 04 |
| MirrorSettingView | struct | hôte | G:0 N:0 L:0 | H - | - |
| MirrorSettings4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| MirrorView | record | hôte | G:0 N:0 L:0 | H - | - |
| OpponentExtraView | struct | hôte | G:0 N:0 L:0 | H - | - |
| OpponentExtras | struct | hôte | G:0 N:0 L:0 | H - | - |
| OpponentView | struct | vue | G:2 N:0 L:0 | D | 03 |
| OpponentViews | struct | vue | G:1 N:0 L:0 | D | 03 |
| OpponentWheel | struct | vue | G:1 N:0 L:0 | D | 03 |
| OpponentWheels | struct | hôte | G:0 N:0 L:0 | H - | - |
| OptionApply | enum | hôte | G:0 N:0 L:1 | H - | - |
| OptionBounds | class | hôte | G:0 N:0 L:0 | H - | - |
| OptionCatalog | class | hôte | G:0 N:0 L:0 | H - | - |
| OptionChoice | record | hôte | G:0 N:0 L:1 | H - | - |
| OptionDescriptor | record | donnée | G:1 N:0 L:1 | D | 04 |
| OptionKind | enum | donnée | G:1 N:0 L:1 | D | 04 |
| OptionSetResult | record | donnée | G:1 N:0 L:0 | D | 04 |
| OptionSetStatus | enum | donnée | G:1 N:0 L:0 | D | 04 |
| OptionState | record | hôte | G:0 N:0 L:1 | H - | - |
| OptionValue | record | donnée | G:1 N:0 L:1 | D | 04 |
| OverlayMeshInfo | record | vue | G:4 N:3 L:0 | D | 03 |
| PlantInfo | record | donnée | G:1 N:0 L:0 | D | 04 |
| ProfilePoints9 | struct | hôte | G:0 N:0 L:0 | H - | - |
| RainLightInfo | record | vue | G:1 N:0 L:0 | D | 03 |
| ReplayCommand | record | donnée | G:1 N:0 L:0 | D | 04 |
| ReplayCommandKind | enum | donnée | G:1 N:0 L:0 | D | 04 |
| ReplayStatus | record | donnée | G:1 N:0 L:0 | D | 04 |
| ReplayView | struct | vue | G:2 N:0 L:0 | D | 03 |
| RibbonInfo | record | donnée | G:1 N:0 L:0 | D | 04 |
| RoadFrameInfo | record | vue | G:6 N:1 L:0 | D | 03 |
| RubberFixture | record | donnée | G:1 N:0 L:0 | D | 04 |
| RubberGridInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| RubberSettingsView | record | hôte | G:0 N:0 L:0 | H - | - |
| RubberTextureInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| SceneRules | class | présentation | G:6 N:0 L:0 | S IPresentationServices | 08 |
| SeatView | record | hôte | G:0 N:0 L:0 | H - | - |
| SessionInfo | record | vue | G:5 N:3 L:0 | D | 03 |
| SessionRequest | record | donnée | G:2 N:1 L:0 | D | 04 |
| SimulationSettingsView | record | donnée | G:1 N:0 L:0 | D | 04 |
| SkidPointView | struct | vue | G:2 N:1 L:0 | D | 03 |
| SoilStyle4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| SoilStyleView | struct | vue | G:1 N:0 L:0 | D | 03 |
| SpawnInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| SprayCarView | struct | vue | G:1 N:0 L:0 | D | 03 |
| SprayCarViews | struct | hôte | G:0 N:0 L:0 | H - | - |
| SprayPuffView | struct | vue | G:1 N:0 L:0 | D | 03 |
| SprayPuffViews | struct | hôte | G:0 N:0 L:0 | H - | - |
| SpraySpawns | struct | hôte | G:0 N:0 L:0 | H - | - |
| SprayWheelView | struct | hôte | G:0 N:0 L:0 | H - | - |
| SprayWheelViews | struct | hôte | G:0 N:0 L:0 | H - | - |
| StageInfo | record | vue | G:9 N:2 L:0 | D | 03 |
| StageOption | record | hôte | G:0 N:0 L:0 | H - | - |
| StageSceneInfo | record | donnée | G:3 N:1 L:0 | D | 04 |
| StageView | struct | vue | G:2 N:0 L:0 | D | 03 |
| StageVisualLocation | record | donnée | G:1 N:0 L:0 | D | 04 |
| SuspensionHubView | struct | vue | G:2 N:0 L:0 | D | 03 |
| SuspensionHubWheelView | struct | vue | G:1 N:0 L:0 | D | 03 |
| TireCells96 | struct | hôte | G:0 N:0 L:0 | H - | - |
| TireCompoundView | record | donnée | G:1 N:0 L:0 | D | 04 |
| TireDeformationInfo | record | vue | G:1 N:0 L:0 | D | 03 |
| TireEmissionView | struct | vue | G:2 N:0 L:0 | D | 03 |
| TireEmissions4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| TireShapeView | struct | vue | G:3 N:0 L:0 | D | 03 |
| TireShapes4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| TracksideInfo | record | donnée | G:1 N:0 L:0 | D | 04 |
| TyresView | struct | vue | G:4 N:0 L:0 | D | 03 |
| UnderpassInfo | record | donnée | G:1 N:0 L:0 | D | 04 |
| UserDataLock | class | hôte | G:0 N:0 L:0 | H - | - |
| UserDataMigration | class | interface | G:1 N:0 L:0 | I IHostUserData | 08 |
| UserSettingsView | record | donnée | G:2 N:0 L:0 | D | 04 |
| Utf8Text128 | struct | hôte | G:0 N:0 L:0 | H - | - |
| Utf8Text16 | struct | hôte | G:0 N:0 L:0 | H - | - |
| Utf8Text32 | struct | hôte | G:0 N:0 L:0 | H - | - |
| Utf8Text32Extensions | class | hôte | G:0 N:0 L:0 | H - | - |
| Utf8Text64 | struct | hôte | G:0 N:0 L:0 | H - | - |
| VehicleDynamicsInfo | record | vue | G:3 N:1 L:0 | D | 03 |
| VehicleInfo | record | vue | G:4 N:2 L:0 | D | 03 |
| VehicleNodeInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| VehicleOption | record | hôte | G:0 N:0 L:0 | H - | - |
| VehicleSceneInfo | record | donnée | G:0 N:2 L:0 | D | 04 |
| VehicleSurfaceView | struct | vue | G:1 N:0 L:0 | D | 03 |
| VehicleVisualInfo | record | vue | G:1 N:1 L:0 | D | 03 |
| ViewSettingsView | struct | hôte | G:0 N:0 L:0 | H - | - |
| ViewerCommand | record | donnée | G:1 N:0 L:0 | D | 04 |
| ViewerPose | record | hôte | G:0 N:0 L:0 | H - | - |
| VisualNodesInfo | record | vue | G:1 N:2 L:0 | D | 03 |
| WakeCar | struct | donnée | G:1 N:0 L:0 | D | 04 |
| WakeSelector | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| WaterFilmView | struct | vue | G:1 N:0 L:0 | D | 03 |
| WaterFixture | record | donnée | G:1 N:0 L:0 | D | 04 |
| WaterGridInfo | record | vue | G:2 N:0 L:0 | D | 03 |
| WeatherBaseCommand | record | donnée | G:1 N:0 L:0 | D | 04 |
| WeatherFxView | struct | vue | G:3 N:0 L:0 | D | 03 |
| WeatherKeyInfo | record | hôte | G:0 N:0 L:0 | H - | - |
| WeatherLookView | struct | vue | G:1 N:0 L:0 | D | 03 |
| WeatherSettingsView | record | donnée | G:2 N:0 L:0 | D | 04 |
| WeatherView | struct | vue | G:2 N:0 L:0 | D | 03 |
| WheelView | struct | vue | G:2 N:0 L:0 | D | 03 |
| Wheels4 | struct | hôte | G:0 N:0 L:0 | H - | - |
| WindowNetDynamics | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| WindowNetSettings | record | hôte | G:0 N:0 L:0 | H - | - |
| WindscreenBladeFrame | record | donnée | G:0 N:1 L:0 | D | 04 |
| WindscreenBladeGeometry | record | donnée | G:1 N:0 L:0 | D | 04 |
| WindscreenBuffer | class | interface | G:0 N:1 L:0 | I IWindscreenBuffer | 05 |
| WindscreenDropPhysics | class | hôte | G:0 N:0 L:0 | H - | - |
| WindscreenDropSpecs | record | donnée | G:1 N:0 L:0 | D | 04 |
| WindscreenDropView | struct | donnée | G:0 N:1 L:0 | D | 04 |
| WindscreenDrops | class | présentation | G:1 N:0 L:0 | S IPresentationServices | 08 |
| WindscreenFilm | class | hôte | G:0 N:0 L:0 | H - | - |
| WindscreenFrame | record | donnée | G:0 N:1 L:0 | D | 04 |
| WindscreenGlass | record | donnée | G:1 N:0 L:0 | D | 04 |
| WindscreenWater | class | présentation | G:2 N:2 L:0 | S IPresentationServices | 08 |
| WindscreenWaterSpecs | record | donnée | G:1 N:0 L:0 | D | 04 |
| WiperBladeGeometry | record | donnée | G:1 N:1 L:0 | D | 04 |
| WiperBladeInfo | record | donnée | G:1 N:1 L:0 | D | 04 |
| WiperGeometry | record | donnée | G:3 N:2 L:0 | D | 04 |
| WiperRehearsal | class | présentation | G:3 N:0 L:0 | S IPresentationServices | 08 |
| WipersInfo | record | donnée | G:2 N:0 L:0 | D | 04 |
| WipersView | struct | vue | G:1 N:0 L:0 | D | 03 |

Familles : `vue`, `commande`, `réglage`, `option`, `profil`, `rejeu`, `session`, `contenu`, `présentation`, `autre`. Devenir : `D` donnée déplacée dans le contrat ; `I` interface du contrat (nom) ; `S` service de présentation derrière `IPresentationServices` ; `H` reste dans l'hôte (composition seulement, plus aucun client n'en a besoin). Prompt : 03 à 08 pour le contrat, 10 à 12 pour Godot, 14 pour l'adaptateur.

## Membres appelés sur l'hôte

Une ligne par membre de `GameHost`, `HostSettings` (statiques compris) et statique d'un type de `Host` appelé par Godot ou l'adaptateur : membre, appelants (fichier:ligne), fréquence (`image`, `chargement`, `une fois`), interface cible.

| Membre | Appelants | Fréquence | Interface cible |
|---|---|---|---|
| GameHost.Create / Compose / Dispose | RacingGameRoot.cs:110-142, WetTrackVerifier.cs:21, NativeHost.cs:45, Exports.cs:35,160 | une fois | IHostFactory.Open, IHostServices.CreateSession |
| GameHost.Tick | RacingGameRoot.cs:352, NativeHost.cs:148, Exports.cs:67 | image | IGameSession.Tick |
| GameHost.Buffers / Commands / Events / Info | RacingGameRoot.cs:217-365, ReplayController.cs:117-129, NativeHost.cs:102-143 | image | IGameSession.Buffers/Commands/Events/Info |
| GameHost.UpdateControls / FlushControls / SetFocused / NotifyKeyPress / NotifyPointer | ControlsHost.cs:36-91, NativeHost.cs:147-164 | image | IGameSession |
| GameHost.SimulatedControls | ControlsSimulation.cs:8 | une fois | IGameSession.SimulatedControls |
| GameHost.Settings / SetWeatherBase / SetRainOverride / Start | RacingGameRoot.cs:196-231, Exports.cs:234-248 | chargement | IHostSettings, IHostCommands |
| GameHost.PaintRubberFixture / PublishWaterFixture | RubberOverlayVerifier.cs:21, WetTrackVerifier.cs:60 | une fois | IGameSession (vérificateurs) |
| GameHost.CreateWiperRehearsal / SetTireGeometry / SetWiperGeometry | VehicleAssembler.cs:19-20, Exports.cs:441 | chargement | IPresentationServices / IHostCommands |
| GameHost.FfbTimestamp / FfbTimestampFrequency | Exports.Ffb.cs:19 | image | IHostServices |
| HostSettings.Vehicles / Stages / StageVisual / ReadDashboardLights / Default* / WeatherScales / Open | StageCatalog.cs:12-19, VehicleCatalog.cs:15, LegacySettingsImporter.cs:50-93 | chargement | IHostCatalog, IHostSettings |
| HostReplays.TryPrepare | ReplayLauncher.cs:36 | une fois | IHostReplays |
| HostPaths.* / HostUserData.Open / UserDataMigration.CopyMissing | GodotContentStore.cs:21, LegacySettingsImporter.cs:47-49, SessionSetup.cs:20 | une fois | IHostUserData |
| DirectoryHostContent (ctor) | GodotContentStore.cs:18, NativeHost.cs:61, Exports*.cs | une fois | IHostFactory (contenu) |

## Fuites de types hors de l'hôte

Types de Physics, Session, Frontend, Controls, ForceFeedback, Audio, AI atteignables depuis un champ, une propriété ou une signature d'un type en devenir `D` ou `I` (mesure par réflexion) : type, chemin, remède (`copier en donnée`, `déplacer`, `retirer de la signature`).

| Type atteint | Chemin depuis | Remède |
|---|---|---|
| Physics.Contracts (FrameView.cs `using`) | FrameView.cs, FrameViewBuilder (bâtisseur : reste hôte) | copier en donnée si un champ l'expose ; sinon retirer |
| ForceFeedbackStatus / ForceFeedbackRuntime | HostBuffers.DescribeFfbStatus | libellé calculé dans l'hôte (IHostBuffers.DescribeFfbStatus) |
| Physics.Dashboard.DashboardSignal | DashboardSignalIds.TryGetIndex, DashboardPageId, DashboardLayoutId | constantes copiées ; TryGetIndex derrière IPresentationServices |
| WiperSystem / WiperSpecs / TireVisualGeometry / EngineCoordinates | WiperRehearsal, HostTireGeometry, HostCoordinates | services de présentation |
| Autres fuites | mesurées à la compilation du contrat (aucune référence) : chaque erreur CS0246 est une fuite, remède au prompt qui déplace le type | |

## Conversions de représentation sans règle tolérées dans le contrat

| Type.Méthode | Raison |
|---|---|
| Utf8Text64.From / Text, Utf8Text128.From / Text | texte UTF-8 de taille fixe sans règle métier |
| Utf8Text.Write / Utf8Text.Read | assistants internes de Utf8Text64/128 (décision prompt 03) |
| Utf8Text16.From / Text, Utf8Text32Extensions.Text, DashboardView.IsAvailable / TryGet, OptionValue.Of | texte fixe, masque de disponibilité, fabriques de valeur (décision prompt 08) |
| FrameView : accesseurs d'`InlineArray` (indexeur, Span) | représentation |

## Lectures du launcher (comptage seulement)

Types de l'hôte lus par `RacingGame.Launcher` : DirectoryHostContent, HostEngine (3), HostPaths (2), HostUserData (2), OptionDescriptor, OptionKind, OptionValue (1 chacun). Le launcher reste sur `Host` (gelé).

## Risques et ordre

1. Classes de logique de présentation lues par Godot (dynamiques, Windscreen*, Dashboard*, SceneRules, WakeSelector, CameraAnchorRules) : interfaces `IPresentationServices` (prompt 08).
2. `HostSettings` statique (Vehicles, Stages, StageVisual) : `IHostCatalog`/`IHostSettings` (prompt 07).
3. `HostContent` abstraite implémentée par le client Godot : `IContentSource` (prompt 07).
4. `GameHost` utilisé directement par ~12 fichiers Godot : `IGameSession` (prompt 05).
5. Fuites Physics dans FrameView/DashboardSignalIds : constantes copiées.
Aucun type n'est connu pour changer de disposition (Q3 : aucun). Appels par élément : aucun identifié (vues par `ref`).
Décision : la mesure de fuites par réflexion est remplacée par l'erreur de compilation du contrat vide de références (même résultat, sans lancer de code).
