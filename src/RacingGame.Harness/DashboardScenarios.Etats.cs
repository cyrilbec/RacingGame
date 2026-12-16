using RacingGame.Physics;
using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Track;
using RacingGame.Session;
using LedState = RacingGame.Host.Presentation.LedState;

namespace RacingGame.Harness;

public static partial class DashboardScenarios
{
    /// <summary>Le signal rainLight suit la commande du feu de pluie, allumé comme éteint.</summary>
    public static void RainLightSignal(VehicleSpecs specs)
    {
        VehicleSimulator sim = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        DriverInputs on = new() { RequestedGear = 1, RainLight = true };
        sim.Step(Dt, in on);
        Require(sim.ReadSnapshot().Dashboard.TryGet(DashboardSignal.RainLight, out float lit) && lit > 0.5f,
            "Le signal rainLight doit être actif quand le feu de pluie est allumé.");
        DriverInputs off = on with { RainLight = false };
        sim.Step(Dt, in off);
        Require(sim.ReadSnapshot().Dashboard.TryGet(DashboardSignal.RainLight, out float dark) && dark < 0.5f,
            "Le signal rainLight doit être éteint quand le feu de pluie est éteint.");
    }

    /// <summary>Seuils de l'état de piste du HUD (Sec w &lt; 0,1 ; Humide w &lt; 0,6 ; Mouillé h &lt; 1 mm ; Détrempé) et tendance sur 2 min.</summary>
    public static void RainHudThresholds()
    {
        const float h0 = 0.00015f;
        RacingGame.Physics.Weather.TrackWaterLevel Level(float h) => RacingGame.Physics.Weather.RainHudStatus.Classify(h, h0);
        Require(Level(0f) == RacingGame.Physics.Weather.TrackWaterLevel.Dry, "0 mm doit être Sec.");
        Require(Level(0.00001f) == RacingGame.Physics.Weather.TrackWaterLevel.Dry, "0,01 mm (w < 0,1) doit être Sec.");
        Require(Level(0.00005f) == RacingGame.Physics.Weather.TrackWaterLevel.Damp, "0,05 mm doit être Humide.");
        Require(Level(0.0003f) == RacingGame.Physics.Weather.TrackWaterLevel.Wet, "0,3 mm (w = 0,86) doit être Mouillé.");
        Require(Level(0.0005f) == RacingGame.Physics.Weather.TrackWaterLevel.Wet, "0,5 mm doit être Mouillé.");
        Require(Level(0.002f) == RacingGame.Physics.Weather.TrackWaterLevel.Soaked, "2 mm doit être Détrempé.");
        Require(Level(float.NaN) == RacingGame.Physics.Weather.TrackWaterLevel.Dry, "Une profondeur non finie doit être Sec.");
        Require(RacingGame.Physics.Weather.RainHudStatus.DepthFromR8(255) is > 0.00499f and < 0.00501f
            && RacingGame.Physics.Weather.RainHudStatus.DepthFromR8(0) == 0f, "R8 : 255 = 5 mm, 0 = sec.");
        var timeline = new RacingGame.Physics.Weather.WeatherTimeline(new RacingGame.Physics.Weather.WeatherKey[] { new(0, 0f, 0f, 15f), new(600, 100f, 1f, 15f) });
        
        Require(RacingGame.Physics.Weather.RainHudStatus.Trend(timeline, 120) == RacingGame.Physics.Weather.RainTrend.Rising, "Intensité croissante : ↗.");
        Require(RacingGame.Physics.Weather.RainHudStatus.Trend(timeline, 900) == RacingGame.Physics.Weather.RainTrend.Steady, "Après la dernière clé : →.");
    }

    public static void PitLimiter(VehicleSpecs specs)
    {
        float limit = specs.PitLimiter!.SpeedLimitKph / 3.6f;
        VehicleSimulator free = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator limited = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        DriverInputs open = new() { RequestedGear = 1, Throttle = 1f };
        DriverInputs held = open with { PitLimiter = true };
        float minLate = float.MaxValue, maxLate = 0f, maxSpeed = 0f;
        for (int i = 0; i < 400 * 18; i++)
        {
            free.Step(Dt, in open);
            limited.Step(Dt, in held);
            float speed = limited.ReadTelemetry().SpeedMps;
            maxSpeed = MathF.Max(maxSpeed, speed);
            if (i > 400 * 10) { minLate = MathF.Min(minLate, speed); maxLate = MathF.Max(maxLate, speed); }
        }
        float freeSpeed = free.ReadTelemetry().SpeedMps;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  limiteur de stand : consigne {limit * 3.6f:F0} km/h, pic {maxSpeed * 3.6f:F1}, stabilisé {minLate * 3.6f:F1}–{maxLate * 3.6f:F1} km/h ; libre {freeSpeed * 3.6f:F0} km/h"));
        Require(freeSpeed > limit + 5f, "Sans limiteur, la voiture doit dépasser nettement la consigne (essai probant).");
        Require(maxSpeed < limit, $"À pleine charge la vitesse doit rester sous la consigne ({maxSpeed * 3.6f:F1} km/h).");
        Require(minLate > limit - 1.2f && maxLate - minLate < 0.25f, "La vitesse doit se stabiliser près de la consigne sans oscillation.");
        Require(limited.ReadSnapshot().Dashboard.TryGet(DashboardSignal.PitLimiter, out float flag) && flag > 0.5f,
            "Le signal pitLimiter doit être actif.");

        // Releasing the limiter hands the power back progressively, with no torque spike.
        float peak = 0f, maxJump = 0f, last = limited.ReadTelemetry().Engine.AppliedCombustionTorqueNm;
        for (int i = 0; i < 400 * 2 && limited.ReadTelemetry().EngineRpm < specs.EngineLimiter!.Value.SoftRpm - 450f; i++)
        {
            limited.Step(Dt, in open);
            float torque = limited.ReadTelemetry().Engine.AppliedCombustionTorqueNm;
            peak = MathF.Max(peak, torque);
            maxJump = MathF.Max(maxJump, MathF.Abs(torque - last));
            last = torque;
        }
        Require(maxJump < 25f && peak <= specs.EngineTorqueCurveNm!.Max(point => point.TorqueNm) * (665f / 490f), $"Retour de puissance trop brutal : saut {maxJump:F1} N·m, pic {peak:F0} N·m.");
        Require(limited.ReadTelemetry().PitLimiterThrottleCap > 0.99f, "Le plafond de papillon doit revenir à 1 après la désactivation.");

        // Neutral for a car that does not configure it, or that does not engage it.
        VehicleSpecs bare = specs;
        bare.PitLimiter = null;
        VehicleSimulator a = Create(bare, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator b = Create(bare, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator c = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        for (int i = 0; i < 400 * 6; i++)
        {
            a.Step(Dt, in open);
            b.Step(Dt, in held);
            c.Step(Dt, in open);
        }
        Require(a.ReadSnapshot().PositionMeters == b.ReadSnapshot().PositionMeters &&
                a.ReadSnapshot().PositionMeters == c.ReadSnapshot().PositionMeters,
            "Le limiteur doit être sans effet sans section de config ou sans action du pilote.");

        VehicleSimulator overridden = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        overridden.PitLimitKphOverride = 40f;
        for (int i = 0; i < 400 * 12; i++) overridden.Step(Dt, in held);
        Require(overridden.ReadTelemetry().SpeedMps is > 9.5f and < 40f / 3.6f, "La consigne d'un circuit doit remplacer celle du véhicule.");
    }

    public static void Fuel(VehicleSpecs specs, VehicleConfiguration configuration)
    {
        VehicleSimulator sim = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        DriverInputs full = new() { RequestedGear = 1, Throttle = 1f };
        float start = sim.ReadTelemetry().FuelLevelKg;
        Require(MathF.Abs(start - specs.FuelLoadKg) < 0.001f && MathF.Abs(specs.FuelLoadKg - specs.FuelCapacityKg / 2f) < 0.01f,
            "Le réservoir est à moitié plein par défaut.");
        float previous = start;
        bool monotonic = true;
        for (int i = 0; i < 400 * 20; i++)
        {
            sim.Step(Dt, in full);
            float level = sim.ReadTelemetry().FuelLevelKg;
            monotonic &= level <= previous;
            previous = level;
        }
        float burned = start - previous;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  carburant : {burned * 1000f:F0} g en 20 s à pleine charge"));
        Require(monotonic && burned is > 0.15f and < 1.2f, $"Consommation à pleine charge invraisemblable : {burned:F3} kg en 20 s.");

        VehicleSimulator idle = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 0);
        DriverInputs neutral = new() { RequestedGear = 0 };
        for (int i = 0; i < 400 * 30; i++) idle.Step(Dt, in neutral);
        float idleBurn = specs.FuelLoadKg - idle.ReadTelemetry().FuelLevelKg;
        Require(idleBurn > 30f * specs.Fuel!.IdleFlowGramsPerSecond * 0.001f * 0.9f && idleBurn < burned / 4f,
            $"Au ralenti la consommation doit rester faible mais non nulle : {idleBurn * 1000f:F0} g en 30 s.");

        // No fuel is burned while the throttle is closed above idle, and none once the engine is stopped.
        VehicleSimulator coast = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        for (int i = 0; i < 400 * 5; i++) coast.Step(Dt, in full);
        DriverInputs lift = new() { RequestedGear = 1 };
        float before = coast.ReadTelemetry().FuelLevelKg;
        for (int i = 0; i < 400; i++) coast.Step(Dt, in lift);
        Require(coast.ReadTelemetry().EngineRpm > specs.EngineIdleRpm * 1.25f && before - coast.ReadTelemetry().FuelLevelKg < 1e-6f,
            "Coupure d'injection en décélération : aucune consommation pied levé au-dessus du ralenti.");

        VehicleSpecs low = configuration.ToVehicleSpecs(fuelLoadKg: 5.5f);
        low.Fuel = specs.Fuel with { LowFuelLiters = null, LowFuelKg = 6f };
        VehicleSimulator reserve = Create(low, new FlatTrack(SurfaceType.TarmacDry), 0);
        reserve.Step(Dt, in neutral);
        DashboardSignals signals = reserve.ReadSnapshot().Dashboard;
        Require(signals.TryGet(DashboardSignal.LowFuel, out float lowFlag) && lowFlag > 0.5f &&
                signals.TryGet(DashboardSignal.FuelFraction, out float fraction) && fraction is > 0.05f and < 0.08f,
            "Sous le seuil, lowFuel doit être actif et fuelFraction cohérent.");

        // The mass follows the level: burning fuel lightens the car, while the same car without a fuel section keeps its mass.
        VehicleSpecs without = specs;
        without.Fuel = null;
        VehicleSimulator withFuel = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator withoutFuel = Create(without, new FlatTrack(SurfaceType.TarmacDry), 1);
        for (int i = 0; i < 400 * 8; i++)
        {
            withFuel.Step(Dt, in full);
            withoutFuel.Step(Dt, in full);
        }
        float burnedKg = specs.FuelLoadKg - withFuel.ReadTelemetry().FuelLevelKg;
        float expectedMass = specs.MassKg - burnedKg;
        Require(burnedKg > 0.05f && MathF.Abs(withFuel.ReadTelemetry().VehicleMassKg - expectedMass) <= VehicleSimulator.FuelMassUpdateStepKg + 1e-3f &&
                withoutFuel.ReadTelemetry().VehicleMassKg == specs.MassKg,
            "La masse doit suivre le carburant consommé (à un palier près) et rester constante sans section fuel.");
    }

    public static void EngineThermal(VehicleSpecs specs)
    {
        EngineThermalSpecs thermal = specs.EngineThermal!;
        VehicleSimulator idle = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 0);
        DriverInputs neutral = new() { RequestedGear = 0 };
        for (int i = 0; i < 400 * 120; i++) idle.Step(Dt, in neutral);
        PhysicsTelemetry warm = idle.ReadTelemetry();
        Require(warm.WaterTempC is > 78f and < 100f && warm.OilTempC is > 70f and < 120f,
            $"Au ralenti, eau/huile doivent rester dans la plage de service : {warm.WaterTempC:F1} / {warm.OilTempC:F1} °C.");

        VehicleSpecs cold = specs;
        cold.EngineThermal = thermal with { InitialWaterC = 20f, InitialOilC = 20f };
        VehicleSimulator warming = Create(cold, new FlatTrack(SurfaceType.TarmacDry), 0);
        float previous = 20f;
        bool rising = true;
        for (int i = 0; i < 400 * 400; i++)
        {
            warming.Step(Dt, in neutral);
            if (i % 400 == 0)
            {
                float water = warming.ReadTelemetry().WaterTempC;
                rising &= water >= previous - 0.001f;
                previous = water;
            }
        }
        Require(rising && previous > 40f && previous < thermal.ThermostatC + 5f, $"Montée en température au ralenti : {previous:F1} °C après 400 s.");

        // A standing engine under load heats the coolant; air flow takes the heat away.
        VehicleSimulator revving = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 0);
        DriverInputs rev = new() { RequestedGear = 0, Throttle = 0.6f };
        for (int i = 0; i < 400 * 40; i++) revving.Step(Dt, in rev);
        float standing = revving.ReadTelemetry().WaterTempC;
        VehicleSpecs noAir = specs;
        noAir.EngineThermal = thermal with { WaterCoolingAirWPerCPerMps = 0f, OilCoolingAirWPerCPerMps = 0f };
        DriverInputs full = new() { RequestedGear = 1, Throttle = 1f };
        VehicleSimulator withAir = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator withoutAir = Create(noAir, new FlatTrack(SurfaceType.TarmacDry), 1);
        for (int i = 0; i < 400 * 20; i++)
        {
            withAir.Step(Dt, in full);
            withoutAir.Step(Dt, in full);
        }
        float cooled = withAir.ReadTelemetry().WaterTempC, uncooled = withoutAir.ReadTelemetry().WaterTempC;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  thermique : ralenti 120 s {warm.WaterTempC:F1} °C eau / {warm.OilTempC:F1} huile, à l'arrêt en charge 40 s {standing:F1}, 20 s pleine charge {cooled:F1} avec air / {uncooled:F1} sans"));
        Require(standing > warm.WaterTempC + 5f, "L'eau doit chauffer à l'arrêt sous charge.");
        Require(uncooled > cooled + 1f, "L'air de refroidissement doit faire baisser la température en roulant.");
        Require(!AlarmOn(idle), "Pas d'alarme moteur au ralenti dans la plage de service.");

        VehicleSpecs hot = specs;
        hot.EngineThermal = thermal with { InitialWaterC = 118f };
        Require(AlarmOn(Create(hot, new FlatTrack(SurfaceType.TarmacDry), 0)), "Au-dessus du seuil, engineAlarm doit être actif.");
        VehicleSpecs hotOil = specs;
        hotOil.EngineThermal = thermal with { InitialOilC = 150f };
        Require(AlarmOn(Create(hotOil, new FlatTrack(SurfaceType.TarmacDry), 0)), "Une huile trop chaude déclenche aussi l'alarme.");
    }

    public static void LapDelta(StageCourse course)
    {
        StageTiming timing = new(course);
        float start = course.StartStation, finish = course.FinishStation;
        double? Run(float speed, Action<StageStatus>? probe = null)
        {
            Vector3 spawn = course.Road.At(course.SpawnStation).Center;
            timing.Reset(new StageSample(spawn, 0d));
            StageStatus status = default;
            double t = 0d;
            float station = course.SpawnStation;
            while (station < finish + 5f)
            {
                station += speed * 0.01f;
                t += 0.01;
                status = timing.Advance(new StageSample(course.Road.At(station).Center, t));
                if (status.IsRunning) probe?.Invoke(status);
            }
            return status.IsFinished ? status.ElapsedSeconds : null;
        }

        int deltas = 0;
        double? first = Run(20f, status => deltas += status.DeltaSeconds.HasValue ? 1 : 0);
        Require(first.HasValue && deltas == 0, "Sans référence, le delta est indisponible.");
        double midDelta = double.NaN, lastDelta = double.NaN, midProgress = 0d;
        double? slower = Run(18f, status =>
        {
            if (status.DeltaSeconds is { } d && status.Progress is > 0.49f and < 0.52f) { midDelta = d; midProgress = status.Progress; }
            if (status.DeltaSeconds is { } e) lastDelta = e;
        });
        double length = finish - start;
        double expectedMid = length * midProgress * (1d / 18 - 1d / 20);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  delta chrono : {first:F2} s de référence, mi-parcours {midDelta:F2} s (attendu {expectedMid:F2}), fin {lastDelta:F2} s"));
        Require(slower > first && MathF.Abs((float)(midDelta - expectedMid)) < 0.25f && lastDelta > midDelta,
            "Plus lent que la référence : le delta doit être positif et croître comme prévu.");
        double faster = -1;
        double earlyDelta = double.NaN;
        faster = Run(25f, status => { if (status.DeltaSeconds is { } d && status.Progress is > 0.2f and < 0.23f) earlyDelta = d; }) ?? -1;
        Require(faster > 0 && faster < first && earlyDelta < -0.2,
            "Une course plus rapide que la meilleure doit donner un delta négatif (la référence reste la meilleure de la session, pas la précédente).");
        double slowerThanBest = double.NaN;
        Run(22f, status => { if (status.DeltaSeconds is { } d && status.Progress is > 0.79f and < 0.82f) slowerThanBest = d; });
        Require(slowerThanBest > 0.2, "Après une meilleure course, la référence passe à celle-ci.");
    }
}
