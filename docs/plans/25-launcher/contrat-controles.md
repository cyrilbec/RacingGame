# Contrat — commandes et retour de force dans l'hôte (`HostControls`)

Lu par les prompts 02, 04, 10, 11, 17, 18, 20. Fichiers : `src/RacingGame.Host/Controls/*.cs` (nouveau dossier), `ControlsService.cs` (478 l.), `ControlsService.Driving.cs` (113 l.). Les `P` sont précisés par le relevé du prompt 02 (symbole, fichier, signature) ; un prompt peut ajouter un membre, pas en renommer.

## Règles

- Aucun type de `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback` dans une signature publique de `Host` : l'exception « plan 23 » (`FrontiereSurfaceScenarios.cs` ~14, `Plan23 = [typeof(ControlsService)]`) est supprimée au prompt 20 (quand le client Godot ne l'utilise plus) ; `ControlsService` et `ControlsServiceOptions` deviennent alors `internal`.
- Identifiants en chaînes stables : action = nom de `ControlActionKind` (`ControlCatalog.cs` ~8-12) ; périphérique = identifiant de `ControlDevice` (P) ; profil = nom du profil (P).
- Les réglages FFB sont des options du catalogue (groupe `ffb`, contrat-options.md) ; `HostControls` ne porte que ce qui n'est pas une valeur : périphériques, profils, liaisons, capture, calibration, test d'effet.
- Persistance : magasins existants (`ProfileStore`, `controls/controls-profiles.json`, `VehicleSettingsStore`) dans le dossier du moteur ; verrou partagé avec le catalogue (contrat-session.md).

## Surface (`namespace RacingGame.Host`)

```csharp
public sealed class HostControls : IDisposable
{   public static HostControls Open(HostContent content, nint window, bool owner);   // launcher : owner false ; fenêtre pour DirectInput et clavier
    public bool IsOwner { get; }
    public bool TryTakeOwnership(); public void ReleaseOwnership(); public void Reload(); public void Flush();
    public long Revision { get; }                        // +1 à chaque changement (profil, liaison, calibration, périphériques)
    public void Update();                                // thread de l'interface, à chaque image : échantillons, capture
    // Périphériques
    public IReadOnlyList<HostDevice> Devices { get; }
    public HostDeviceSample GetSample(string deviceId);
    public string InputStatus { get; }                   // ~107
    public string FeedbackStatus { get; }                // ~106
    // Profils
    public IReadOnlyList<string> Profiles { get; }
    public string ActiveProfile { get; }
    public HostControlsResult SelectProfile(string name);            // Apply ~280
    public HostControlsResult DuplicateActiveProfile(string name);   // DuplicateActiveProfileNamed ~369
    // Actions, liaisons, capture
    public IReadOnlyList<HostActionInfo> Actions { get; }
    public IReadOnlyList<HostBindingView> GetBindings(string actionId);
    public void BeginCapture(string actionId);           // BeginEditing ~254 + logique de ControlsScreen.Capture.cs
    public HostCaptureState Capture { get; }
    public HostControlsResult CommitCapture();           // conflit → Conflict, rien n'est écrit
    public void CancelCapture();                         // EndEditing ~266
    public HostControlsResult ClearBinding(string actionId, int index);
    // Calibration
    public HostAxisCalibration GetCalibration(string actionId);
    public HostControlsResult SetCalibration(string actionId, HostAxisCalibration value);
    // Test d'effet
    public bool StartFeedbackTest(); public void StopFeedbackTest(); public bool IsFeedbackTestRunning { get; }   // ~374-375, ~108
    public void Dispose(); }

public enum HostControlsResult : byte { Applied = 0, Rejected = 1, Conflict = 2, ReadOnly = 3 }
public sealed record HostDevice(string Id, string Name, bool HasForceFeedback, int AxisCount, int ButtonCount);   // P
public readonly record struct HostDeviceSample(ReadOnlyMemory<float> Axes, ulong Buttons);                     // P (axes normalisés, sans allocation par appel)
public sealed record HostActionInfo(string Id, string Label, string Group, bool IsAxis, bool Reserved);          // Reserved : Échap
public sealed record HostBindingView(int Index, string DeviceId, string Label);                                // P
public readonly record struct HostCaptureState(HostCaptureStatus Status, string? ActionId, string? Label, string? ConflictActionId);
public enum HostCaptureStatus : byte { Idle = 0, Waiting = 1, Captured = 2, Conflict = 3 }
public readonly record struct HostAxisCalibration(float Min, float Max, float Deadzone, bool Inverted);         // P (champs d'AxisCalibration)
```

Autres onglets de `ControlsScreen` (pneus de `verify_tires_ui`, modes de boîte, réglages cockpit) : membres `P` ajoutés à cette surface ou options du catalogue, selon le relevé (une valeur → option ; une liste ou une action → `HostControls`).

## Lectures de présentation (prompt 11)

Ce que le client Godot lit aujourd'hui de `ControlsService` pour afficher (`RacingGameRoot.Presentation.cs`, `ControlsHost.cs`, `ForceFeedbackPanel`, `ForceFeedbackGraph` : relevé P au prompt 02, par exemple `InputHud`, `GearDiagnostic`, `SuspensionHubVisible`, `EngagedGear`, `IsGearConfirmationRequired`, `LookDirection`) passe dans `FrameView` (procédure « Ajouter un champ à FrameView ») ou `HostBuffers` :

- `HostBuffers.FfbTelemetry` (`ReadOnlySpan<HostFfbPoint>`, anneau de 1 200 points, taille de `ForceFeedbackPanel._points` ~12) et `FfbTelemetryCount` ; `HostFfbPoint` = champs de `ForceFeedbackTelemetry` (P), types simples. Remplis par l'hôte quand le HUD de télémétrie est visible (`HostAction.ToggleTelemetryPanel`).
- `ConfirmGearPosition` (~377) et les bascules de HUD restent des actions (`HostCommands` / `SendAction`).

## Scénarios (préfixe « contrôles : »)

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `profils` | 10 | dossier temporaire : `DuplicateActiveProfile("Essai")` → présent après réouverture ; `SelectProfile` inconnu → `Rejected` ; non propriétaire → `ReadOnly` |
| `capture` | 10 | backend simulé (`SimulatedControlBackend`) : `BeginCapture("Throttle")`, axe bougé → `Captured` ; `CommitCapture` → liaison relue ; liaison déjà prise par `Brake` → `Conflict` sans écriture ; Échap jamais capturable |
| `calibration` | 10 | `SetCalibration` puis réouverture = même valeur ; bornes invalides (`Min ≥ Max`) → `Rejected` |
| `ffb par catalogue` | 11 | `Set("ffb.gain", …)` écrit dans le profil actif ; `GetState` relu après `SelectProfile` suit le profil |
| `équivalence écran` | 10 | pour chaque action modifiée par l'ancien écran (liste du relevé), le magasin écrit par `HostControls` est celui qu'écrivait `ControlsService` |
| `télémétrie FFB` | 11 | session headless avec le HUD de télémétrie actif : `FfbTelemetryCount` croît, 0 octet par `Tick` |
