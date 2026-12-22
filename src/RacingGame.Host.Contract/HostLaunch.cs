namespace RacingGame.Host;

/// <summary>
/// Ouverture de l'hôte (une fois par processus) : moteur, contenu, dossier utilisateur, audio, périphériques simulés, tube du launcher.
/// L'hôte la traduit en options internes (<c>HostOptionsMapping</c>).
/// </summary>
/// <param name="ContentRoot">Racine du contenu sur disque.</param>
/// <param name="UserDataDirectory">Dossier utilisateur ; nul = celui du moteur.</param>
/// <param name="WindowHandle">Fenêtre pour les périphériques exclusifs ; 0 = aucune.</param>
/// <param name="OwnsUserData">Le jeu est seul écrivain des réglages : l'hôte prend le verrou du dossier.</param>
public readonly record struct HostLaunch(HostEngine Engine, string ContentRoot, string? UserDataDirectory = null, nint WindowHandle = 0,
    HostAudio Audio = HostAudio.None, bool SimulatedControls = false, bool OwnsUserData = false, string? LinkName = null);

/// <summary>Mode multijoueur d'une partie : aucun (IA locales), héberger (serveur de la course dans ce processus, joueurs distants par UDP), rejoindre (serveur distant).</summary>
public enum MultiplayerMode : byte { None = 0, Host = 1, Join = 2 }

/// <summary>Une partie : véhicule, circuit, rejeu éventuel, charge, conditions, adversaires.</summary>
public readonly record struct SessionStart(string VehicleId, string StageId, string? ReplayPath = null, bool ReplayStartsPaused = false,
    string ReplayVerdictMessage = "", bool ReplayCameras = false, bool OfflineStep = false, float? FuelLoadKg = null, float? DriverMassKg = null,
    float RubberLevel = 0f, HostConditions? Conditions = null, IReadOnlyList<string>? Opponents = null, string? LiveryId = null,
    int RaceLaps = 0, bool Ghost = false, int NetLatencyMs = 0, int NetLossPercent = 0, bool AiPipeline = false,
    MultiplayerMode Multiplayer = MultiplayerMode.None, string? JoinCode = null, int HostPort = 0, string? HostKey = null, int AiLevel = 80);
