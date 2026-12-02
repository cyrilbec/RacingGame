using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>Levée par la session quand le solveur rend une valeur non finie ; arrête la boucle temps réel (contrat-defaut.md).</summary>
public sealed class SimulationFaultException(long tick, string field)
    : Exception($"Simulation arrêtée au pas {tick} : {field} non fini")
{
    /// <summary>Pas fautif.</summary>
    public long Tick { get; } = tick;

    /// <summary>Premier champ non fini.</summary>
    public string Field { get; } = field;
}

/// <summary>Contrôle de finitude d'un résultat du solveur. Lecture seule, 0 allocation.</summary>
internal static class SimulationHealth
{
    /// <summary>Nom du premier champ non fini, ou <c>null</c>.</summary>
    public static string? FirstNonFinite(in VehicleFrame frame) => FirstNonFinite(VehicleStepResult.From(in frame));

    /// <summary>Mêmes contrôles, dans le même ordre, sur le résultat léger d'un pas.</summary>
    public static string? FirstNonFinite(in VehicleStepResult result)
    {
        VehicleState state = result.State;
        if (!IsFinite(state.PositionMeters)) return nameof(VehicleState.PositionMeters);
        if (!IsFinite(state.Orientation)) return nameof(VehicleState.Orientation);
        if (!IsFinite(state.LinearVelocityMps)) return nameof(VehicleState.LinearVelocityMps);
        if (!IsFinite(state.AngularVelocityRadPerSec)) return nameof(VehicleState.AngularVelocityRadPerSec);
        if (!float.IsFinite(state.EngineRpm)) return nameof(VehicleState.EngineRpm);
        if (result.WheelSpeedsRadPerSec is { } wheels && !IsFinite(wheels))
            return nameof(VehiclePresentation.WheelSpeedsRadPerSec);
        return null;
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static bool IsFinite(Vector4 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);

    private static bool IsFinite(Quaternion q) => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W);
}
