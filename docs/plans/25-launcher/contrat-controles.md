# Contrat — commandes dans l'hôte (`HostControls`) et lectures de présentation

Lu par les prompts 02, 10, 11, 12, 13, 19, 20, 21. Fichiers : `src/RacingGame.Host/Controls/*.cs` (nouveau dossier), `ControlsService.cs`, `ControlsService.Driving.cs`. Écran d'origine relevé le 2026-12-04 : `src/RacingGame.Client/ControlsUi/` (zones citées ci-dessous). Un prompt peut ajouter un membre, pas en renommer.

## Règles

- Aucun type de `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback` dans une signature publique de `Host`. L'exception « plan 23 » (`FrontiereSurfaceScenarios.cs` ~14, `Plan23 = [typeof(ControlsService)]`) est supprimée au prompt 21 ; `ControlsService`, `ControlsServiceOptions`, `HostOptions.Controls` et `GameHost.Controls` deviennent alors `internal`.
- `HostControls` sert le launcher, hors partie seulement. Il s'obtient par `HostUserData.Controls` (contrat-session.md) et partage son `ControlsService`. En partie, rien ne modifie liaisons, profils ni calibration.
- **Les valeurs sont des options** (groupes `controls`, `ffb`, `view`, `car` de contrat-options.md) : `HostControls` ne porte que périphériques, profils, liaisons, capture, calibration, assistant, test d'effet, aperçu.
- **Édition immédiate, sans brouillon** : chaque modification clone le profil actif, la valide par `ProfileValidation.Validate` (`src/RacingGame.Controls/ProfileValidation.cs` ~83-116), puis l'écrit par `ControlsService.Apply` (~280). Refus → rien n'est écrit, `Messages` porte les textes de validation.
- Identifiants en chaînes stables : action = nom de `ControlActionKind` ; profil = `ControlProfile.Id` (Guid, format « D ») ; périphérique = `<Backend>:<InstanceId>` de `DeviceIdentity` (`ControlDevices.cs` ~7-9).
- `IsReadOnly` (un jeu de ce moteur tourne) : toute écriture → `ReadOnly`. **Suspension** : dès que `UserDataLock.IsAnyHeld()` (un jeu de n'importe quel moteur tourne), `HostUserData.Update` relâche les périphériques DirectInput du launcher (`IsSuspended` vrai, `Devices` vide, capture annulée) et les rouvre quand plus aucun verrou n'est tenu : le volant n'est jamais ouvert par deux processus.
- Aucune allocation dans `Update` hors changement d'état (échantillons dans des tableaux préalloués).

## Surface (`namespace RacingGame.Host`)

```csharp
public sealed class HostControls
{   public long Revision { get; }                 // +1 à chaque changement (profil, liaison, périphériques, capture, suspension)
    public bool IsSuspended { get; }
    public IReadOnlyList<string> Messages { get; }                    // dernière validation refusée, vide sinon
    public void NotifyKeyPress(int code);                              // touches du launcher (codes HostKeys), pour la capture
    public void SetFocused(bool focused);                              // fenêtre du launcher active ou non
    // Périphériques (onglet « Périphériques », ControlsScreen.Devices.cs)
    public IReadOnlyList<HostDevice> Devices { get; }
    public HostDeviceSample GetSample(string deviceId);                // valeurs en direct
    public string? InputStatus { get; }                                // ControlsService ~107
    public IReadOnlyList<HostDeviceIssue> Issues { get; }              // périphérique d'un profil introuvable (~94-132)
    public void BeginIdentification(int issueIndex);                   // capture qui désigne le remplaçant (Capture.cs ~75)
    public HostControlsResult TransferDevice(int issueIndex, string deviceId);   // ReassociateDevice (~123)
    // Profils (ControlsScreen.cs ~326-347)
    public IReadOnlyList<HostProfileInfo> Profiles { get; }
    public string ActiveProfileId { get; }
    public HostControlsResult SelectProfile(string id);
    public HostControlsResult NewProfile(string name);                 // NewHardwareProfile ~416
    public HostControlsResult DuplicateProfile(string name);           // ~425 ; DuplicateActiveProfileNamed ~369
    public HostControlsResult RenameProfile(string name);              // 80 caractères au plus, unique sans casse
    public HostControlsResult RestoreProfile();                        // RestoreProfile ~444
    // Actions et liaisons (onglet « Affectations », ControlsScreen.Bindings.cs)
    public IReadOnlyList<HostActionInfo> Actions { get; }              // ordre et groupes de l'écran (~60)
    public HostActionBindings GetBindings(string actionId);
    public HostControlsResult ClearBinding(string actionId, HostBindingSlot slot);
    public HostControlsResult SetBindingBehavior(string actionId, HostBindingSlot slot, bool held);   // momentané ou cran maintenu
    public HostControlsResult SetAxisTuning(string actionId, float startDeadzone, float endDeadzone, bool inverted);   // UpdateAxis
    public HostControlsResult RestoreAction(string actionId);          // « Restaurer cette commande » (~205)
    // Capture, calibration, assistant (ControlsScreen.Capture.cs)
    public void BeginCapture(string actionId, HostBindingSlot slot);   // BeginBinding ~41
    public void BeginCalibration(string actionId);                     // Recalibrate ~53 : mesure seule
    public void StartWizard();                                         // StartWizard ~239 : ordre de Bindings.cs ~239-265
    public HostCaptureState Capture { get; }
    public void ChooseCandidate(int index, bool held);                 // ChooseCandidate ~275
    public void ConfirmMeasure();                                      // point de mesure suivant (Measure ~351)
    public HostControlsResult ResolveConflict(bool replace);           // conflit : remplacer l'autre liaison, ou abandonner
    public void CancelCapture();                                       // FinishCapture ~386
    // Retour de force (onglet « Retour de force », ControlsScreen.Feedback.cs)
    public string FeedbackStatus { get; }                              // ~106, GetFeedbackStatus (Driving ~25)
    public IReadOnlyList<HostFfbOutput> FeedbackOutputs { get; }       // sortie et actionneur (~41-156)
    public HostControlsResult SelectFeedbackOutput(string deviceId, int actuatorCode);
    public bool StartFeedbackTest(); public void StopFeedbackTest(); public bool IsFeedbackTestRunning { get; }   // ~374-375, ~108
    // Aperçu (onglet « Aperçu », ControlsScreen.Preview.cs)
    public HostDrivingPreview Preview { get; }
    public void ConfirmGearPosition(); }                               // ~377

public enum HostControlsResult : byte { Applied = 0, Rejected = 1, Conflict = 2, ReadOnly = 3 }
public enum HostBindingSlot : byte { Axis = 0, Primary = 1, Secondary = 2 }
public sealed record HostDevice(string Id, string Name, bool IsAvailable, bool HasForceFeedback,
    IReadOnlyList<HostInputInfo> Inputs);
public sealed record HostInputInfo(int Index, string Name, bool IsAxis);
public readonly record struct HostDeviceSample(ReadOnlyMemory<float> Values);   // indexé comme Inputs, normalisé 0 à 1, préalloué
public sealed record HostDeviceIssue(string ProfileDeviceName, string Message, IReadOnlyList<string> CandidateDeviceIds);
public sealed record HostProfileInfo(string Id, string Name);
public sealed record HostActionInfo(string Id, string Label, string Group, bool IsAxis, bool CanHold);
public sealed record HostBindingView(string DeviceId, string Label, bool Held);
public sealed record HostActionBindings(HostBindingView? Axis, HostBindingView? Primary, HostBindingView? Secondary,
    float StartDeadzone, float EndDeadzone, bool Inverted, bool IsSteering);
public enum HostCapturePhase : byte { Idle = 0, Baseline = 1, Listen = 2, Choose = 3, Measure = 4, Conflict = 5 }
public sealed record HostCaptureCandidate(string Label, float Level, bool CanHold);
public readonly record struct HostCaptureState(HostCapturePhase Phase, string? ActionId, string Prompt,
    IReadOnlyList<HostCaptureCandidate> Candidates, int MeasureStep, int MeasureSteps, string? ConflictActionId);
public sealed record HostFfbOutput(string DeviceId, int ActuatorCode, string Label, bool Selected);
public readonly record struct HostDrivingPreview(float Steering, float Throttle, float Brake, float Clutch, float Handbrake,
    int? HPatternPosition, int? RequestedGear, int? EngagedGear, string? GearDiagnostic, bool GearConfirmationRequired);
```

## Capture (prompt 11)

La machine d'états de `ControlsScreen.Capture.cs` passe dans `Host` (`Controls/CaptureSession.cs`, interne), sans type Godot, pilotée par `HostUserData.Update(deltaSeconds)` :

- `Baseline` : 0,55 s de repos (~112) ; `Listen` : `InputCapture.Observe` (`src/RacingGame.Controls/InputCapture.cs` ~51 : seuil 2 % de l'étendue ou 4 fois le bruit, touches tenues au départ exclues) ; Échap ignoré comme candidat (~224) ; un seul candidat → choisi d'office (~241), sinon `Choose` avec `Candidates`.
- `Choose` : `CanHold` vrai seulement pour un bouton hors clavier, en boîte en H, sur une action maintenable (~290).
- `Measure` : volant en 3 points (butée gauche, centre, butée droite), pédale en 2 (repos, maximum) ; médiane de 3 échantillons au moins ; `AxisCalibration.Validate` (~314-351). `Prompt` porte la consigne à afficher.
- Fin : candidat validé par `ProfileValidation.Validate`. Entrée déjà utilisée par une autre action → `Conflict` avec `ConflictActionId` ; `ResolveConflict(true)` efface l'autre liaison et écrit les deux changements d'un coup ; `false` abandonne. L'assistant remplace d'office.
- Annulation d'office : périphérique débranché (~149-158), focus perdu (`SetFocused(false)`), suspension. Échap (transmis par `NotifyKeyPress`) annule la capture ou quitte l'assistant.

## Périphériques simulés (prompts 10 et 21)

- `HostOptions.SimulatedControls` (`bool`) : l'hôte ajoute lui-même le `SimulatedControlBackend` aux fixtures de `Client/Controls/ControlsSimulation.cs` (~11-19 : base, rim, pedals, handbrake, shifter).
- `GameHost.SimulatedControls` (`HostSimulatedControls?`, API de vérification) : `SetConnected(string fixture, bool)`, `SetAxis(string fixture, int code, float value)`, `SetButton(string fixture, int code, bool down)`. `ControlsSimulation.cs` devient un relais sans type de `Controls` ; `--controls-simulator` reste lu par le client (`ControlsHost.cs` ~68-73).

## Lectures de présentation (prompt 13)

Ce que le client Godot lit aujourd'hui de `ControlsService` pour afficher passe par l'image :

| Lecture actuelle | Devient |
|---|---|
| `ActiveProfile.Transmission` (`RacingGameRoot.Presentation.cs`, libellé de transmission) | `FrameView` : champ `Transmission` (octet, valeurs de `TransmissionMode`) |
| `GearDiagnostic` (`ControlsService.Driving.cs` ~11) | `HostBuffers.GearDiagnostic` (`string?`, même référence tant que le texte ne change pas) |
| `FeedbackStatus` (~106), `SimulationHz`, `FeedbackHz`, `EffectiveFeedbackHz`, `LoopMetrics` (~121) | `HostBuffers.FfbStatus` (`string`) ; `FrameView` : bloc `Ffb` (`SimulationHz`, `FeedbackHz`, `EffectiveFeedbackHz`, et les valeurs de `LoopMetrics` qu'affiche `ForceFeedbackPanel` ~84-129, ~280) |
| `Feedback.History.CopyLatest` (`ForceFeedbackPanel` ~241, tampon de 1 200) | `HostBuffers.FfbTelemetry` (`ReadOnlySpan<HostFfbPoint>`, anneau de 1 200) et `FfbTelemetryCount` |
| `EngagedGear`, `IsGearConfirmationRequired`, `LookDirection` | `FrameView` s'ils n'y sont pas déjà (sinon lecture existante) |

- `HostFfbPoint` (struct, types simples, absent = `float.NaN`) : champs de `ForceFeedbackTelemetry` (`src/RacingGame.ForceFeedback/ForceFeedbackTelemetry.cs` ~3-14) : `Timestamp`, `Attempt`, `Tick` (`long`), `RawTorqueNm`, `FilteredTorqueNm`, `BeforeLimitNm`, `ProcessedTorqueNm`, `SentNormalized`, `GlobalGain`, `SampleAgeMs`, `MeasuredTorqueNm`, `SteeringSystemNm`, `LateralNm`, `VerticalNm`, `LongitudinalNm`, `WheelSpeedRadPerSecond` (`float`), `Saturated` (`bool`), `Status` (octet), `MissedSamples` (`long`).
- Rempli par l'hôte seulement quand le HUD de télémétrie est visible (`HostAction.ToggleTelemetryPanel`), toutes les 0,05 s comme aujourd'hui (~127-129).
- Le HUD de télémétrie FFB de Godot (graphes, statut, cadence, pics, saturation) reste un élément d'image ; sa partie réglages (gain, traitement, curseurs) disparaît au prompt 21.

## Scénarios (préfixe « contrôles : »)

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `profils` | 10 | dossier temporaire : `DuplicateProfile("Essai")` présent après réouverture ; nom déjà pris (sans casse) → `Rejected` et `Messages` non vide ; `SelectProfile` inconnu → `Rejected` ; lecture seule → `ReadOnly` |
| `capture` | 11 | `SimulatedControlBackend` : `BeginCapture("Throttle", Axis)`, 0,55 s de `Update`, axe bougé → `Measure` en 2 points → liaison relue après réouverture ; Échap jamais candidat ; périphérique débranché → `Idle` |
| `conflit` | 11 | bouton déjà lié à une autre action → `Conflict` sans écriture ; `ResolveConflict(true)` → l'autre action perd sa liaison, les deux changements écrits ; `false` → rien n'est écrit |
| `calibration` | 11 | volant en 3 points → `AxisCalibration` relue ; `SetAxisTuning` hors plage → `Rejected` |
| `équivalence écran` | 10 | pour une action de chaque groupe, le fichier `controls-profiles.json` écrit par `HostControls` est celui qu'écrit `ControlsService.Apply` avec le même profil |
| `suspension` | 10 | verrou d'un autre moteur tenu : après `Update`, `IsSuspended` vrai, `Devices` vide, capture annulée ; verrou rendu : périphériques revenus |
| `test d'effet` | 12 | sortie simulée : `StartFeedbackTest` vrai, `IsFeedbackTestRunning`, arrêt après 0,8 s ou `SetFocused(false)` ; `ffb.mode` désactivé → faux |
| `ffb par catalogue` | 12 | `Options.Set("ffb.gain", …)` écrit dans le profil actif ; après `SelectProfile`, `GetState("ffb.gain")` suit le profil et `Revision` a changé |
| `télémétrie FFB` | 13 | session headless, HUD de télémétrie actif : `FfbTelemetryCount` croît ; inactif : ne croît pas ; 0 octet par `Tick` |
| `présentation` | 13 | `FrameView.Transmission` = profil actif ; `HostBuffers.GearDiagnostic` = valeur de `ControlsService` |
