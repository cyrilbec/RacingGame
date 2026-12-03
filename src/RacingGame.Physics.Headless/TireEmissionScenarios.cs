using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Emission model (smoke, steam, spray, dust, debris): rates per surface and slip, totals, no effect on the solver.</summary>
internal static class TireEmissionScenarios
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz, WaterDensity = 1000f, FlatDensity = 1150f;
    private static readonly FieldInfo WheelSpeed = typeof(VehicleSimulator).GetField("_wheelAngularSpeed", BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>Flat ground far below the car: no contact.</summary>
    private sealed class AirTrack : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { HeightMeters = -50f, Normal = Vector3.UnitZ, Surface = SurfaceType.TarmacDry };
            return true;
        }
    }

    private static TireEmissionRates Rates(VehicleSimulator sim, int wheel) => sim.TireEmission.Rates(wheel);

    /// <summary>Accelerates on dry tarmac to <paramref name="kph"/>, then rolls on <paramref name="surface"/> in neutral for a second.</summary>
    private static VehicleSimulator Cruise(VehicleSpecs specs, SurfaceType surface, float kph, float waterMeters = 0f)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, Hz);
        AbsModulatorScenarios.Drive(sim, specs, kph / 3.6f, Hz);
        if (surface != SurfaceType.TarmacDry || waterMeters > 0f) sim.SetTrackQuery(new FlatTrack(surface, waterDepthMeters: waterMeters));
        for (int i = 0; i < Hz; i++) { sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 }); sim.Step(Dt); }
        return sim;
    }

    private static readonly CockpitSelection NoAids = new() { AbsLevel = 0, TcLevel = 0 };

    /// <summary>Maximum rate of each wheel (and its first time above zero smoke) while a command runs.</summary>
    private sealed class Peaks
    {
        public readonly float[] Smoke = new float[4], Steam = new float[4], Spray = new float[4], Dust = new float[4], Debris = new float[4];
        public readonly float[] FirstSmokeSeconds = [-1f, -1f, -1f, -1f];
        public readonly double[] SumDust = new double[4], SumDebris = new double[4];
        public int Steps;

        public void Add(VehicleSimulator sim, float time)
        {
            for (int w = 0; w < 4; w++)
            {
                TireEmissionRates r = Rates(sim, w);
                Smoke[w] = MathF.Max(Smoke[w], r.RubberSmokeKgPerS);
                Steam[w] = MathF.Max(Steam[w], r.SteamKgPerS);
                Spray[w] = MathF.Max(Spray[w], r.WaterSprayKgPerS);
                Dust[w] = MathF.Max(Dust[w], r.SoilDustKgPerS);
                Debris[w] = MathF.Max(Debris[w], r.SoilDebrisKgPerS);
                SumDust[w] += r.SoilDustKgPerS;
                SumDebris[w] += r.SoilDebrisKgPerS;
                if (FirstSmokeSeconds[w] < 0f && r.RubberSmokeKgPerS > 0f) FirstSmokeSeconds[w] = time;
            }
            Steps++;
        }

        public float MaxAll(float[] values) => values.Max();
    }

    private static Peaks Run(VehicleSimulator sim, DriverInputs command, float seconds)
    {
        Peaks peaks = new();
        for (int i = 0; i < (int)(seconds * Hz); i++)
        {
            sim.SetDriverInputs(command);
            sim.Step(Dt);
            peaks.Add(sim, (i + 1) * Dt);
        }
        return peaks;
    }

    private const float WorkingTemperatureC = 100f;

    /// <summary>Sets every tyre to a working temperature (the model heats too slowly to reach it within a short test).</summary>
    private static void WarmTires(VehicleSimulator sim, VehicleSpecs specs, float celsius)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        ((TireSpatialState)typeof(VehicleSimulator).GetField("_tireSpatial", flags)!.GetValue(sim)!)
            .Reset(celsius, specs.GetTireModel(true), specs.GetTireModel(false));
        Array.Fill((float[])typeof(VehicleSimulator).GetField("_tireTempC", flags)!.GetValue(sim)!, celsius);
    }

    private static float Smoke(VehicleSimulator sim, int wheel) => (float)sim.TireEmission.Totals(wheel).RubberSmokeKg;

    private static float FlatMassKg(VehicleSimulator sim, VehicleSpecs specs, int wheel, bool front)
    {
        PhysicsTelemetry t = sim.ReadTelemetry();
        float depth = wheel switch { 0 => t.FrontLeft.FlatSpotDepthMeters, 1 => t.FrontRight.FlatSpotDepthMeters, 2 => t.RearLeft.FlatSpotDepthMeters, _ => t.RearRight.FlatSpotDepthMeters };
        return depth * 2f * specs.ContactPatchHalfLengthMeters * specs.GetTireModel(front).WidthMeters * FlatDensity;
    }

    /// <summary>Dry tarmac: no emission when rolling, smoke from the locked front wheels only, ABS braking nearly smokeless; telemetry and totals agree.</summary>
    public static void Tarmac(VehicleSpecs specs)
    {
        VehicleSimulator rolling = Cruise(specs, SurfaceType.TarmacDry, 100f);
        Peaks roll = Run(rolling, new DriverInputs { RequestedGear = 0 }, 1.5f);
        float rollMax = new[] { roll.Smoke.Max(), roll.Steam.Max(), roll.Spray.Max(), roll.Dust.Max(), roll.Debris.Max() }.Max();
        Console.WriteLine($"  roulage 100 km/h sec : débit max {rollMax:E1} kg/s");
        Require(rollMax < 1e-6f, $"roulage sec sans glissement : débits < 1e-6 kg/s (mesuré {rollMax:E2})");

        VehicleSimulator locked = Cruise(specs, SurfaceType.TarmacDry, 180f);
        locked.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = NoAids });
        Peaks lockPeaks = Run(locked, new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = NoAids }, 1.5f);
        float frontFirst = lockPeaks.FirstSmokeSeconds[0] < 0f ? lockPeaks.FirstSmokeSeconds[1] : lockPeaks.FirstSmokeSeconds[0];
        float rearSmoke = MathF.Max(Smoke(locked, 2), Smoke(locked, 3));
        PhysicsTelemetry telemetry = locked.ReadTelemetry();
        Console.WriteLine($"  blocage 180 km/h 1,5 s : fumée AV {lockPeaks.Smoke[0]:F4}/{lockPeaks.Smoke[1]:F4} kg/s (première à {frontFirst:F3} s), AR {lockPeaks.Smoke[2]:F4}/{lockPeaks.Smoke[3]:F4} kg/s ; " +
            $"masse AV {Smoke(locked, 0):F4}/{Smoke(locked, 1):F4} kg, plat {FlatMassKg(locked, specs, 0, true):F4}/{FlatMassKg(locked, specs, 1, true):F4} kg ; température éclair {Rates(locked, 0).FlashTemperatureC:F0} °C");
        Require(frontFirst is > 0f and < .2f, $"blocage : fumée avant avant 0,2 s (première à {frontFirst:F3} s)");
        Require(rearSmoke == 0f, $"blocage : fumée arrière nulle (cumul {rearSmoke:E2} kg)");
        for (int wheel = 0; wheel < 2; wheel++)
            Require(Smoke(locked, wheel) > 0f && Smoke(locked, wheel) <= FlatMassKg(locked, specs, wheel, true),
                $"blocage : masse de fumée {Smoke(locked, wheel):F4} kg au plus égale à la masse du plat {FlatMassKg(locked, specs, wheel, true):F4} kg (roue {wheel})");
        Require(telemetry.FrontLeft.Emission == Rates(locked, 0) && telemetry.RearRight.Emission == Rates(locked, 3),
            "la télémétrie de roue doit porter les débits du modèle");

        VehicleSimulator abs = Cruise(specs, SurfaceType.TarmacDry, 180f);
        Run(abs, new DriverInputs { RequestedGear = 0, Brake = 1f }, 1.5f);
        float absSmoke = Smoke(abs, 0) + Smoke(abs, 1), lockedSmoke = Smoke(locked, 0) + Smoke(locked, 1);
        Console.WriteLine($"  freinage ABS 180 km/h 1,5 s : fumée avant {absSmoke:E2} kg contre {lockedSmoke:F4} kg au blocage ({absSmoke / lockedSmoke * 100f:F2} %)");
        Require(absSmoke < .05f * lockedSmoke, $"freinage ABS : fumée < 5 % du blocage ({absSmoke:E2} / {lockedSmoke:E2} kg)");
    }

    /// <summary>Standing burnout: brake on the front axle only, full throttle in first gear.</summary>
    public static void Burnout(VehicleSpecs specs)
    {
        specs.FrontBrakeTorqueNm = 6000f;
        specs.RearBrakeTorqueNm = 1f;
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, Hz);
        WarmTires(sim, specs, WorkingTemperatureC);
        DriverInputs rev = new() { RequestedGear = 1, Throttle = 1f, Brake = 1f, Clutch = 1f, ManualClutch = true, Cockpit = NoAids };
        Run(sim, rev, 1.5f);
        DriverInputs command = rev with { Clutch = .05f };
        float[] rearAt = new float[5];
        float frontSmoke = 0f;
        for (int second = 0; second < 4; second++)
        {
            Peaks seconds = new();
            for (int i = 0; i < Hz; i++)
            {
                // The car is held in place: a real burnout creeps forward, which this test must not depend on.
                Vector3 v = (Vector3)ChassisContactScenarios.LinearVelocity.GetValue(sim)!;
                ChassisContactScenarios.LinearVelocity.SetValue(sim, new Vector3(0f, 0f, v.Z));
                sim.SetDriverInputs(command);
                sim.Step(Dt);
                seconds.Add(sim, (i + 1) * Dt);
            }
            frontSmoke = MathF.Max(frontSmoke, MathF.Max(seconds.Smoke[0], seconds.Smoke[1]));
            rearAt[second + 1] = Smoke(sim, 2) + Smoke(sim, 3);
        }
        Console.WriteLine($"  burnout 4 s : fumée arrière cumulée {rearAt[1]:F4} / {rearAt[2]:F4} / {rearAt[3]:F4} / {rearAt[4]:F4} kg ; avant max {frontSmoke:E1} kg/s ; " +
            $"température éclair arrière {Rates(sim, 2).FlashTemperatureC:F0} °C, débit {Rates(sim, 2).RubberSmokeKgPerS:F4} kg/s");
        Require(rearAt[4] - rearAt[3] > rearAt[2] - rearAt[1] && rearAt[4] - rearAt[3] > 0f,
            $"burnout : la fumée arrière augmente après l'échauffement ({rearAt[2] - rearAt[1]:E2} puis {rearAt[4] - rearAt[3]:E2} kg/s)");
        Require(frontSmoke == 0f, $"burnout : fumée avant nulle ({frontSmoke:E2} kg/s)");
    }

    /// <summary>Wet tarmac: a lock at speed makes neither smoke nor steam (the renewed water takes the heat), spray equal to rho_w h w V when rolling.</summary>
    public static void Wet(VehicleSpecs specs)
    {
        const float film = .001f;
        float depth = MathF.Max(film, specs.TarmacWetProfile.WaterDepthMeters);
        VehicleSimulator locked = Cruise(specs, SurfaceType.TarmacWet, 180f, film);
        Peaks peaks = Run(locked, new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = NoAids }, 1.5f);
        Console.WriteLine($"  blocage sur mouillé ({depth * 1e3f:F1} mm) : fumée max {peaks.Smoke.Max():E1} kg/s, vapeur max {peaks.Steam.Max() * 1e3f:F2} g/s, gerbe {peaks.Spray[0]:F1} kg/s");
        Require(peaks.Smoke.Max() == 0f, $"blocage sur mouillé : fumée nulle ({peaks.Smoke.Max():E2} kg/s)");
        Require(peaks.Steam.Max() < 1e-4f, $"blocage sur mouillé à 180 km/h : vapeur < 0,1 g/s, l'eau renouvelée absorbe la chaleur (mesuré {peaks.Steam.Max() * 1e3f:F2} g/s)");

        VehicleSimulator rolling = Cruise(specs, SurfaceType.TarmacWet, 100f, film);
        double worst = 0.0;
        for (int i = 0; i < Hz; i++)
        {
            rolling.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
            rolling.Step(Dt);
            float speed = rolling.ReadSnapshot().LinearVelocityMps.Length();
            for (int w = 0; w < 4; w++)
            {
                float expected = WaterDensity * depth * specs.GetTireModel(w < 2).WidthMeters * speed;
                worst = Math.Max(worst, Math.Abs(Rates(rolling, w).WaterSprayKgPerS / expected - 1f));
            }
        }
        Console.WriteLine($"  gerbe à 100 km/h : {Rates(rolling, 0).WaterSprayKgPerS:F2} kg/s, écart maximal à rho·h·w·V {worst * 100.0:F2} %");
        Require(worst < .05, $"gerbe à 100 km/h : rho·h·w·V à 5 % près (écart {worst * 100.0:F2} %)");
    }

    /// <summary>Wet wheelspin: the water flowing under a rolling tyre takes the slip power as sensible heat, so a spin at speed
    /// makes almost no steam; held in place, the film renews slowly and the burnout boils it.</summary>
    public static void WetSpin(VehicleSpecs specs)
    {
        const float film = .001f;
        VehicleSimulator rolling = Cruise(specs, SurfaceType.TarmacWet, 80f, film);
        float rearSlip = 0f;
        Peaks spin = new();
        for (int i = 0; i < (int)(1.5f * Hz); i++)
        {
            rolling.SetDriverInputs(new DriverInputs { RequestedGear = 2, Throttle = 1f, Cockpit = NoAids });
            rolling.Step(Dt);
            spin.Add(rolling, (i + 1) * Dt);
            rearSlip = MathF.Max(rearSlip, MathF.Abs(rolling.ReadTelemetry().RearLeft.LongitudinalSlipRatio));
        }
        float spinSteam = MathF.Max(spin.Steam[2], spin.Steam[3]);

        specs.FrontBrakeTorqueNm = 6000f;
        specs.RearBrakeTorqueNm = 1f;
        VehicleSimulator held = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacWet, Hz);
        held.SetTrackQuery(new FlatTrack(SurfaceType.TarmacWet, waterDepthMeters: film));
        DriverInputs rev = new() { RequestedGear = 1, Throttle = 1f, Brake = 1f, Clutch = 1f, ManualClutch = true, Cockpit = NoAids };
        Run(held, rev, 1.5f);
        Peaks burn = new();
        for (int i = 0; i < 2 * Hz; i++)
        {
            Vector3 v = (Vector3)ChassisContactScenarios.LinearVelocity.GetValue(held)!;
            ChassisContactScenarios.LinearVelocity.SetValue(held, new Vector3(0f, 0f, v.Z));
            held.SetDriverInputs(rev with { Clutch = .05f });
            held.Step(Dt);
            burn.Add(held, (i + 1) * Dt);
        }
        float burnSteam = MathF.Max(burn.Steam[2], burn.Steam[3]);
        Console.WriteLine($"  patinage mouillé 80 km/h (glissement AR max {rearSlip:F2}) : vapeur AR {spinSteam * 1e3f:F2} g/s, fumée {spin.Smoke.Max():E1} kg/s ; " +
            $"burnout mouillé à l'arrêt : vapeur AR {burnSteam * 1e3f:F2} g/s");
        Require(rearSlip > .2f, $"patinage mouillé : glissement arrière > 0,2 (mesuré {rearSlip:F2})");
        Require(spinSteam < 1e-4f, $"patinage mouillé en roulant : vapeur < 0,1 g/s (mesuré {spinSteam * 1e3f:F2} g/s)");
        Require(burnSteam > 1e-3f, $"burnout mouillé à l'arrêt : vapeur > 1 g/s (mesuré {burnSteam * 1e3f:F2} g/s)");
    }

    /// <summary>Loose soils: gravel throws debris and dust when rolling and more when spinning; water kills the dust of dirt.</summary>
    public static void Soils(VehicleSpecs specs)
    {
        float Mean(double[] sum, Peaks p) => (float)((sum[0] + sum[1] + sum[2] + sum[3]) / (4.0 * p.Steps));
        VehicleSimulator gravel = Cruise(specs, SurfaceType.Gravel, 80f);
        Peaks rollingPeaks = Run(gravel, new DriverInputs { RequestedGear = 0 }, 1f);
        float debris = Mean(rollingPeaks.SumDebris, rollingPeaks), dust = Mean(rollingPeaks.SumDust, rollingPeaks);
        VehicleSimulator spinning = Cruise(specs, SurfaceType.Gravel, 80f);
        Peaks spinPeaks = Run(spinning, new DriverInputs { RequestedGear = 3, Throttle = 1f, Cockpit = NoAids }, 1f);
        float spinDebris = Mean(spinPeaks.SumDebris, spinPeaks);
        Console.WriteLine($"  gravier 80 km/h : projections {debris * 1e3f:F1} g/s, poussière {dust * 1e3f:F2} g/s ; plein gaz : projections {spinDebris * 1e3f:F1} g/s");
        Require(debris > 0f && dust > 0f, $"gravier : projections {debris:E2} et poussière {dust:E2} kg/s > 0 sans patinage");
        Require(spinDebris >= 2f * debris, $"gravier : patinage, projections au moins doublées ({spinDebris:E2} contre {debris:E2} kg/s)");

        VehicleSimulator dry = Cruise(specs, SurfaceType.Dirt, 80f);
        Peaks dryPeaks = Run(dry, new DriverInputs { RequestedGear = 0 }, .5f);
        VehicleSimulator wet = Cruise(specs, SurfaceType.Dirt, 80f, .001f);
        Peaks wetPeaks = Run(wet, new DriverInputs { RequestedGear = 0 }, .5f);
        float dryDust = Mean(dryPeaks.SumDust, dryPeaks), wetDust = Mean(wetPeaks.SumDust, wetPeaks);
        Console.WriteLine($"  terre 80 km/h : poussière {dryDust * 1e3f:F2} g/s à sec, {wetDust * 1e3f:F3} g/s avec 1 mm d'eau");
        Require(dryDust > 0f && wetDust < .1f * dryDust, $"terre mouillée : poussière < 10 % du sec ({wetDust:E2} contre {dryDust:E2} kg/s)");
    }

    /// <summary>Airborne wheels emit nothing and freeze the totals; Reset clears them; identical commands give identical totals; no allocation.</summary>
    public static void State(VehicleSpecs specs)
    {
        VehicleSimulator Burn()
        {
            VehicleSimulator sim = Cruise(specs, SurfaceType.TarmacDry, 120f);
            Run(sim, new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = NoAids }, .5f);
            return sim;
        }
        VehicleSimulator a = Burn(), b = Burn();
        bool identical = true;
        for (int w = 0; w < 4; w++) identical &= a.TireEmission.Totals(w) == b.TireEmission.Totals(w);
        Require(identical && a.TireEmission.Totals(0).RubberSmokeKg > 0.0, "deux mêmes flux de commandes : cumuls identiques au bit près");

        TireEmissionTotals before = a.TireEmission.Totals(0);
        a.SetTrackQuery(new AirTrack());
        Peaks air = Run(a, new DriverInputs { RequestedGear = 0 }, .3f);
        float anyRate = new[] { air.Smoke.Max(), air.Steam.Max(), air.Spray.Max(), air.Dust.Max(), air.Debris.Max() }.Max();
        Require(a.ReadTelemetry().FrontLeft is { HasContact: false } && anyRate == 0f && a.TireEmission.Totals(0) == before,
            $"roue en l'air : débits nuls ({anyRate:E2}) et cumuls figés");

        b.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        for (int w = 0; w < 4; w++)
            Require(b.TireEmission.Totals(w) == default && b.TireEmission.Rates(w) == default, $"Reset : cumuls et débits à zéro (roue {w})");

        VehicleSimulator probe = Cruise(specs, SurfaceType.TarmacDry, 120f);
        DriverInputs brake = new() { RequestedGear = 0, Brake = 1f, Cockpit = NoAids };
        for (int i = 0; i < 200; i++) { probe.SetDriverInputs(brake); probe.Step(Dt); }
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 400; i++) { probe.SetDriverInputs(brake); probe.Step(Dt); }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Console.WriteLine($"  allocation sur 400 pas en freinage bloqué : {allocated} octets");
        Require(allocated == 0, $"0 octet par pas ({allocated} octets sur 400 pas)");
    }

    /// <summary>Published counters: monotone during a lock, equal to the sum of rate x dt, zero after Reset; pure rolling ejects upward only.</summary>
    public static void Publication(VehicleSpecs specs)
    {
        VehicleSimulator sim = Cruise(specs, SurfaceType.TarmacDry, 180f);
        DriverInputs lockCommand = new() { RequestedGear = 0, Brake = 1f, Cockpit = NoAids };
        double[] sum = new double[4];
        double[] previous = new double[4];
        bool monotone = true;
        for (int i = 0; i < Hz; i++)
        {
            sim.SetDriverInputs(lockCommand);
            sim.Step(Dt);
            TireEmissionSet set = sim.ReadSnapshot().TireEmissions;
            for (int w = 0; w < 4; w++)
            {
                sum[w] += Rates(sim, w).RubberSmokeKgPerS * (double)Dt;
                double published = Wheel(set, w).RubberSmokeKg;
                monotone &= published >= previous[w];
                previous[w] = published;
            }
        }
        VehicleRenderSnapshot snapshot = sim.ReadSnapshot();
        double worst = 0.0;
        for (int w = 0; w < 4; w++)
            if (sum[w] > 0.0) worst = Math.Max(worst, Math.Abs(Wheel(snapshot.TireEmissions, w).RubberSmokeKg / sum[w] - 1.0));
        Console.WriteLine($"  blocage 1 s : fumée publiée AV {previous[0]:F5}/{previous[1]:F5} kg, écart au cumul des débits {worst:E1}");
        Require(snapshot.HasTireEmissions && previous[0] > 0.0, "les émissions doivent être publiées et non nulles après un blocage");
        Require(monotone, "les compteurs publiés ne doivent jamais décroître pendant un essai");
        Require(worst < 1e-6, $"compteurs publiés égaux à Σ débit · dt à 1e-6 près (écart {worst:E2})");
        Require(Wheel(snapshot.TireEmissions, 0).HasContact && Wheel(snapshot.TireEmissions, 0).Surface == SurfaceType.TarmacDry,
            "contact et surface dominante publiés");
        VehicleFrame frame = VehicleFrame.FromSnapshot(in snapshot);
        Require(frame.Presentation.TireEmissions == snapshot.TireEmissions, "VehicleFrame doit porter les émissions du cliché");

        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        TireEmissionSet reset = sim.ReadSnapshot().TireEmissions;
        bool zero = true;
        for (int w = 0; w < 4; w++)
        {
            TireEmission e = Wheel(reset, w);
            zero &= e.RubberSmokeKg == 0.0 && e.SteamKg == 0.0 && e.WaterSprayKg == 0.0 && e.SoilDustKg == 0.0 && e.SoilDebrisKg == 0.0;
        }
        Require(zero, "après Reset, compteurs publiés à zéro");

        VehicleSimulator rolling = Cruise(specs, SurfaceType.TarmacDry, 100f);
        double worstLift = 0.0, worstHorizontal = 0.0;
        for (int i = 0; i < Hz / 2; i++)
        {
            rolling.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
            rolling.Step(Dt);
            float speed = rolling.ReadSnapshot().LinearVelocityMps.Length();
            for (int w = 0; w < 4; w++)
            {
                Vector3 v = Wheel(rolling.ReadSnapshot().TireEmissions, w).EjectionVelocityMps;
                worstLift = Math.Max(worstLift, Math.Abs(v.Z / (TireEmissionModel.DefaultLiftRatio * speed) - 1f));
                worstHorizontal = Math.Max(worstHorizontal, new Vector2(v.X, v.Y).Length());
            }
        }
        Console.WriteLine($"  roulage 100 km/h : écart de la composante verticale à λ·|ωR| {worstLift * 100.0:F2} %, composante horizontale max {worstHorizontal:F3} m/s");
        Require(worstLift < .01, $"vitesse d'éjection verticale λ·|ωR| à 1 % près (écart {worstLift * 100.0:F2} %)");
        Require(worstHorizontal < .1, $"vitesse d'éjection horizontale < 0,1 m/s (mesuré {worstHorizontal:F3})");
    }

    private static TireEmission Wheel(in TireEmissionSet set, int wheel) =>
        wheel switch { 0 => set.FrontLeft, 1 => set.FrontRight, 2 => set.RearLeft, _ => set.RearRight };

    /// <summary>Cost of the model: four wheel steps per solver step against the measured solver step at 4 000 Hz.</summary>
    public static void Cost(VehicleSpecs specs)
    {
        const int hz = 4000;
        double StepMicroseconds()
        {
            VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
            AbsModulatorScenarios.Drive(sim, specs, 180f / 3.6f, hz);
            int steps = 10 * hz;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < steps; i++)
            {
                bool brake = i / (2 * hz) % 2 == 0;
                sim.SetDriverInputs(new DriverInputs { RequestedGear = 4, Brake = brake ? 1f : 0f, Throttle = brake ? 0f : 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } });
                sim.Step(1f / hz);
            }
            return System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000.0 / steps;
        }
        VehicleSimulator.TireSurface[] patch = new VehicleSimulator.TireSurface[7];
        patch[0] = new() { Weight = .6f };
        patch[3] = new() { Weight = .4f, WaterDepth = .0005f };
        TireEmissionModel model = new();
        double ModelMicroseconds()
        {
            const int calls = 200_000;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < calls; i++)
            {
                model.Step(i & 3, new TireEmissionInput
                {
                    Dt = 1f / hz, SlipPowerW = 20_000f + (i & 7) * 1000f, LongitudinalSpeedMps = 50f, LateralSpeedMps = 1f, TreadSpeedMps = 30f,
                    SlipVelocityMps = -20f, TreadTemperatureC = 90f, AmbientC = 20f, PatchLengthMeters = .2f, PatchWidthMeters = .3f,
                    Forward = Vector3.UnitX, Left = Vector3.UnitY, Up = Vector3.UnitZ, WetTarmacDepthMeters = .002f, Patch = patch
                });
            }
            return System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000.0 / calls;
        }
        StepMicroseconds();
        double step = double.MaxValue, perWheel = double.MaxValue;
        for (int i = 0; i < 4; i++) { step = Math.Min(step, StepMicroseconds()); perWheel = Math.Min(perWheel, ModelMicroseconds()); }
        double share = 4.0 * perWheel / step;
        Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"  coût à 4 000 Hz : {perWheel:F3} µs par roue, {step:F2} µs par pas de solveur ({share * 100.0:F2} %)"));
        Require(share < .03, $"le modèle d'émission doit coûter moins de 3 % du pas ({share * 100.0:F2} %)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
