using System.Globalization;
using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Fuel load, mass properties at the start, consumption and fuel starvation.</summary>
internal static class FuelScenarios
{
    private const float Dt = 1f / 400f;

    /// <summary>Default load = half tank; the specs follow the sum of the components.</summary>
    public static void DefaultLoad(IReadOnlyList<(string Name, VehicleConfiguration Configuration)> cars)
    {
        foreach ((string name, VehicleConfiguration configuration) in cars)
        {
            Require(MathF.Abs(configuration.DefaultFuelLoadKg - configuration.FuelCapacityKg / 2f) <= 0.01f,
                $"{name} : la charge par défaut doit être un demi-plein");
            VehicleSpecs implicitLoad = configuration.ToVehicleSpecs();
            VehicleSpecs explicitLoad = configuration.ToVehicleSpecs(configuration.DefaultFuelLoadKg);
            Require(Same(implicitLoad, explicitLoad, 1e-4f), $"{name} : ToVehicleSpecs() et ToVehicleSpecs(charge par défaut) diffèrent");
            float sum = configuration.MassComponents!.Sum(component => component.MassKg);
            Require(MathF.Abs(implicitLoad.MassKg - sum) <= 0.01f, $"{name} : la masse n'est pas la somme des composants");
            Require(implicitLoad.FuelLoadKg == configuration.DefaultFuelLoadKg && implicitLoad.FuelTank is not null,
                $"{name} : FuelLoadKg et FuelTank doivent être renseignés");
        }
    }

    /// <summary>The tank model must agree with the manifest combination, including the off-diagonal sign convention.</summary>
    public static void TankMatchesCombine(IReadOnlyList<(string Name, VehicleConfiguration Configuration)> cars)
    {
        foreach ((string name, VehicleConfiguration configuration) in cars)
        {
            VehicleSpecs specs = configuration.ToVehicleSpecs();
            var (mass, center, inertia, offDiagonal) = MassComponentConfiguration.Combine(configuration.MassComponents!);
            MassProperties at = specs.FuelTank!.Value.At(configuration.DefaultFuelLoadKg);
            Require(MathF.Abs(at.MassKg - mass) < 1e-4f && Vector3.Distance(at.CenterMeters, center) < 1e-4f &&
                Relative(at.InertiaKgM2, inertia) < 1e-3f && Relative(at.InertiaOffDiagonalKgM2, offDiagonal) < 1e-3f,
                $"{name} : FuelTankSpecs.At diffère de Combine (inertie {at.InertiaKgM2} contre {inertia}, hors diagonale {at.InertiaOffDiagonalKgM2} contre {offDiagonal})");
        }
    }

    public static void VariableLoad(IReadOnlyList<(string Name, VehicleConfiguration Configuration)> cars)
    {
        foreach ((string name, VehicleConfiguration configuration) in cars)
        {
            float capacity = configuration.FuelCapacityKg;
            float withDriver = configuration.MassComponents!
                .Where(c => !c.Name.Equals("fuel", StringComparison.OrdinalIgnoreCase)).Sum(c => c.MassKg);
            VehicleSpecs dry = configuration.ToVehicleSpecs(0f);
            VehicleSpecs full = configuration.ToVehicleSpecs(capacity);
            Require(MathF.Abs(dry.MassKg - withDriver) <= 0.01f && MathF.Abs(full.MassKg - withDriver - capacity) <= 0.01f &&
                dry.FuelLoadKg == 0f && full.FuelLoadKg == capacity,
                $"{name} : masse sèche et masse à plein incorrectes ({dry.MassKg:F2} / {full.MassKg:F2} kg)");
            VehicleSpecs both = configuration.ToVehicleSpecs(fuelLoadKg: 10f, driverMassKg: 100f);
            float emptyVehicle = withDriver - configuration.DefaultDriverMassKg;
            Require(MathF.Abs(both.MassKg - (emptyVehicle + 100f + 10f)) <= 0.01f,
                $"{name} : pilote et essence doivent se combiner ({both.MassKg:F2} kg)");
            FuelTankSpecs tank = dry.FuelTank!.Value;
            float expectedSign = MathF.Sign(tank.TankCenterMeters.X - tank.DryCenterMeters.X);
            float shift = full.CenterOfMassFromAxleMidpointMeters.X - dry.CenterOfMassFromAxleMidpointMeters.X;
            Require(expectedSign != 0f && MathF.Sign(shift) == expectedSign,
                $"{name} : le centre doit se déplacer vers le réservoir (ΔX {shift:F4} m)");
            foreach (float invalid in new[] { -1f, capacity + 1f, float.NaN })
            {
                bool rejected = false;
                try { configuration.ToVehicleSpecs(fuelLoadKg: invalid); }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                Require(rejected, $"{name} : une charge de {invalid} kg doit être refusée");
            }
        }
    }

    public static void Porsche(VehicleConfiguration porsche)
    {
        // Plan 31, prompt 19 : masses dérivées du manifeste (composants hors essence = voiture et pilote à vide), plus de littéral de réglage.
        // Le niveau de masse réel est une cible sourcée (E6, targets/*.json).
        Combination(porsche, "Porsche");
        VehicleSpecs dry = porsche.ToVehicleSpecs(0f), full = porsche.ToVehicleSpecs(porsche.FuelCapacityKg);
        Require(full.FrontWeightDistribution > dry.FrontWeightDistribution,
            "Porsche : le réservoir est à l'avant, la répartition avant doit augmenter avec la charge");
    }

    /// <summary>Mercedes-AMG GT3 : réservoir à l'arrière, demi-plein par défaut ; masses dérivées du manifeste (voir <see cref="Porsche"/>).</summary>
    public static void Amg(VehicleConfiguration amg)
    {
        Combination(amg, "AMG");
        VehicleSpecs dry = amg.ToVehicleSpecs(0f), full = amg.ToVehicleSpecs(amg.FuelCapacityKg);
        Require(full.FrontWeightDistribution < dry.FrontWeightDistribution,
            "AMG : le réservoir est à l'arrière, la répartition avant doit diminuer avec la charge");
    }

    /// <summary>Masse à vide = composants hors essence ; plein = vide + capacité ; défaut = vide + demi-capacité.</summary>
    private static void Combination(VehicleConfiguration car, string name)
    {
        float empty = car.MassComponents!.Where(c => !c.Name.Equals("fuel", StringComparison.OrdinalIgnoreCase)).Sum(c => c.MassKg);
        float dry = car.ToVehicleSpecs(0f).MassKg, full = car.ToVehicleSpecs(car.FuelCapacityKg).MassKg, half = car.ToVehicleSpecs().MassKg;
        Require(MathF.Abs(dry - empty) <= 0.01f && MathF.Abs(full - (empty + car.FuelCapacityKg)) <= 0.01f && MathF.Abs(half - (empty + car.FuelCapacityKg / 2f)) <= 0.01f,
            $"{name} : masses à vide, au demi-plein et à plein attendues {empty:F2} / {empty + car.FuelCapacityKg / 2f:F2} / {empty + car.FuelCapacityKg:F2} kg ({dry:F2} / {half:F2} / {full:F2})");
    }

    private static float ZeroToHundred(VehicleSpecs specs)
    {
        VehicleSimulator sim = Create(specs, 1);
        int gear = 1;
        float elapsed = 0f, shiftRemaining = 0f, cooldown = 0f;
        for (int i = 0; i < 400 * 20; i++)
        {
            shiftRemaining = MathF.Max(0f, shiftRemaining - Dt);
            cooldown = MathF.Max(0f, cooldown - Dt);
            if (cooldown <= 0f && gear < specs.ForwardGearRatios!.Length && sim.ReadTelemetry().EngineRpm >= 6350f)
            {
                gear++;
                shiftRemaining = 0.10f;
                cooldown = 0.34f;
            }
            sim.Step(Dt, new DriverInputs { RequestedGear = gear, Throttle = 1f, Clutch = shiftRemaining > 0f ? 1f : 0f });
            elapsed += Dt;
            if (sim.ReadSnapshot().LinearVelocityMps.Length() >= 100f / 3.6f) return elapsed;
        }
        throw new InvalidOperationException("100 km/h non atteints");
    }

    private static Vector3 AxleMidpoint(VehicleRenderSnapshot snapshot) =>
        snapshot.PositionMeters - Vector3.Transform(snapshot.CenterOfMassFromAxleMidpointMeters, snapshot.Orientation);

    private static float Compression(VehicleRenderSnapshot snapshot) =>
        snapshot.SuspensionCompressionFrontLeftMeters + snapshot.SuspensionCompressionFrontRightMeters -
        snapshot.SuspensionCompressionRearLeftMeters - snapshot.SuspensionCompressionRearRightMeters;

    private static float FrontShare(PhysicsTelemetry t)
    {
        float front = t.FrontLeft.NormalLoadNewtons + t.FrontRight.NormalLoadNewtons;
        return front / (front + t.RearLeft.NormalLoadNewtons + t.RearRight.NormalLoadNewtons);
    }

    private static float Burn(PhysicsTelemetry t, FuelSpecs fuel, VehicleSpecs specs, float throttle)
    {
        if (!t.Engine.Running || t.FuelLevelKg <= 0f) return 0f;
        float power = MathF.Max(0f, t.Engine.AppliedCombustionTorqueNm) * t.EngineRpm * MathF.PI / 30f;
        bool overrun = fuel.OverrunCut && throttle < 0.02f && t.EngineRpm > specs.EngineIdleRpm * 1.25f;
        return overrun ? 0f : MathF.Max(fuel.IdleFlowGramsPerSecond, fuel.SpecificConsumptionGPerKwh * power / 3.6e6f);
    }

    private static void SetSpeed(VehicleSimulator sim, float metersPerSecond) =>
        typeof(VehicleSimulator).GetField("_velocity", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(sim, new Vector3(metersPerSecond, 0f, 0f));

    private static bool Same(VehicleSpecs a, VehicleSpecs b, float tolerance) =>
        MathF.Abs(a.MassKg - b.MassKg) <= tolerance && MathF.Abs(a.FrontWeightDistribution - b.FrontWeightDistribution) <= tolerance &&
        MathF.Abs(a.CenterOfMassHeightMeters - b.CenterOfMassHeightMeters) <= tolerance &&
        Vector3.Distance(a.InertiaTensorKgM2, b.InertiaTensorKgM2) <= tolerance;

    private static float Relative(Vector3 actual, Vector3 expected) =>
        (actual - expected).Length() / MathF.Max(expected.Length(), 1e-3f);

    private static VehicleSimulator Create(VehicleSpecs specs, int gear)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity, gear));
        return sim;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
