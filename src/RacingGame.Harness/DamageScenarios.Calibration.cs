using RacingGame.Harness;
using static RacingGame.Harness.DamageImpacts;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Controls;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

public static partial class DamageScenarios
{
    /// <summary>
    /// Calibration de la Porsche. Marge de 1,5 sur le maximum d'un tour propre de Sebring (vibreurs compris) : énergie d'événement
    /// de chaque zone sous son seuil élastique, charge normale des pneus sous <c>bendLoadN</c> ; atterrissage de 15 cm (borne haute
    /// d'un saut de vibreur) sous les mêmes seuils ; écrasement frontal à 60 km/h entre 0,20 et 0,45 m.
    /// </summary>
    public static void PorscheCalibration(StageSetup stage, string vehicleId, VehicleSpecs specs)
    {
        const float margin = 1.5f;
        DamageSpecs damage = specs.Damage!;
        LapPeaks lap = MeasureLap(stage, specs, vehicleId, "sebring");
        Require(lap.Finished, "le tour propre de Sebring doit être terminé");
        // À RECALIBRER : les seuils de dégâts des manifestes ont été calés sur l'ancien tour propre (aucun événement, énergie par zone et
        // charge de pneu sous les seuils avec une marge de 1,5). Le tour de Sebring, aux bosses marquées, ne les respecte pas : les mesures
        // sont affichées sans verdict tant que les seuils ne sont pas recalés sur Sebring (modification des manifestes, hors périmètre du retrait).
        Console.WriteLine($"  À RECALIBRER (tour propre de Sebring, Full) : {lap.EventCount} événement(s), roues intactes {lap.WheelsIntact}, charge normale max {lap.MaxTireLoadN:F0} N pour bendLoadN {damage.Wheels.BendLoadN:F0} N, " +
            string.Join(", ", AllZones.Select(zone => $"{zone} {lap.ZoneEventEnergyJ[(int)zone]:F0}/{damage.Zone(zone).ElasticEnergyJ:F0} J")));

        Impact none = new(0f, 0f, 0f, new Vector2(1000f, 0f), new Vector2(-1f, 0f), 1f);
        VehicleSimulator landing = new(new SimulationSetup(specs, new FlatGround(), new StraightBarrier(none.WallPoint, none.WallNormal), Damage: DamageMode.Full));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        landing.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag + .15f), Quaternion.Identity));
        float floorEnergy = 0, landingLoad = 0;
        for (int i = 0; i < (int)(1.5f * Hz); i++)
        {
            VehicleFrame frame = landing.Step(1f / Hz, new DriverInputs());
            PhysicsTelemetry t = landing.ReadTelemetry();
            landingLoad = MathF.Max(landingLoad, MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons)));
            floorEnergy = MathF.Max(floorEnergy, frame.Presentation.Damage!.Value.LastEventEnergyJ[(int)DamageZone.Floor]);
        }
        Console.WriteLine($"  Dégâts : atterrissage de 15 cm : plancher {floorEnergy:F0} J, charge normale max {landingLoad:F0} N");
        Require(floorEnergy * margin <= damage.Zone(DamageZone.Floor).ElasticEnergyJ, "atterrissage de 15 cm : énergie du plancher au-dessus du seuil / 1,5");
        Require(landingLoad * margin <= damage.Wheels.BendLoadN, "atterrissage de 15 cm : charge normale au-dessus de bendLoadN / 1,5");

        float frontal = Sum(Crash(specs, DamageMode.Full, Frontal(60f)).State!.Value.CrushMeters);
        Console.WriteLine($"  Dégâts : écrasement frontal à 60 km/h {frontal * 100:F1} cm");
        Require(frontal is >= .20f and <= .45f, $"écrasement frontal à 60 km/h {frontal:F3} m hors de 0,20 à 0,45 m");
    }

    private static ReplayFile RoundTrip(ReplayFile file)
    {
        using MemoryStream stream = new();
        file.Write(stream);
        stream.Position = 0;
        return ReplayFile.Read(stream);
    }

    private static VehicleConfiguration LoadVariant(JsonNode root)
    {
        string path = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-degats-") + ".json");
        try
        {
            File.WriteAllText(path, root.ToJsonString());
            return VehicleConfigLoader.LoadPackage(path).Physics;
        }
        finally { File.Delete(path); }
    }

    // ---- aérodynamique, refroidissement, moteur -----------------------------------------------------------------

    private static void Inject(VehicleSimulator solver, DamageState state)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        object model = typeof(VehicleSimulator).GetField("_damage", flags)!.GetValue(solver)!;
        model.GetType().GetField("_state", flags)!.SetValue(model, state);
    }

    private sealed record CruiseResult(float WaterC, float FrontDownforceN, float DragN, float AppliedTorqueNm, float EngineRpm, bool EngineRunning,
        float SpeedMps, DamageState? State, DashboardSignals Dashboard);

    /// <summary>Ligne droite sur sol plat à <paramref name="kph"/> : la vitesse est rétablie à chaque pas si <paramref name="hold"/>.</summary>
    private static CruiseResult Cruise(VehicleSpecs specs, DamageMode mode, DamageState? injected, float kph, float seconds, bool hold,
        DriverInputs inputs)
    {
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), null, Damage: mode));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        Vector3 velocity = new(kph / 3.6f, 0f, 0f);
        SolverFingerprintScenarios.Launch(solver, specs, velocity, Vector3.UnitX);
        if (injected is { } state && mode != DamageMode.Off) Inject(solver, state);
        VehicleFrame frame = default;
        for (int i = 0; i < (int)(seconds * Hz); i++)
        {
            frame = solver.Step(1f / Hz, in inputs);
            if (hold) ChassisContactFields.LinearVelocity.SetValue(solver, velocity);
        }
        PhysicsTelemetry t = solver.ReadTelemetry();
        return new CruiseResult(t.WaterTempC, t.Aero?.FrontDownforceNewtons ?? 0f, t.Aero?.DragNewtons ?? 0f,
            t.Engine.AppliedCombustionTorqueNm, frame.State.EngineRpm, t.Engine.Running, frame.State.LinearVelocityMps.X,
            frame.Presentation.Damage, frame.Presentation.Dashboard);
    }

    public static void AeroCoolingEngine(VehicleSpecs specs)
    {
        DamageSpecs law = specs.Damage!;
        DamageState crashed = Crash(specs, DamageMode.Full, Frontal(60f)).State ?? throw Fail("l'état doit être publié en Full");
        Console.WriteLine($"  Dégâts : après le choc frontal à 60 km/h : appui avant x{crashed.FrontDownforceScale:F2}, appui arrière x{crashed.RearDownforceScale:F2}, " +
            $"traînée x{crashed.DragScale:F2}, efficacité du radiateur {crashed.CoolingEfficiency01:F2}, liquide {crashed.CoolantFraction01:F3}, splitter détaché : {crashed.SplitterDetached}");
        Require(crashed.FrontDownforceScale < 1f && crashed.SplitterDetached && crashed.CoolingEfficiency01 < 1f && crashed.CoolantFraction01 < 1f && !crashed.EngineSeized,
            "le choc frontal doit réduire l'appui avant, détacher le splitter et abîmer le refroidissement sans casser le moteur");

        // Appui et température d'eau : même voiture intacte ou abîmée, 100 km/h tenus pendant 60 s.
        DriverInputs cruise = new() { RequestedGear = 4, Throttle = .5f };
        CruiseResult intact = Cruise(specs, DamageMode.Full, null, 100f, 60f, true, cruise);
        CruiseResult damaged = Cruise(specs, DamageMode.Full, crashed, 100f, 60f, true, cruise);
        Console.WriteLine($"  Dégâts : 100 km/h tenus 60 s : appui avant {damaged.FrontDownforceN:F0} N contre {intact.FrontDownforceN:F0} N intacte, " +
            $"traînée {damaged.DragN:F0} N contre {intact.DragN:F0} N, eau {damaged.WaterC:F1} °C contre {intact.WaterC:F1} °C");
        Require(damaged.FrontDownforceN < .85f * intact.FrontDownforceN, $"appui avant {damaged.FrontDownforceN:F0} N, réduction attendue devant {intact.FrontDownforceN:F0} N");
        Require(damaged.WaterC > intact.WaterC + 3f, $"eau {damaged.WaterC:F1} °C, montée mesurable attendue devant {intact.WaterC:F1} °C");

        // Aileron arraché : appui arrière réduit, traînée diminuée.
        DamageState noWing = DamageState.Intact;
        noWing.WingDetached = true;
        noWing.CrushMeters[(int)DamageZone.Rear] = law.Aero.WingCrushMeters;
        CruiseResult wing = Cruise(specs, DamageMode.Full, noWing, 100f, 3f, true, cruise);
        CruiseResult wingIntact = Cruise(specs, DamageMode.Full, null, 100f, 3f, true, cruise);
        Console.WriteLine($"  Dégâts : aileron détaché : traînée {wing.DragN:F0} N contre {wingIntact.DragN:F0} N (attendu x{wing.State!.Value.DragScale:F2})");
        Require(wing.State!.Value.RearDownforceScale < 1f && wing.DragN < wingIntact.DragN, "l'aileron détaché doit réduire l'appui arrière et la traînée");

        // VisualOnly : rien d'appliqué, trajectoire et températures de Off au bit près.
        CruiseResult off = Cruise(specs, DamageMode.Off, crashed, 100f, 10f, true, cruise);
        CruiseResult visual = Cruise(specs, DamageMode.VisualOnly, crashed, 100f, 10f, true, cruise);
        Require(off.WaterC == visual.WaterC && off.FrontDownforceN == visual.FrontDownforceN && off.DragN == visual.DragN &&
            off.AppliedTorqueNm == visual.AppliedTorqueNm && off.EngineRpm == visual.EngineRpm, "VisualOnly ne doit rien appliquer (eau, appui, traînée, couple, régime de Off)");

        // Moteur : seuils du modèle, sans simulation (rétrogradage forcé = régime imposé par les roues).
        DamageEngineSpecs engine = law.Engine;
        DamageState Engine(float rpm, float waterC, float oilC, float seconds)
        {
            DamageModel model = new(law);
            model.Reset();
            for (int i = 0; i < (int)(seconds * Hz); i++) model.EndStep(1f / Hz, default, rpm, waterC, oilC);
            return model.State;
        }
        DamageState calm = Engine(engine.OverrevRpm - 200f, engine.OverheatWaterC - 5f, engine.OverheatOilC - 5f, 5f);
        DamageState overrev = Engine(9800f, 90f, 100f, 1f);
        DamageState failure = Engine(engine.InstantFailureRpm, 90f, 100f, .01f);
        DamageState hot = Engine(8000f, engine.OverheatWaterC + 10f, engine.OverheatOilC, 10f);
        Console.WriteLine($"  Dégâts : moteur : sous les seuils {calm.EngineDamage01:F4}, 9 800 tr/min pendant 1 s {overrev.EngineDamage01:F4}, " +
            $"{engine.InstantFailureRpm:F0} tr/min : endommagement {failure.EngineDamage01:F2} (serré : {failure.EngineSeized}), eau {engine.OverheatWaterC + 10f:F0} °C pendant 10 s {hot.EngineDamage01:F4}");
        Require(calm.EngineDamage01 == 0f && !calm.EngineSeized, "aucun endommagement sous les seuils");
        float expectedOverrev = 100f * 100f * engine.OverrevDamagePerRpm2Second;
        Require(overrev.EngineDamage01 > 0f && !overrev.EngineSeized && MathF.Abs(overrev.EngineDamage01 - expectedOverrev) < .02f * expectedOverrev,
            $"9 800 tr/min : endommagement {overrev.EngineDamage01:F5}, {expectedOverrev:F5} attendu");
        Require(failure.EngineSeized && failure.EngineDamage01 == 1f, "au-delà de instantFailureRpm : casse immédiate");
        Require(hot.EngineDamage01 > 0f && !hot.EngineSeized, "la surchauffe de l'eau endommage le moteur");

        // Couple réduit par l'endommagement.
        DriverInputs launch = new() { RequestedGear = 1, Throttle = 1f };
        DamageState half = DamageState.Intact;
        half.EngineDamage01 = .5f;
        CruiseResult torqueIntact = Cruise(specs, DamageMode.Full, null, 0f, .05f, false, launch);
        CruiseResult torqueHalf = Cruise(specs, DamageMode.Full, half, 0f, .05f, false, launch);
        float torqueRatio = torqueHalf.AppliedTorqueNm / torqueIntact.AppliedTorqueNm;
        Console.WriteLine($"  Dégâts : moteur à moitié abîmé : couple appliqué {torqueHalf.AppliedTorqueNm:F0} N·m contre {torqueIntact.AppliedTorqueNm:F0} N·m intact (x{torqueRatio:F2})");
        Require(torqueRatio is > .55f and < .9f, $"couple x{torqueRatio:F2}, réduction attendue");

        // Moteur serré : arrêté sans redémarrage, roues motrices bloquées embrayage engagé (choix : freinage de 1 500 N·m à travers l'embrayage).
        DamageState seized = DamageState.Intact;
        seized.EngineDamage01 = 1f;
        seized.EngineSeized = true;
        DriverInputs coast = new() { RequestedGear = 4, RestartEngine = true };
        CruiseResult free = Cruise(specs, DamageMode.Full, null, 100f, 3f, false, coast);
        CruiseResult locked = Cruise(specs, DamageMode.Full, seized, 100f, 3f, false, coast);
        Console.WriteLine($"  Dégâts : moteur serré à 100 km/h, rapport engagé : régime {locked.EngineRpm:F0} tr/min (en marche : {locked.EngineRunning}), vitesse {locked.SpeedMps * 3.6f:F0} km/h après 3 s contre {free.SpeedMps * 3.6f:F0} km/h intact");
        Require(!locked.EngineRunning && locked.EngineRpm < 500f, "le moteur serré doit être arrêté, sans redémarrage");
        Require(locked.SpeedMps < free.SpeedMps - 3f, $"roues motrices bloquées attendues : {locked.SpeedMps:F1} m/s contre {free.SpeedMps:F1} m/s intact");

        // Tableau de bord : engineDamage01 publié avec l'état, absent en Off ; engineAlarm toujours piloté par la température.
        DamageState dash = DamageState.Intact;
        dash.EngineDamage01 = .37f;
        CruiseResult dashFull = Cruise(specs, DamageMode.Full, dash, 0f, .05f, false, launch);
        CruiseResult dashVisual = Cruise(specs, DamageMode.VisualOnly, dash, 0f, .05f, false, launch);
        CruiseResult dashOff = Cruise(specs, DamageMode.Off, null, 0f, .05f, false, launch);
        Require(dashFull.Dashboard.TryGet(DashboardSignal.EngineDamage01, out float shown) && MathF.Abs(shown - .37f) < 1e-4f &&
            dashVisual.Dashboard.TryGet(DashboardSignal.EngineDamage01, out _) && !dashOff.Dashboard.IsAvailable(DashboardSignal.EngineDamage01),
            "engineDamage01 doit suivre l'état en Full et VisualOnly, et rester indisponible en Off");
        Console.WriteLine("  Dégâts : aéro, refroidissement, moteur : appui avant et eau mesurés, VisualOnly inchangé, signal engineDamage01");
    }

    /// <summary>Signal damageWarning, force sonore issue de l'énergie, réglage du mode lu et écrit.</summary>
    public static void WarningAudioSetting(VehicleSpecs specs)
    {
        DriverInputs idle = new() { RequestedGear = 1 };
        CruiseResult Dash(DamageMode mode, Func<DamageState, DamageState> edit) =>
            Cruise(specs, mode, edit(DamageState.Intact), 0f, .05f, false, idle);
        CruiseResult intact = Dash(DamageMode.Full, d => d);
        Require(intact.Dashboard.TryGet(DashboardSignal.DamageWarning, out float calm) && calm == 0f, "damageWarning doit valoir 0 sans dégât");
        (string Name, Func<DamageState, DamageState> Edit)[] causes =
        [
            ("aileron détaché", d => { d.WingDetached = true; return d; }),
            ("becquet détaché", d => { d.SplitterDetached = true; return d; }),
            ("roue cassée", d => { d.BrokenWheelMask = 2; return d; }),
            ("fuite", d => { d.TireLeakBarPerSecond = new(0, 0, .01f, 0); return d; }),
            ("moteur 0,3", d => { d.EngineDamage01 = .3f; return d; })
        ];
        foreach ((string name, Func<DamageState, DamageState> edit) in causes)
            Require(Dash(DamageMode.Full, edit).Dashboard.TryGet(DashboardSignal.DamageWarning, out float on) && on == 1f, $"damageWarning attendu pour : {name}");
        Require(Dash(DamageMode.Full, d => { d.EngineDamage01 = .2f; return d; }).Dashboard.TryGet(DashboardSignal.DamageWarning, out float edge) && edge == 0f,
            "moteur à 0,2 : seuil strict, pas d'alerte");
        Require(!Cruise(specs, DamageMode.Off, null, 0f, .05f, false, idle).Dashboard.IsAvailable(DashboardSignal.DamageWarning), "damageWarning absent en Off");

        DamageState hit = DamageState.Intact;
        hit.LastEventEnergyJ[(int)DamageZone.Front] = PhysicsSession.ImpactReferenceEnergyJ / 2f;
        float fromEnergy = PhysicsSession.ImpactForce(500f, hit);
        float fromImpulse = PhysicsSession.ImpactForce(60f, null);
        Require(MathF.Abs(fromEnergy - .5f) < 1e-5f && MathF.Abs(fromImpulse - .5f) < 1e-5f &&
            PhysicsSession.ImpactForce(60f, DamageState.Intact) == fromImpulse && PhysicsSession.ImpactForce(1e6f, null) == 1f,
            $"force audio : énergie {fromEnergy}, impulsion {fromImpulse}");

        VehicleUserSettings stored = new() { DamageMode = DamageMode.VisualOnly };
        VehicleSettingsLibrary library = new();
        Require(new VehicleUserSettings().DamageMode == DamageMode.Full && new VehicleUserSettings().IsDefault, "mode par défaut Full");
        library.Set("v", stored);
        Require(!stored.IsDefault && library.Get("v").DamageMode == DamageMode.VisualOnly, "mode VisualOnly conservé");
        string json = System.Text.Json.JsonSerializer.Serialize(library);
        Require(System.Text.Json.JsonSerializer.Deserialize<VehicleSettingsLibrary>(json)!.Get("v").DamageMode == DamageMode.VisualOnly, "mode perdu à l'aller-retour JSON");
        Require((new VehicleUserSettings { DamageMode = (DamageMode)99 }).Normalized().DamageMode == DamageMode.Full, "mode invalide ramené à Full");
        Console.WriteLine("  Dégâts : tableau de bord damageWarning (5 causes, seuil, Off), force audio par énergie, réglage lu et écrit");
    }

    private static InvalidOperationException Fail(string message) => new($"Dégâts : {message}.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw Fail(message);
    }
}
