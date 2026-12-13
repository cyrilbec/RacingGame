using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Prompt 10 : le solveur du mode nouveau calcule l'effort de pneu par <see cref="Simulation.TangentDynamics"/> et le couple colonne par
/// <see cref="Simulation.SteeringDynamics"/>. Mesures sur le solveur complet (Porsche, bloc d'essai du chargement) à 400, 1 000 et 2 000 Hz :
/// voiture arrêtée, virage à gauche puis à droite (miroir), sens du couple colonne comparé au mode historique, états de carcasse,
/// aucune allocation par pas échauffé. Les valeurs du bloc d'essai ne sont pas celles d'une calibration : les seuils sont des
/// invariants (signes, finitude, ordre de grandeur), pas des chiffres de réglage.
/// </summary>
internal static partial class PhysiqueModeleScenarios
{
    private sealed record TurnResult(double Speed, double LateralForce, double ColumnTorque, double CarcassY, double CarcassX, long Bytes);

    /// <summary>Départ arrêté, pleine charge en 1re puis 2e, braquage de .08 rad aux roues dès 3,5 s (<paramref name="side"/> = -1 : à droite).</summary>
    private static TurnResult Turn(VehicleSpecs specs, int hz, float side)
    {
        SolverFingerprintScenarios.Maneuver maneuver = new("t11", 8f, (t, ratio) => new DriverInputs
        {
            RequestedGear = t < 3f ? 1 : 2, Throttle = t < 3.5f ? 1f : .6f, SteeringWheelAngleRad = t < 3.5f ? 0f : side * .08f * ratio
        });
        (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, maneuver);
        float dt = 1f / hz;
        int steps = (int)(maneuver.Seconds * hz), warmUp = hz;
        long before = 0;
        double lateral = 0, torque = 0, ey = 0, ex = 0, count = 0, speed = 0;
        for (int i = 0; i < steps; i++)
        {
            if (i == warmUp) before = GC.GetAllocatedBytesForCurrentThread();
            DriverInputs inputs = maneuver.Inputs((float)i / hz, specs.SteeringRatio);
            solver.Step(dt, in inputs);
            if (i >= steps - hz)
            {
                PhysicsTelemetry t = solver.ReadTelemetry();
                lateral += t.FrontLeft.LateralForceNewtons + t.FrontRight.LateralForceNewtons + t.RearLeft.LateralForceNewtons + t.RearRight.LateralForceNewtons;
                torque += t.ForceFeedback?.SteeringWheelTorqueNm ?? double.NaN;
                speed += t.SpeedMps;
                if (solver.ModelState is { } model)
                {
                    ey += model.CarcassDeflectionMeters[1] + model.CarcassDeflectionMeters[3] + model.CarcassDeflectionMeters[5] + model.CarcassDeflectionMeters[7];
                    ex += model.CarcassDeflectionMeters[0] + model.CarcassDeflectionMeters[2] + model.CarcassDeflectionMeters[4] + model.CarcassDeflectionMeters[6];
                }
                count++;
            }
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        return new TurnResult(speed / count, lateral / count, torque / count, ey / count, ex / count, bytes);
    }

}
