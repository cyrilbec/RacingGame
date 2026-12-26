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

/// <summary>Ce que le moteur fournit à une fabrique audio : profil de la voiture, canal d'avertissement.</summary>
public readonly record struct AudioBackendContext(AudioProfile Profile, Action<string> Warn);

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
    /// <summary>Tours de la course ; 0 = partie libre. Ignorés pendant un rejeu.</summary>
    public int RaceLaps { get; init; }
    /// <summary>Latence simulée du réseau de la course, en ms (0 à 300) ; 0 avec <see cref="NetLossPercent"/> à 0 : aucun réseau simulé.</summary>
    public int NetLatencyMs { get; init; }
    /// <summary>Pertes simulées des états, en pourcent (0 à 10).</summary>
    public int NetLossPercent { get; init; }
    /// <summary>Monde des IA dans un thread à part (mode réseau, latence d'au moins 2 lots) ; sans adversaire : sans effet.</summary>
    public bool AiPipeline { get; init; }
    /// <summary>Mode multijoueur ; ignoré pendant un rejeu. <see cref="MultiplayerMode.Join"/> ignore adversaires, tours, conditions réseau simulées et pipeline : tout vient du serveur.</summary>
    public MultiplayerMode Multiplayer { get; init; }
    /// <summary>Code de connexion <c>adresse:port:clé</c> de la partie à rejoindre (<see cref="MultiplayerMode.Join"/>).</summary>
    public string? JoinCode { get; init; }
    /// <summary>Port d'écoute de la partie hébergée (<see cref="MultiplayerMode.Host"/>) ; 0 : un port libre.</summary>
    public int HostPort { get; init; }
    /// <summary>Clé de partie hébergée en base32 (26 caractères) ; nulle : tirée au hasard.</summary>
    public string? HostKey { get; init; }
    /// <summary>Adresse d'écoute de la partie hébergée ; nulle : toutes les interfaces. Les essais la fixent à la boucle locale.</summary>
    internal string? HostBindAddress { get; init; }
    /// <summary>Fantôme du meilleur tour (contre-la-montre sans adversaire, hors rejeu).</summary>
    public bool Ghost { get; init; }
    /// <summary>Pilote de l'adversaire d'indice donné ; null → adversaire immobile (frein serré).</summary>
    internal Func<int, IDriverCommandSource>? OpponentDriverFactory { get; init; }
    /// <summary>
    /// Capacité de conduite (mesurée sur le solveur, voir <see cref="DriverCapability"/>) d'un véhicule adverse, par identifiant : l'hôte en fait
    /// un <see cref="AiDriver"/> par adversaire. Sans elle (et sans <see cref="OpponentDriverFactory"/>), les adversaires restent immobiles.
    /// </summary>
    internal Func<string, VehicleSpecs, DriverCapability>? OpponentCapability { get; init; }
    /// <summary>Niveau des IA adverses, de 0 à 100 (100 : la limite de la voiture sur ce circuit). Sans effet avec <see cref="OpponentCapability"/> ou <see cref="OpponentDriverFactory"/>.</summary>
    public int AiLevel { get; init; } = 80;
    /// <summary>Dossier de cache des lignes de repli des IA ; null : <c>AiLineSource.DefaultCacheDirectory</c>.</summary>
    public string? AiLineCacheDirectory { get; init; }
    public string? ReplayPath { get; init; }
    /// <summary>
    /// Rejeu à pas fixe (rendu hors ligne) : aucune boucle temps réel ; chaque <see cref="GameHost.Tick"/> avance la simulation de sa durée
    /// (fois la vitesse de lecture) dans le thread appelant. Seulement avec un rejeu, sinon <see cref="GameHost.Create"/> refuse.
    /// </summary>
    public bool OfflineStep { get; init; }
    /// <summary>Caméras de rejeu (TV, poursuite, embarquée) gérées par l'hôte ; sans effet avant le plan 68 prompt 08.</summary>
    public bool ReplayCameras { get; init; }
    /// <summary>Vérification : chronomètre chaque module du <c>Tick</c> (<c>GameHost.FeatureTicks</c>), sans allocation ; faux en jeu.</summary>
    internal bool MeasureFeatures { get; init; }
    public float? FuelLoadKg { get; init; }
    public float? DriverMassKg { get; init; }
    /// <summary>
    /// Réglage de garage du joueur, appliqué à la physique de sa voiture avant le calcul des spécifications (comme l'essence, la masse du
    /// pilote et le composé). Nul ou d'origine : le manifeste tel quel. Jamais appliqué aux adversaires ni en rejeu ; refusé en course en ligne.
    /// </summary>
    internal RacingGame.Physics.Setup.VehicleSetup? Setup { get; init; }
    /// <summary>Livrée du joueur (<c>visual.liveries</c> du manifeste) ; nulle ou inconnue : celle par défaut du véhicule.</summary>
    public string? LiveryId { get; init; }

    public float RubberLevel { get; init; }
    public HostConditions Conditions { get; init; } = HostConditions.Dry;
    /// <summary>Densité des oiseaux (plan 64) ; null : réglage utilisateur (<see cref="HostSettings.Wildlife"/>).</summary>
    public HostBirdDensity? Birds { get; init; }
    internal Func<SimulationSetup, IVehicleSimulation>? SimulationFactory { get; init; }
    internal RealtimeLoopOptions? LoopOptions { get; init; }
    internal Func<AudioBackendContext, IAudioBackend>? AudioBackendContextFactory { get; init; }
    /// <summary>Backend audio composé par l'hôte : <see cref="HostAudio.None"/> = silence, <see cref="HostAudio.Fmod"/> = FMOD Core.</summary>
    public HostAudio Audio { get; init; } = HostAudio.None;
    /// <summary>Traces de pneus : faux = aucun émetteur, <c>SkidPointCount</c> reste 0. Interne : non exposé au client.</summary>
    internal bool SkidMarks { get; init; } = true;
    /// <summary>
    /// Zones d'herbe (<c>StageInfo.GrassZones</c>) calculées en tâche de fond à la composition ; vrai pour une session ouverte par un client qui les lit
    /// (<see cref="HostOptionsMapping"/>), faux par défaut (vérifications : rien à afficher). Interne : non exposé au client.
    /// </summary>
    internal bool GrassZones { get; init; }
    public Func<WiperGeometry?>? WiperGeometryProvider { get; init; }
    /// <summary>Retouche des spécifications des essuie-glaces résolues par l'hôte (essais : ressort affaibli pour provoquer le soulèvement du balai) ; null = celles du manifeste.</summary>
    internal Func<WiperSpecs, WiperSpecs>? WiperSpecsOverride { get; init; }
    /// <summary>Essais : position imposée de l'œil de la caméra capot (repère caisse ISO) ; nul = celle déduite de la boîte de la caisse.</summary>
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

    /// <summary>Dossier des signalements (essais) ; null : « retours » sous les données utilisateur communes (<see cref="HostPaths.UserDataRoot"/>).</summary>
    internal string? ReportDirectory { get; init; }
    /// <summary>Micro des signalements (essais) ; null : celui de FMOD avec <see cref="HostAudio.Fmod"/>, sinon aucun.</summary>
    internal Func<IVoiceRecorder>? VoiceRecorderFactory { get; init; }
    /// <summary>Attente maximale de la capture du client avant d'écrire un signalement, en secondes.</summary>
    internal float ReportCaptureSeconds { get; init; } = 3f;

    /// <summary>Tube de l'atelier voiture (<c>tools/car_workshop</c>), auquel une partie en solo se relie s'il est ouvert ; nul : jamais. Posé pour une session ouverte par un client.</summary>
    internal string? WorkshopPipe { get; init; }

    /// <summary>Nom du tube du launcher ; nul = mode autonome.</summary>
    public string? LinkName { get; init; }
}
