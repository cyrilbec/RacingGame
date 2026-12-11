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

    /// <summary>T11 : solveur du mode nouveau, voiture arrêtée puis virage à gauche et à droite aux trois fréquences.</summary>
    private static void T11Solveur(string porscheManifest)
    {
        List<string> failures = [];
        VehicleSpecs hist = SpecsOf(porscheManifest, false), modern = SpecsOf(porscheManifest, true);
        foreach (int hz in RatesHz)
        {
            // Arrêt : aucune entrée, 5 s à plat, pas de dérive ni de déflexion notable.
            SolverFingerprintScenarios.Maneuver idle = new("t11-arret", 5f, (_, _) => default);
            (VehicleSimulator parked, _) = SolverFingerprintScenarios.Create(modern, idle);
            DriverInputs none = default;
            for (int i = 0; i < 5 * hz; i++) parked.Step(1f / hz, in none);
            PhysicsTelemetry rest = parked.ReadTelemetry();
            double peak = parked.ModelState!.CarcassDeflectionMeters.Max(e => Math.Abs((double)e));
            if (!(rest.SpeedMps < .05)) failures.Add($"T11 {hz} Hz : arrêt, vitesse {rest.SpeedMps:G3} m/s au-delà de 0,05");
            if (!(peak < 2e-3)) failures.Add($"T11 {hz} Hz : arrêt, |e| maximal {peak * 1e3:G3} mm au-delà de 2 mm");
            if (rest.ForceFeedback is not { IsValid: true } || !float.IsFinite(rest.ForceFeedback.Value.SteeringWheelTorqueNm))
                failures.Add($"T11 {hz} Hz : arrêt, couple colonne non fini");

            TurnResult oldLeft = Turn(hist, hz, 1), left = Turn(modern, hz, 1), right = Turn(modern, hz, -1);
            Console.WriteLine($"~ T11 {hz} Hz : G v={left.Speed:F1} Fy={left.LateralForce:F0} (hist {oldLeft.LateralForce:F0}) T={left.ColumnTorque:F2} (hist {oldLeft.ColumnTorque:F2}) D v={right.Speed:F1} Fy={right.LateralForce:F0} T={right.ColumnTorque:F2} ey={left.CarcassY:G3} ex={left.CarcassX:G3} repos |e|max={peak*1e3:G3} mm");
            if (!(left.Speed > 10)) failures.Add($"T11 {hz} Hz : virage à gauche, vitesse {left.Speed:G3} m/s sous 10");
            if (!(left.LateralForce > 5000)) failures.Add($"T11 {hz} Hz : virage à gauche, effort latéral {left.LateralForce:G4} N sous 5 000");
            if (!(right.LateralForce < -5000)) failures.Add($"T11 {hz} Hz : virage à droite, effort latéral {right.LateralForce:G4} N au-dessus de -5 000");
            Near(failures, $"T11 {hz} Hz : miroir de l'effort latéral (N)", -right.LateralForce, left.LateralForce, .15);
            // F = +c e : le signe de la déflexion latérale est celui de l'effort ; le mode nouveau a bien des états de carcasse.
            if (!(left.CarcassY > 1e-4 && right.CarcassY < -1e-4)) failures.Add($"T11 {hz} Hz : déflexions latérales {left.CarcassY:G3} / {right.CarcassY:G3} m, signes attendus + / −");
            // Couple colonne : fini, de sens opposé au braquage (rappel), comme le mode historique, et de sens inversé au miroir.
            if (!double.IsFinite(left.ColumnTorque) || !double.IsFinite(right.ColumnTorque)) failures.Add($"T11 {hz} Hz : couple colonne non fini");
            if (Math.Sign(left.ColumnTorque) != Math.Sign(oldLeft.ColumnTorque) || left.ColumnTorque == 0)
                failures.Add($"T11 {hz} Hz : couple colonne {left.ColumnTorque:G4} N·m de signe différent du mode historique ({oldLeft.ColumnTorque:G4})");
            if (Math.Sign(left.ColumnTorque) == Math.Sign(right.ColumnTorque)) failures.Add($"T11 {hz} Hz : couple colonne de même signe aux deux sens de braquage");
            Near(failures, $"T11 {hz} Hz : miroir du couple colonne (N·m)", -right.ColumnTorque, left.ColumnTorque, .25);
            // Ordre de grandeur : même accélération latérale que l'historique à 40 % près (le bloc d'essai n'est pas calibré).
            Near(failures, $"T11 {hz} Hz : effort latéral contre l'historique (N)", left.LateralForce, oldLeft.LateralForce, .40);
            if (left.Bytes != 0 || right.Bytes != 0) failures.Add($"T11 {hz} Hz : {left.Bytes} / {right.Bytes} octets alloués après échauffement");
        }
        Verify("T11", failures);
    }
}
