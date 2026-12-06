namespace RacingGame.Host;

/// <summary>
/// Ouverture de l'hôte (une fois par processus) : moteur, contenu, dossier utilisateur, audio, périphériques simulés, tube du launcher.
/// L'hôte la traduit en options internes (<c>HostOptionsMapping</c>).
/// </summary>
/// <param name="ContentRoot">Racine du contenu sur disque ; ignorée si <see cref="Content"/> est fourni.</param>
/// <param name="UserDataDirectory">Dossier utilisateur ; nul = celui du moteur.</param>
/// <param name="WindowHandle">Fenêtre pour les périphériques exclusifs ; 0 = aucune.</param>
/// <param name="OwnsUserData">Le jeu est seul écrivain des réglages : l'hôte prend le verrou du dossier.</param>
/// <param name="Content">Source de contenu fournie par le client (Godot lit ses ressources) ; nulle = dossier <see cref="ContentRoot"/>.</param>
public readonly record struct HostLaunch(HostEngine Engine, string ContentRoot, string? UserDataDirectory = null, nint WindowHandle = 0,
    HostAudio Audio = HostAudio.None, bool SimulatedControls = false, bool OwnsUserData = false, string? LinkName = null,
    IContentSource? Content = null);

/// <summary>Une partie : véhicule, circuit, rejeu éventuel, charge, conditions, adversaires.</summary>
public readonly record struct SessionStart(string VehicleId, string StageId, string? ReplayPath = null, bool ReplayStartsPaused = false,
    string ReplayVerdictMessage = "", bool ReplayCameras = false, bool OfflineStep = false, float? FuelLoadKg = null, float? DriverMassKg = null,
    float RubberLevel = 0f, HostConditions? Conditions = null, IReadOnlyList<string>? Opponents = null);
