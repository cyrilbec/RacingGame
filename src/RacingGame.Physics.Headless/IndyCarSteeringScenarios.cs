using System.Globalization;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Direction de l'IndyCar, sans assistance : la géométrie tient le rapport déclaré et le couple de colonne à 1 g reste dans la bande
/// de la référence rF2 (journal IR18 du 2026-12-15 à Long Beach : 12,6 à 13 N·m établis entre 1 et 1,75 g, rapport 15:1).
/// </summary>
internal static class IndyCarSteeringScenarios
{
    private const float MaxRatioError = .05f;
    private const float MinTorque1gNm = 9f;
    private const float MaxTorque1gNm = 17f;

    public static void Verify(VehicleConfiguration configuration)
    {
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        VehicleSimulator sim = CalibrationBenchSetup.NewSim(specs, null);
        for (int tick = 0; tick < CalibrationBenchSetup.Hz; tick++)
        {
            sim.SetDriverInputs(new DriverInputs { Brake = 1f });
            sim.Step(1f / CalibrationBenchSetup.Hz);
        }
        PhysicsTelemetry telemetry = sim.ReadTelemetry();
        float ratio = 2f / MathF.Abs(telemetry.FrontLeft.WheelToColumnRatio + telemetry.FrontRight.WheelToColumnRatio);
        float torque = LimitBenchScenarios.Measure(configuration).Car.Torque1gNm;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  rapport au point milieu {ratio:F2}:1 (manifeste {specs.SteeringRatio:F1}:1), couple de colonne à 1 g {torque:F1} N·m"));
        if (MathF.Abs(ratio / specs.SteeringRatio - 1f) > MaxRatioError || torque is < MinTorque1gNm or > MaxTorque1gNm)
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"rapport {ratio:F2}:1 pour {specs.SteeringRatio:F1}:1 déclaré, couple à 1 g {torque:F1} N·m (bande {MinTorque1gNm:F0} à {MaxTorque1gNm:F0})"));
    }
}
