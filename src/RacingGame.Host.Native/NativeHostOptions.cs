using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Réglages de <see cref="NativeHost"/>.</summary>
internal sealed record NativeHostOptions
{
    /// <summary>Dossier qui contient <c>vehicles/</c>, <c>stages/</c> et <c>surfaces/</c>.</summary>
    public required string ContentRoot { get; init; }
    public string? UserDataDirectory { get; init; }
    public string? VehicleId { get; init; }
    public string? StageId { get; init; }
    public string? ReplayPath { get; init; }
    public nint WindowHandle { get; init; }
    public HostEngine Engine { get; init; } = HostEngine.Unreal;
    public bool Audio { get; init; } = true;
    public bool Focused { get; init; } = true;
    public Func<int, bool>? IsKeyDown { get; init; }
    public Action<HostLogLevel, string>? Log { get; init; }
    /// <summary>Verrou du dossier pris par l'hôte, requête de session et lien du launcher (API 2).</summary>
    public bool OwnsUserData { get; init; }
    public string? SessionPath { get; init; }
    public string? LinkName { get; init; }
    /// <summary>Rejeu à pas fixe, sans boucle temps réel (API 12) ; refusé sans rejeu.</summary>
    public bool OfflineStep { get; init; }
    /// <summary>Caméras de rejeu gérées par l'hôte (API 14).</summary>
    public bool ReplayCameras { get; init; }
    /// <summary>Périphériques simulés des vérifications (rg_host_set_simulated_*).</summary>
    public bool SimulatedControls { get; init; }
}
