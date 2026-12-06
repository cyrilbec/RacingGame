using System.Numerics;
using RacingGame.AI;
using RacingGame.Audio;
using RacingGame.Controls;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

public enum HostLogLevel : byte { Info = 0, Warning = 1, Error = 2 }

/// <summary>Ce que le moteur fournit à une fabrique audio : profil de la voiture, banques Studio trouvées, canal d'avertissement.</summary>
public readonly record struct AudioBackendContext(AudioProfile Profile, StudioBankSource? Banks, Action<string> Warn);

/// <summary>Actions du moteur vers l'hôte (0 à 2, 5, 6, 9 à 13) ; 3, 4, 7 et 8 sortent par <see cref="HostEvents.TryDequeueEvent"/>.</summary>
public enum HostAction : int
{
    ResetAttempt = 0,
    NextCameraView = 1,
    ToggleFreeCamera = 2,
    ToggleTelemetryPanel = 3,
    ToggleFfbPanel = 4,
    ToggleSuspensionHub = 5,
    ToggleInputHud = 6,
    DashboardPageNext = 7,
    DashboardPagePrevious = 8,
    BeginEditing = 9,
    EndEditing = 10,
    ReplayTogglePause = 11,
    ReplaySpeedUp = 12,
    ReplaySpeedDown = 13,
}

/// <summary>Pose de la caméra réellement affichée par le moteur, en repère moteur : sert d'écouteur audio à l'image suivante.</summary>
public readonly record struct ViewerPose(Vector3 Position, Vector3 Forward, Vector3 Up);

/// <summary>Points d'ancrage des caméras dans le repère de la caisse (ISO, m) ; le moteur les lit sur le modèle visuel.</summary>
public readonly record struct CameraAnchors(Vector3 Hood, Vector3? Interior, Vector3 Rear)
{
    /// <summary>Valeurs de repli tant que le moteur n'a pas fourni celles du modèle : capot, pas d'habitacle, arrière.</summary>
    public static CameraAnchors Default { get; } = new(new Vector3(0.6f, 0f, 1.2f), null, new Vector3(-2.6f, 0f, 1.4f));
}

/// <summary>État du rejeu en cours (lecture, pause, fin, vitesse, avancement).</summary>
public readonly record struct ReplayStatus(bool UserPaused, bool Ended, double TimeScale, double SimulationSeconds,
    double DurationSeconds, int StepCount, long LatestTick, float StageProgress, bool AwaitingStart);

/// <summary>Backend audio composé par l'hôte.</summary>
public enum HostAudio { None = 0, Fmod = 1 }

/// <summary>Tout ce que <see cref="GameHost"/> reçoit du moteur ; aucun type du moteur, aucun chemin « res:// ».</summary>
public sealed record HostOptions
{
    /// <summary>Contenu, dossier utilisateur et moteur (repère des positions publiées).</summary>
    public required HostContent Content { get; init; }
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    public nint WindowHandle { get; init; }                         // 0 = pas de périphérique exclusif
    internal Func<IAudioBackend>? AudioBackendFactory { get; init; }  // null → NullAudioBackend
    public Func<nint, IReadOnlyList<IControlBackend>>? ControlBackendsFactory { get; init; } // reçoit WindowHandle
    internal IDriverCommandSource? DriverOverride { get; init; }      // IA, script ; null → périphériques
    /// <summary>Identifiants des véhicules adverses (31 au plus), dans l'ordre des indices de <c>FrameView.Opponents</c> ; vide = solo. Ignorés pendant un rejeu.</summary>
    public IReadOnlyList<string> Opponents { get; init; } = [];
    /// <summary>Pilote de l'adversaire d'indice donné ; null → adversaire immobile (frein serré).</summary>
    internal Func<int, IDriverCommandSource>? OpponentDriverFactory { get; init; }
    /// <summary>
    /// Capacité de conduite (mesurée sur le solveur, voir <see cref="DriverCapability"/>) d'un véhicule adverse, par identifiant : l'hôte en fait
    /// un <see cref="AiDriver"/> par adversaire. Sans elle (et sans <see cref="OpponentDriverFactory"/>), les adversaires restent immobiles.
    /// </summary>
    internal Func<string, VehicleSpecs, DriverCapability>? OpponentCapability { get; init; }
    public string? ReplayPath { get; init; }
    /// <summary>
    /// Rejeu à pas fixe (rendu hors ligne) : aucune boucle temps réel ; chaque <see cref="GameHost.Tick"/> avance la simulation de sa durée
    /// (fois la vitesse de lecture) dans le thread appelant. Seulement avec un rejeu, sinon <see cref="GameHost.Create"/> refuse.
    /// </summary>
    public bool OfflineStep { get; init; }
    /// <summary>Caméras de rejeu (TV, poursuite, embarquée) gérées par l'hôte ; sans effet avant le plan 68 prompt 08.</summary>
    public bool ReplayCameras { get; init; }
    public float? FuelLoadKg { get; init; }
    public float? DriverMassKg { get; init; }

    public float RubberLevel { get; init; }
    public HostConditions Conditions { get; init; } = HostConditions.Dry;
    internal Func<SimulationSetup, IVehicleSimulation>? SimulationFactory { get; init; }
    internal RealtimeLoopOptions? LoopOptions { get; init; }
    internal Func<AudioBackendContext, IAudioBackend>? AudioBackendContextFactory { get; init; }
    /// <summary>Backend audio composé par l'hôte : <see cref="HostAudio.None"/> = silence, <see cref="HostAudio.Fmod"/> = FMOD Core + Studio.</summary>
    public HostAudio Audio { get; init; } = HostAudio.None;
    public Func<WiperGeometry?>? WiperGeometryProvider { get; init; }
    /// <summary>Position de l'œil de la caméra capot en repère caisse ISO (marqueur <c>HoodCamera</c> ou position heuristique) ; nul si indisponible.</summary>
    public Func<System.Numerics.Vector3?>? HoodMountProvider { get; init; }
    public Action<HostLogLevel, string>? Log { get; init; }
    internal ControlsService? Controls { get; init; }
    /// <summary>Catalogue des traitements FFB, utilisé quand l'hôte crée lui-même le service ; null → catalogue par défaut.</summary>
    public RacingGame.ForceFeedback.ForceFeedbackProcessorCatalog? ForceFeedbackProcessors { get; init; }

    // La fabrique ControlsService en a besoin hors moteur.
    /// <summary>État d'une touche physique (code du moteur) ; null = le clavier ne remonte que des appuis (<see cref="GameHost.NotifyKeyPress"/>).</summary>
    public Func<int, bool>? IsKeyDown { get; init; }
    /// <summary>Le rejeu attend l'accord de l'utilisateur (verdict « avertissement ») : pause au premier pas publié.</summary>
    public bool ReplayStartsPaused { get; init; }
    /// <summary>Message du verdict de compatibilité du rejeu, affiché dans le bandeau de rejeu (le client le lit du fichier ; vide = aucun).</summary>
    public string ReplayVerdictMessage { get; init; } = "";

    /// <summary>L'hôte ajoute lui-même le backend de commandes simulé (aucun matériel) : fixtures base, rim, pedals, handbrake, shifter.</summary>
    public bool SimulatedControls { get; init; }

    /// <summary>Le jeu est seul écrivain des réglages de son moteur : <see cref="GameHost.Create"/> prend le verrou du dossier.</summary>
    public bool OwnsUserData { get; init; }

    /// <summary>Nom du tube du launcher ; nul = mode autonome.</summary>
    public string? LinkName { get; init; }
}
