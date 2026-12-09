using System.Numerics;

namespace RacingGame.Frontend;

public enum ReplayPostKind { Tele = 0, Ground = 1 }

public readonly record struct ReplayPost(float StationMeters, Vector3 EyeIso, ReplayPostKind Kind);

/// <summary>Placement des postes de télévision le long d'une route. Squelette : aucun poste.</summary>
public static class ReplayPostPlanner
{
    public static ReplayPost[] Plan(ReplayTrack track, Func<Vector3, float?>? groundHeightIso = null) => [];
}

/// <summary>Visibilité de la voiture depuis un poste. Squelette : jamais visible, œil inchangé.</summary>
public static class ReplayVisibility
{
    public static bool TryLift(ref Vector3 eye, Vector3 car, Func<Vector3, float?> groundHeightIso) => false;
}
