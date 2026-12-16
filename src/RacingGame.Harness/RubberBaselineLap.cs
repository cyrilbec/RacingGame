using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Tour de référence de la carte de gomme, lu par l'outil <c>--build-rubber-map</c> et par ses contrôles.</summary>
public static class RubberBaselineLap
{
    /// <summary>
    /// The reference lap of the baseline: the regular driver on the road axis at pace .85. The axis of an imported circuit can
    /// pass close to a wall, and the driver tracks its line to within a few decimetres in a bend: the line is kept a car half
    /// width plus that tracking error away from the corridor limits.
    /// </summary>
    public static LapRun BaselineLap(StageSetup stage, in VehicleSpecs specs, TrackRubberState? rubber)
    {
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, 0, TrackLimitsExtensions.CarHalfWidthMeters(in specs) + TrackingAllowanceMeters);
        DriverCapability capability = AiCapabilities.CapabilityOf("rubber-baseline", in specs);
        AiDriver driver = new(in specs, line, capability, .85f);
        return LapSimulation.Run(stage, in specs, driver, corridor.IsLoop ? 1 : 0, rubber: rubber);
    }

    /// <summary>Room left beside the line for the tracking error of the driver in a bend (measured up to 1.6 m at pace .85).</summary>
    private const float TrackingAllowanceMeters = .8f;
}
