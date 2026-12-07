namespace RacingGame.Host;

// Contrat du launcher : le launcher est un client de l'hôte comme un autre, il ne voit que ces types (données et interfaces).

public enum HostControlsResult : byte { Applied = 0, Rejected = 1, Conflict = 2, ReadOnly = 3 }
public enum HostBindingSlot : byte { Axis = 0, Primary = 1, Secondary = 2 }
public sealed record HostDevice(string Id, string Name, bool IsAvailable, bool HasForceFeedback, IReadOnlyList<HostInputInfo> Inputs);
public sealed record HostInputInfo(int Index, string Name, bool IsAxis);
public readonly record struct HostDeviceSample(ReadOnlyMemory<float> Values);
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

/// <summary>Réglages de lancement d'un moteur (exécutable, arguments, dossier de contenu) ; enregistrés par le launcher.</summary>
public sealed record EngineLaunchSettings(HostEngine Engine, string ExecutablePath, string Arguments, string ContentDirectory);

public enum EngineSessionState : byte { Ready = 0, Running = 1, Paused = 2 }

/// <summary>Catalogue d'options lu par le launcher (pages Partie et Retour de force).</summary>
public interface IOptionCatalog
{
    IReadOnlyList<string> Groups { get; }
    string GroupLabel(string group);
    IReadOnlyList<OptionDescriptor> Descriptors { get; }
    OptionState GetState(string id);
    OptionSetResult Set(string id, OptionValue value);
    bool IsReadOnly { get; }
    long Revision { get; }
}

/// <summary>
/// Commandes côté hôte, hors partie : périphériques, profils, liaisons, capture, calibration, aperçu et test d'effet.
/// Édition immédiate ; refus : <see cref="HostControlsResult.Rejected"/>, rien n'est écrit.
/// </summary>
public interface IHostControls
{
    long Revision { get; }
    bool IsSuspended { get; }
    IReadOnlyList<string> Messages { get; }

    // Profils.
    IReadOnlyList<HostProfileInfo> Profiles { get; }
    string ActiveProfileId { get; }
    HostControlsResult SelectProfile(string id);
    HostControlsResult NewProfile(string name);
    HostControlsResult DuplicateProfile(string name);
    HostControlsResult RenameProfile(string name);
    HostControlsResult RestoreProfile();

    // Liaisons.
    IReadOnlyList<HostActionInfo> Actions { get; }
    HostActionBindings GetBindings(string actionId);
    HostControlsResult ClearBinding(string actionId, HostBindingSlot slot);
    HostControlsResult SetBindingBehavior(string actionId, HostBindingSlot slot, bool held);
    HostControlsResult SetAxisTuning(string actionId, float startDeadzone, float endDeadzone, bool inverted);
    HostControlsResult RestoreAction(string actionId);

    // Périphériques.
    IReadOnlyList<HostDevice> Devices { get; }
    string? InputStatus { get; }
    IReadOnlyList<HostDeviceIssue> Issues { get; }
    HostDeviceSample GetSample(string deviceId);
    HostControlsResult TransferDevice(int issueIndex, string deviceId);

    // Capture, calibration, assistant.
    HostCaptureState Capture { get; }
    void NotifyKeyPress(int code);
    void SetFocused(bool focused);
    void BeginCapture(string actionId, HostBindingSlot slot);
    void BeginCalibration(string actionId);
    void BeginIdentification(int issueIndex);
    void StartWizard();
    void CancelCapture();
    void ChooseCandidate(int index, bool held);
    void ConfirmMeasure();
    HostControlsResult ResolveConflict(bool replace);

    // Aperçu.
    HostDrivingPreview Preview { get; }
    void ConfirmGearPosition();

    // Retour de force.
    string FeedbackStatus { get; }
    IReadOnlyList<HostFfbOutput> FeedbackOutputs { get; }
    HostControlsResult SelectFeedbackOutput(string deviceId, int actuatorCode);
    bool StartFeedbackTest();
    void StopFeedbackTest();
    bool IsFeedbackTestRunning { get; }
}

/// <summary>Réglages d'un moteur ouverts par le launcher : options, commandes, verrou de lecture seule.</summary>
public interface ILauncherUserData : IDisposable
{
    IOptionCatalog Options { get; }
    IHostControls Controls { get; }
    /// <summary>Lecture seule quand un jeu de ce moteur tourne.</summary>
    bool IsReadOnly { get; }
    /// <summary>Une image d'interface : commandes, verrou du jeu.</summary>
    void Update(double deltaSeconds);
    void Reload();
    void Flush();
}

/// <summary>Partie lancée par le launcher : processus du moteur, lien, pause en jeu.</summary>
public interface ILauncherSession : IDisposable
{
    EngineSessionState State { get; }
    bool CanLaunch { get; }
    string? Error { get; }
    bool IsLinked { get; }
    /// <summary>Prêt : options du dossier utilisateur ; lié : options du jeu ; partie hors lien : lecture seule.</summary>
    IOptionCatalog Options { get; }
    /// <summary><c>session</c> ou <c>ffb</c> quand <see cref="State"/> vaut <see cref="EngineSessionState.Paused"/>.</summary>
    string? PausedPage { get; }
    /// <summary>Fenêtre du launcher, transmise au jeu pour qu'il la ramène devant.</summary>
    nint WindowHandle { get; set; }
    /// <summary>Rejeu choisi sur la page Partie (fichier <c>.rgreplay</c>) ; nul = partie normale. Refusé par <see cref="Launch"/> s'il est incompatible.</summary>
    string? ReplayPath { get; set; }
    bool Launch();
    void Update();
    void Resume();
    void Restart();
    void Quit();
    void NewSession();
}

/// <summary>Services du launcher sans partie : chemins, recherche des moteurs, ouverture d'un moteur et lancement.</summary>
public interface ILauncherServices
{
    /// <summary>Dossier racine des données utilisateur (un sous-dossier par moteur).</summary>
    string UserDataRoot();
    /// <summary>Dossier de contenu : <paramref name="explicitRoot"/>, sinon la variable d'environnement, sinon le contenu livré ou celui du dépôt ; null si introuvable ou si le dossier n'existe pas.</summary>
    string? ResolveContentRoot(string? explicitRoot);
    /// <summary>Texte des réglages propres au launcher (sous <see cref="UserDataRoot"/>) ; null s'ils n'ont jamais été écrits.</summary>
    /// <exception cref="IOException">Fichier illisible.</exception>
    string? ReadLauncherSettings();
    /// <exception cref="IOException">Écriture impossible.</exception>
    void WriteLauncherSettings(string text);
    /// <summary>Remonte jusqu'au dossier qui contient <c>RacingGame.sln</c> ; null hors dépôt.</summary>
    string? FindRepositoryRoot(string startDirectory);
    /// <summary>Éditeur Unreal installé ; null si absent.</summary>
    string? FindUnrealEditor();
    /// <summary>Réglages enregistrés ramenés au dépôt d'où le launcher tourne ; hors dépôt (<paramref name="repositoryRoot"/> null) : inchangés.</summary>
    EngineLaunchSettings Reconcile(EngineLaunchSettings stored, EngineLaunchSettings defaults, string? repositoryRoot);
    /// <summary>Ouvre le dossier utilisateur d'un moteur (crée le dossier, commandes, options).</summary>
    /// <exception cref="IOException">Dossier illisible.</exception>
    ILauncherUserData OpenUserData(HostEngine engine, string contentRoot, nint window, Func<int, bool>? isKeyDown);
    /// <summary>Prépare la partie d'un moteur pour <paramref name="data"/> (ouvert par <see cref="OpenUserData"/>).</summary>
    ILauncherSession CreateSession(ILauncherUserData data, EngineLaunchSettings settings);
}
