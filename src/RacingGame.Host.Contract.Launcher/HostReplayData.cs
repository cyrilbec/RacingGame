using System.Numerics;

namespace RacingGame.Host;

/// <summary>Jumelle de <c>ReplayVerdictKind</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostReplayVerdict : byte { Exact, Avertissement, Refus }

/// <summary>
/// Replay lu et accepté : l'en-tête utile au client (véhicule, circuit, fréquence, taille) et le verdict de compatibilité.
/// Le fichier lui-même est rouvert par <see cref="HostOptions.ReplayPath"/>.
/// </summary>
public sealed record HostReplayPlayback(string FilePath, string VehicleId, string StageId, int PhysicsHz, int StepCount,
    double DurationSeconds, HostReplayVerdict Verdict, string VerdictMessage);
