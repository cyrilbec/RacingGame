using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>Plan 35, prompt 02: the light step (<see cref="IVehicleStepSource"/>) is bit-identical to Step.</summary>
internal static class PasLegerScenarios
{
    private const int FramePeriod = 50;

    public static void Verify(VehicleSpecs specs)
    {
        List<string> failures = [];
        foreach (int hz in SolverFingerprintScenarios.Rates)
            foreach (SolverFingerprintScenarios.Maneuver maneuver in SolverFingerprintScenarios.Maneuvers)
            {
                (VehicleSimulator stepper, _) = SolverFingerprintScenarios.Create(specs, maneuver);
                (VehicleSimulator light, _) = SolverFingerprintScenarios.Create(specs, maneuver);
                if (Hash(light.ReadFrame()) != Hash(stepper.ReadFrame()))
                    failures.Add($"{hz} Hz {maneuver.Name} : ReadFrame initial différent entre les deux solveurs");
                int steps = (int)(maneuver.Seconds * hz);
                float dt = 1f / hz;
                for (int i = 0; i < steps; i++)
                {
                    DriverInputs inputs = maneuver.Inputs((float)i / hz, specs.SteeringRatio);
                    VehicleFrame stepFrame = stepper.Step(dt, in inputs);
                    VehicleStepResult result = ((IVehicleStepSource)light).Advance(dt, in inputs);
                    if (Hash(VehicleStepResult.From(in stepFrame)) != Hash(in result))
                    {
                        failures.Add($"{hz} Hz {maneuver.Name} : résultat léger différent au pas {i}");
                        break;
                    }
                    if (i % FramePeriod == 0 && Hash(light.ReadFrame()) != Hash(in stepFrame))
                    {
                        failures.Add($"{hz} Hz {maneuver.Name} : ReadFrame différent de Step au pas {i}");
                        break;
                    }
                }
            }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" ; ", failures));
    }

    private static string Hash(in VehicleStepResult result)
    {
        using SolverFingerprintScenarios.BitHasher hasher = new();
        hasher.Step(in result);
        return hasher.Finish();
    }

    private static string Hash(in VehicleFrame frame)
    {
        using SolverFingerprintScenarios.BitHasher hasher = new();
        hasher.Frame(in frame);
        return hasher.Finish();
    }
}
