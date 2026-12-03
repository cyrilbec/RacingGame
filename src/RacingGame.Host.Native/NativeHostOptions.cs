using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Réglages de <see cref="NativeHost"/> (contrat-composition-native.md).</summary>
internal sealed record NativeHostOptions
{
    /// <summary>Dossier qui contient <c>vehicles/</c>, <c>stages/</c> et <c>surfaces/</c>.</summary>
    public required string ContentRoot { get; init; }
    public string? UserDataDirectory { get; init; }
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    public string? ReplayPath { get; init; }
    public nint WindowHandle { get; init; }
    public HostEngine Engine { get; init; } = HostEngine.Unreal;
    public bool Audio { get; init; } = true;
    public bool Focused { get; init; } = true;
    public Func<int, bool>? IsKeyDown { get; init; }
    public Action<HostLogLevel, string>? Log { get; init; }
}
