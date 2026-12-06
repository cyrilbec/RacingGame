# Contrat — interfaces du contrat (proposition de départ)

Lu par les prompts 05 à 14. Proposition tirée de l'API actuelle de `GameHost` ; le prompt 01 la confirme ou la corrige dans `contrat-inventaire.md` (colonne `Devenir`), qui prime. Un prompt peut ajouter une interface ou un membre, pas renommer. Espace de noms : `RacingGame.Host`.

## Création

```csharp
public interface IHostFactory { IHostServices Open(in HostLaunch launch); }
public readonly record struct HostLaunch(HostEngine Engine, string ContentRoot, string? UserDataDirectory,
    string? SessionPath, string? LinkName, HostAudio Audio /* + champs posés par RacingGameRoot ~84-110 */);
public interface IHostServices : IDisposable
{
    IGameSession CreateSession(in SessionStart start);   // véhicule, circuit, HostConditions, rejeu, options de la partie
    IHostSettings Settings { get; }  IHostCatalog Catalog { get; }  IHostReplays Replays { get; }
    IHostUserData UserData { get; }  IPresentationServices Presentation { get; }
}
```

`HostLaunch` et `SessionStart` sont des données sans logique ; l'hôte les traduit en `HostOptions` (qui reste dans l'hôte, avec ses fabriques de pilotes).

## Session (prompt 05, 06)

```csharp
public interface IGameSession : IDisposable
{
    void Tick(double realDeltaSeconds, ref FrameView view);  // inchangé : GameHost.Tick.cs ~70
    IHostBuffers Buffers { get; }  IHostEvents Events { get; }  IHostCommands Commands { get; }
    SessionInfo Info { get; }  string VehicleId { get; }  bool IsRunning { get; }  bool StoppedCleanly { get; }
    HostPauseState PauseState { get; }  float ResumeCountdown { get; }
    void SetFocused(bool focused);  void NotifyKeyPress(int physicalKeyCode, long timestamp);
    void NotifyPointer(HostPointerEvent kind, float x, float y);
    IHostSimulatedControls? SimulatedControls { get; }      // scripts de vérification
}
public interface IHostBuffers   // lecture seule ; remplace la classe HostBuffers
{
    ReadOnlySpan<SkidPointView> SkidPoints { get; }  ReadOnlySpan<byte> RubberTexture { get; }  ReadOnlySpan<byte> WaterTexture { get; }
    ReadOnlySpan<byte> GrassDamage { get; }  ReadOnlySpan<byte> SoilRuts { get; }  ReadOnlySpan<HostFfbPoint> FfbTelemetry { get; }
    string FfbStatus { get; }  string? GearDiagnostic { get; }  /* fenêtre pare-brise : IWindscreenBuffer, prompt 05 */
}
public interface IHostEvents { bool TryDequeueEvent(out HostEvent e); }
public interface IHostCommands   // mêmes méthodes que HostCommands : Send, Replay, SetFreeCamera, SetViewer, SetAnchors, SetBodyBounds, SetWindscreen, SetTimeScale, ...
```

## Réglages, catalogues, contenu (prompt 07)

- `IHostSettings` : instance de `HostSettings` (`UserSettingsView`, `SimulationSettingsView`, `WeatherSettingsView`, `RenderQuality`, `RenderEffects`, options `OptionDescriptor`, `OptionValue`, `OptionSetResult`) et les statiques actuelles (`DefaultSimulation`, `DefaultWeather`, `WeatherScales`, `ReadDashboardLights`).
- `IHostCatalog` : `Vehicles`, `Stages`, `StageVisual` (statiques de `HostSettings.Catalogs`).
- `IContentSource` : remplace la classe abstraite `HostContent` (lecture de fichiers de contenu) ; le client Godot l'implémente (`GodotContentStore`), l'hôte garde `DirectoryHostContent`.

## Rejeu, dossier utilisateur, présentation (prompt 08)

- `IHostReplays` : `TryPrepare` (de `HostReplays`), vérifications d'empreinte et verdict `HostReplayVerdict`.
- `IHostUserData` : chemins (`HostPaths`), verrou et migration (`HostUserData`, `UserDataMigration`).
- `IPresentationServices` : fabriques des classes de logique de présentation appelées par Godot : dynamiques (`KeychainPendulumDynamics`, `DriverBodyDynamics`, `WindowNetDynamics`), pare-brise (`WindscreenDrops`, `WindscreenGlass`, `WindscreenWater`), tableau de bord (`DashboardLightsEngine`, `DashboardRehearsal`), essuie-glaces (`WiperRehearsal`), règles (`CameraAnchorRules`, `SceneRules`, `WakeSelector`) ; une interface par objet créé (`IKeychainDynamics`, ...), pas par appel. Le prompt 01 tranche pour chacune : service, ou donnée publiée par la vue.

## Contrôles et profils (prompt 06, 08)

`IHostControls` : surface de `HostControls` appelée par `ControlsHost.cs` (souris, focus, périphériques simulés) ; profils, capture et calibration restent au launcher (hors périmètre) tant que le prompt 01 ne trouve pas d'appel depuis Godot.

## Décisions des prompts 05 à 07

- `IHostControls` : aucun appel de Godot ni de l'adaptateur sur `HostControls` (seul le launcher l'utilise) ; non créée. Les appels de `ControlsHost.cs` passent par `IGameSession` (`UpdateControls`, `FlushControls`, `AdjustCockpitNamed`, `AdjustSeatNamed`, `DuplicateActiveProfileNamed`).
- `PaintRubberFixture` : le profil latéral est le délégué nommé `RubberByLateralOffset` (vérification seule, appelé hors image) ; `GameHost` garde l'ancienne surcharge `Func` pour le harnais.
- `IWindscreenBuffer` : lecture seule de `WindscreenBuffer`. `DescribeFfbStatus` existe en instance sur `IHostBuffers` (le statique reste public jusqu'au prompt 10).
- `IContentSource` : seule interface implémentée par un client (`GodotContentStore`).
- Prompt 08 : `IHostReplays`, `IHostUserData` (chemins, migration, magasins, options du menu `IHostMenuOptions`) et `IPresentationServices` (une interface par objet : `IKeychainDynamics`, `IDriverBodyDynamics`, `IWindowNetDynamics`, `IWindscreenWater`/`IWindscreenDrops`, `IDashboardLights`, `IDashboardRehearsal`, `IWiperRehearsal`) ; `IHostFactory` expose `Replays`, `UserData`, `Presentation` avant `Open` (chemins nécessaires à la première composition), `IHostServices` aussi.
- Constantes de scène et de souffle : copiées dans `SceneConstants` et `HostBufferLimits` (scénario « constantes de scène »). Tirages par élément (`SceneRules.Unit`) et conversions de repère Godot : copiés dans le client (5 lignes d'entiers, repère déjà défini par `IsoAxesInGodot`), jamais par appel d'interface par élément.
- `DashboardLightsConfiguration`, `DashboardElementConfiguration` (records de données) dans le contrat ; leur validation reste dans l'hôte (`DashboardLightsValidation`), de même `KeychainPendulumSettings.Validate`.
- Rappels du client (touche, journal, géométrie d'essuie-glaces, œil capot) : délégués nommés dans `HostCallbacks`, passés à `CreateSession`.
- Prompts 10 à 13 : le client Godot ne référence que le contrat (csproj) ; `ClientHost`/`HostComposerLoader` ouvrent la fabrique par nom ; `RacingGame.Composition.dll` et la sortie de l'hôte sont copiés par la cible `CopyHostComposition` du csproj du client. Conversions de repère, hachage de dispersion : par `IPresentationServices` (un appel par cellule, sans allocation), pas de copie de formule. `SessionRequest` : `IHostUserData.LoadSessionRequest` et `IHostMenuOptions.SaveSessionRequest` rendent un `SessionStart`.
- Prompt 14 : `IHostDescriptions` (`Stage`, `Vehicle`, `FamilyName`, `SolverHash`) sur `IHostFactory` pour les exports sans partie ; `IPresentationServices.ToEngineDirection(engine, iso)` pour le bloc visuel natif. L'adaptateur reçoit sa fabrique par `NativeHostFactory.Install` (module initializer de `RacingGame.Composition.Native`) ; la vérification la remplace par `NativeHost.Injection` (fabrique `HostFactory { Configure }` décorée + horloge). La DLL publiée garde le nom `RacingGame.Host.Native.dll` (renommée par `publish-host.ps1`). Le décompte d'exports réel est 33, non 31.
