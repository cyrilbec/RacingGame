# Contrat — GameHost

Lu par les prompts 01 (complète la section « Inventaire »), 10, 11, 12. Fichiers : `src/RacingGame.Host/GameHost*.cs`, `HostOptions.cs`.

## Décisions figées

- Un `GameHost` par session de conduite (une voiture, une spéciale). Le changement de voiture ou de spéciale passe par `Dispose` puis un nouvel hôte.
- Threads : `GameHost` démarre et possède les threads existants (`RealtimePhysicsLoop`, FFB). `Tick` et `SendAction` sont appelés sur le thread du moteur (principal Godot) uniquement. Aucun verrou ajouté (règle « Threads » de `docs/ARCHITECTURE.md`).
- `Tick` : 0 octet alloué (vérifié par `GC.GetAllocatedBytesForCurrentThread` sur 1 000 appels après 10 appels de chauffe).
- Fréquences par défaut inchangées (physique 1 000 Hz, FFB 360 Hz).
- Ordre de composition identique à `RacingGameRoot._Ready` : l'empreinte du solveur et les rejeux ne changent pas.
- Dégâts (plan 14) : `Create` lit le mode dans `VehicleUserSettings.DamageMode` et le passe à `SessionCompositionRequest.Damage` ; un rejeu impose le mode de son en-tête, comme `SessionComposer` le fait déjà. Pas de champ `HostOptions` dédié.

## Signatures

```csharp
namespace RacingGame.Host;
public sealed record HostOptions
{
    public required IContentStore Content { get; init; }
    public required string UserDataDirectory { get; init; }        // chemin absolu (Godot : GlobalizePath("user://"))
    public required EngineCoordinates Coordinates { get; init; }
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    public nint WindowHandle { get; init; }                         // 0 = pas de périphérique exclusif
    public Func<IAudioBackend>? AudioBackendFactory { get; init; }  // null → NullAudioBackend
    public Func<nint, IReadOnlyList<IControlBackend>>? ControlBackendsFactory { get; init; } // reçoit WindowHandle
    public IDriverCommandSource? DriverOverride { get; init; }      // IA, script ; null → périphériques
    public string? ReplayPath { get; init; }
    public float? FuelLoadKg { get; init; }
    public float? DriverMassKg { get; init; }
    // Compléments relevés par le prompt 01 : ajouter ici, pas ailleurs.
}
public enum HostAction : int { ResetAttempt = 0, NextCameraView = 1, /* prompt 01 complète, valeurs explicites */ }
public sealed class GameHost : IDisposable
{
    public static GameHost Create(HostOptions options);  // charge catalogue, VehicleSpecs, StageSetup ; ne démarre rien
    public void Start();                                 // compose (SessionComposer), lance boucle, FFB, audio
    public void Tick(double realDeltaSeconds, ref FrameView view);
    public HostBuffers Buffers { get; }
    public void SendAction(HostAction action);
    public void Dispose();                               // ordre d'arrêt actuel de RacingGameRoot._ExitTree
    // Accès en lecture pour l'interface (menus, HUD) : prompt 01 liste ce qui est nécessaire.
}
```

## Inventaire (rempli par le prompt 01)

Pour chaque responsabilité de `RacingGameRoot`, `ControlsHost`, `PhysicsRunner` et `Client/Assembly/`, donner : membre (fichier ~ligne), destination (`Host`, `Frontend`, reste `Client`), raison en une ligne. Puis la liste exacte des compléments à `HostOptions`, `HostAction` et des accesseurs de `GameHost`, avec types.

- Écart : `ControlsHost` est un autoload (profils, DirectInput, FFB) qui survit aux scènes et sert les menus ; un `GameHost` par session ne peut le posséder. Proposition : `ControlsService` (Host) créé une fois, emprunté, libéré par `GameHost` seulement s'il l'a créé.
- Écart : les nœuds ont besoin de la sortie de composition (spawn, sag, eau, gomme) et `ResolveWiperSpecs()` vient du nœud voiture, avant le démarrage ; `Start` fait tout. Proposition : `Compose()` séparé et `WiperSpecsProvider`.
- Écart : `Func<IAudioBackend>` ne construit pas `FmodCoreAudioBackend` (profil, banques). Proposition : `AudioBackendContextFactory`.

R `RacingGameRoot.cs`, C `ControlsHost.cs` ; H Host, F Frontend, K Client.

| Membre (fichier ~ligne) | Dest. | Raison |
|---|---|---|
| `VehiclePackagePath`, `StagePackageId`, `SimulationFactory`, `DriverCommandSource`, `Replay`, `FuelLoadKg`, `DriverMassKg`, `RubberLevel`, `Conditions`, `ActiveConditions` | H | entrées de composition ; le rejeu impose ses conditions |
| `EnterWithPackages` (R78) | H+K | `Create` charge specs ; K charge visuels, change de scène |
| `_Ready`, `_ExitTree` (R107, R237) | H+K | voir séquences |
| `_UnhandledKeyInput`, `OpenControls` | K | Échap, Options |
| `_Process` (R271) | H+F+K | lecture, audio, rejeu : H ; météo, pluie : F ; nœuds : K |
| `PresentWeatherHud`, `PresentRain` | F+K | calculs F (prompt 08) ; nœuds K |
| `OnCockpitChanged`, `ApplyCameraSettings` | K | écrivent caméra, `VehicleView` |
| `LoadStage`, `LoadVehicle` | H+K | données H ; `VehicleView`, `Node3D` K |
| `SetRainForVerification`, `RainState`, `DescribeCockpit`, `AdjustCockpitNamed`, `AdjustSeatNamed`, `SetMirrorNamed` | K | API GDScript |
| `PhysicsRunner` : `RequestedAttempt`, `IsRunning`, `Loop`, `Configure`, `_Ready`, `QueueReset`, `TryReadLatest`, `_ExitTree`, `ReportFailure` | H | boucle, arrêt 2 s, échec vers `Log` ; le nœud disparaît |
| `StudioBankLocator.Load`, `ResolveBank` | H | via `IContentStore`, `Log` |
| `LoadedVehicle`, `VehicleAssembler.Load` | H+K | package, audio, specs : H ; `ConfigureVisual`, `SetModel`, `ConfigureDashboard`, `ConfigureDisplay` K |
| `WeatherLook` (tous membres) | F+K | lissage F ; `Environment`, shader K |
| `WorldEnvironmentBuilder.Add` | K | ciel, soleil |
| `Keys`, `Keyboard`, `_Input`, clavier de `RefreshSamples`, `Get` | K | API Godot ; `KeyboardElements`, `NotifyKeyPress` |
| `Cockpit`, `Library`, `ActiveProfile`, `Samples`, `Devices`, `ProfileNotice`, `SimulationRate`, `ForceFeedbackRate`, `FeedbackStatus`, `InputStatus`, `IsFeedbackTestRunning`, `IsFocused`, `IsGearConfirmationRequired`, `EngagedGear`, `RequestedGear`, `LoopMetrics`, `Feedback`, `IsEditing`, `GearDiagnostic`, `GetFeedbackStatus` | H | restent sur `ControlsService` ; `EngagedGear` : rapport publié si tentative affichée |
| `InputHudVisible`, `SuspensionHubVisible`, `LookDirection`, `InputHudUpdated` | H | champs de `FrameView`, plus d'événement |
| `DashboardPageRequested` | H | `HostAction` sortante |
| `SetSimulationRate`, `SetForceFeedbackRate` | H | `bool` au lieu d'`Error` ; JSON (prompt 06) |
| `_Ready` (C93) | H+K | magasin, `Cockpit`, rates, FFB : H ; fenêtre, focus, HWND, simulateur : K via `WindowHandle`, `SetFocused`, `ControlBackendsFactory` |
| `Attach`, `Detach`, `AddBackend` | H | `Start`, `Dispose` |
| `_Notification`, `_ExitTree`, `_Process` (C178-202) | K→H | relais `Flush`, `Dispose` ; l'autoload appelle `Update(delta)` avant `Tick` (ordre actuel) |
| `BeginEditing`, `EndEditing`, `Apply`, `SetGain`, `SetFeedbackSettings`, `DuplicateActiveProfileNamed`, `ReloadVehicleSettings`, `StartFeedbackTest`, `StopFeedbackTest`, `ConfirmGearPosition` | H | `ControlsService` ; `user://` → `UserDataDirectory` |
| `PublishDriving`, `PublishNeutral`, `ToggleSuspensionHub`, `RunSideAction` | H | capture, actions |

`_Ready` (H, K si indiqué) :
1. K : `LoadStage`, `LoadVehicle` ; échec : libérer, quitter.
2. Fréquence : en-tête du rejeu, sinon `SimulationRate`.
3. `SessionComposer.Compose` (rejeu, `DriverOverride`, `SimulationFactory`, `RubberLevel`, `Cockpit.Current.DamageMode`) ; échec : libérer, quitter.
4. Audio : FMOD sinon `NullAudioBackend`, `AudioRuntime`, `VehiclePresentationInterpolator`.
5. `ConfigureSkidMarks` ; `RealtimePhysicsLoop` créée.
6. K : environnement, décor, `RubberOverlay`, `WeatherLook.Bind`, pluie, traces, `VehicleView.Bind`.
7. `ConfigureWipers` (session, audio).
8. K : caméra, HUD, panneau FFB.
9. `Attach(..., forceFeedback: Replay is null)`, abonnements `Cockpit`.
10. `loop.Start()`, puis `ReplayController`.

`_ExitTree` (enfants Godot en ordre inverse, puis racine ; à confirmer) :
1. `loop.Stop(2 s)`, `TakeFailure`.
2. `AudioRuntime.Dispose()`, désabonnements.
3. `Detach` : `Feedback.Attach(null)`, `EndEditing`, `FlushGain`, `Cockpit.Flush`.
4. Fin d'application : `Feedback.Dispose()`, backends.

### Compléments

```csharp
// HostOptions : ajouts
public IReadOnlyList<InputElement> KeyboardElements { get; init; } = [];
public float RubberLevel { get; init; }
public ReplayConditions Conditions { get; init; } = ReplayConditions.Dry;
public Func<SimulationSetup, IVehicleSimulation>? SimulationFactory { get; init; }
public RealtimeLoopOptions? LoopOptions { get; init; }
public Func<AudioBackendContext, IAudioBackend>? AudioBackendContextFactory { get; init; }
public Func<WiperSpecs?>? WiperSpecsProvider { get; init; }
public Action<HostLogLevel, string>? Log { get; init; }
public ControlsService? Controls { get; init; }
public readonly record struct AudioBackendContext(AudioProfile Profile, StudioBankSource? Banks, Action<string> Warn);
```
`HostAction` : `ResetAttempt = 0, NextCameraView = 1, ToggleFreeCamera = 2, ToggleTelemetryPanel = 3, ToggleFfbPanel = 4, ToggleSuspensionHub = 5, ToggleInputHud = 6, DashboardPageNext = 7, DashboardPagePrevious = 8, BeginEditing = 9, EndEditing = 10, ReplayTogglePause = 11, ReplaySpeedUp = 12, ReplaySpeedDown = 13`. Sortantes (`TryDequeueAction`) : 3, 4, 7, 8. Cockpit, siège, FOV : `Cockpit`.

`GameHost` : `ControlsService Controls`, `void Compose()`, `bool TryDequeueAction(out HostAction)`, `void NotifyKeyPress(int physicalKeyCode, long timestamp)`, `void SetFocused(bool)`, `void SetViewerPose(in ViewerPose)` (caméra précédente : écouteur), `event Action<string>? Notice`, `long RequestedAttempt`, `bool IsRunning`, `string VehicleId`, `VehicleSpecs Specs`, `CockpitSpecs? CockpitSpecs`, `float DefaultFrontBrakePercent`, `float FuelDensityKgPerLiter`, `int ForwardGears`, `StageSetup Stage`, `VehicleSpawn Spawn`, `float StaticSagMeters`, `TrackWaterState? Water`, `TrackRubberState? Rubber`, `SkidMarkQueue? SkidMarks`, `ReplayStatus? Replay`.

## Réalisé (prompt 10)

- `HostOptions`, `HostAction`, `GameHost` (`Create`, `Compose`, `Start`, `Tick`, `Dispose`) et `ControlsService` (port de `ControlsHost`, sans Godot) dans `src/RacingGame.Host/`. Host référence `RacingGame.Controls.DirectInput` (retour de force) ; `StudioBankSource` est passé dans `RacingGame.Audio` (même forme) pour que Host ne dépende pas de FMOD.
- Compléments d'options : `DefaultKeyboard`, `IsKeyDown`, `EscapeKeyCode` (défaut Godot 4194305), `ReplayStartsPaused`. `IFileBackedContentStore` (chemin disque d'une banque lourde) en option de `IContentStore`.
- `ControlsService.Update(delta)` est appelé par l'appelant avant `Tick` (jamais par `Tick`, qui reste sans allocation). `InputHud`, `SuspensionHubVisible`, `LookDirection` se lisent sur `GameHost.Controls` : `FrameView` n'est pas modifiée.
- `Anchors` (capot, habitacle, arrière en ISO) et `SetFreeCameraInput`/`SetViewerPose` viennent du moteur ; `Camera` expose le `CameraRig`. `RubberBytes` = canaux RG puis débris ; `SkidPointView.RibbonId = 4 × numéro de bande + roue`.
- `Compose` pose `Cockpit.VehicleId` avant de lire `DamageMode` (l'ancien code le lisait avant de poser l'identifiant).

## Réalisé (prompt 11)

- `RacingGameRoot` crée le `GameHost` (`Create` dans `EnterWithPackages`/`_Ready`, `Compose` avant les nœuds, `Start` après), appelle `Tick` puis applique `FrameView` (caisse, roues, caméra) et `HostBuffers` (traces, gomme, eau) ; `_ExitTree` appelle `Dispose`. `PhysicsRunner`, `StudioBankLocator` client et `SimulationConfiguration` supprimés. `RacingGameRoot.cs` : 326 lignes (la présentation HUD, météo, pluie et API de vérification est dans `RacingGameRoot.Presentation.cs`).
- Accesseurs ajoutés à `GameHost` : `Presented` (`InterpolatedPresentation`, pour extensions visuelles, tableau de bord, pneus, HUD) et `Weather` (`WeatherInputs` lissés, pour ciel, soleil, brouillard). La vue n'est remplie que si une image est échantillonnée : le moteur remet `Version` à 0 avant `Tick` et ne présente que si elle est revenue à 1.
- Raccord temporaire (prompt 12) : l'autoload `ControlsHost` ne garde que fenêtre, focus, touches et `Update` ; il porte un `ControlsService` (`Service`) passé à `HostOptions.Controls`, et délègue à lui les membres encore lus par l'écran des commandes, le panneau FFB et les scripts GDScript. `ControlsHost.Driving.cs` supprimé.
- `ChaseCamera` pilote le `CameraRig` de l'hôte (`GameHost.Camera`), lit les entrées de la caméra libre et écrit `FrameView.Camera` ; têtes, rétroviseurs et ancrages sont posés avant `Tick` avec une image de retard. `ReplayController` ne garde que le bandeau et les touches (`HostAction`). `RubberOverlay` (`HostDriven`), `SkidMarkRenderer` (`Drain(ReadOnlySpan<SkidPointView>)`) et `WeatherLook` (`Present`) lisent l'hôte.
- Écarts : les bandes de gomme n'ont plus de cap ni d'indicateur de bordure par point (`SkidPointView` n'en porte pas) : cap = segment horizontal entre deux points, surélévation 1 cm partout ; l'intensité de pluie forcée par `SetRainForVerification` ne touche plus l'audio ; l'écouteur audio sans caméra active prend la pose de la caméra de l'hôte.
