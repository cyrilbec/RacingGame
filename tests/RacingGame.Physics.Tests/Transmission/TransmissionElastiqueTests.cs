using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Arbres élastiques avec jeu et couple cylindre par cylindre : un seul modèle, réglé par les données de chaque voiture.</summary>
public sealed class TransmissionElastiqueTests
{
    private const float Dt = 0.001f;

    public static TheoryData<string> Voitures => ["2024_porsche_992_gt3_r", "indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup"];

    [Theory(DisplayName = "transmission : au lâcher des gaz, l'arbre élastique fait rebondir le régime, l'arbre rigide non")]
    [MemberData(nameof(Voitures))]
    public void Lacher_des_gaz(string voiture)
    {
        float rigide = Rebond(Fiche(voiture) with { Driveshafts = null, EngineCylinders = null });
        float elastique = Rebond(Fiche(voiture) with { EngineCylinders = null });
        Assert.True(elastique > rigide + 40f, $"{voiture} : rebond {elastique:F0} tr/min contre {rigide:F0} en rigide");
    }

    [Theory(DisplayName = "moteur : les cylindres rendent le couple moyen demandé, à tout régime et à tout pas")]
    [InlineData(1200f, 0.001f, 6), InlineData(8000f, 0.001f, 6), InlineData(11000f, 0.0025f, 8), InlineData(5000f, 0.00025f, 1)]
    public void Couple_moyen(float regime, float pas, int nombre)
    {
        EngineCylindersSpecs specs = new() { Count = nombre, IdleVariabilityFraction = 0f, FullLoadVariabilityFraction = 0f };
        CylinderTorque cylindres = new(specs, 4f);
        double tours = 0d, travail = 0d;
        float mini = float.MaxValue, maxi = float.MinValue;
        // Deux cycles de mise en route, puis un nombre entier de cycles.
        int parCycle = (int)MathF.Round(120f / (regime * pas)), total = 402 * parCycle;
        for (int i = 0; i < total; i++)
        {
            float couple = cylindres.Step(400f, 1f, 1f, 1f, regime, 1f, pas);
            if (i < 2 * parCycle) continue;
            (tours, travail, mini, maxi) = (tours + 1d, travail + couple, MathF.Min(mini, couple), MathF.Max(maxi, couple));
        }
        Assert.InRange(travail / tours, 396d, 404d);
        Assert.True(maxi - mini > 40f, $"ondulation {maxi - mini:F0} N·m");
        for (int i = 0; i < 2 * parCycle; i++) cylindres.Step(400f, 0f, 1f, 1f, regime, 0f, pas);
        Assert.Equal(0f, cylindres.Step(400f, 0f, 1f, 1f, regime, 0f, pas));
    }

    [Fact(DisplayName = "moteur : défauts à zéro, le couple ne change pas d'un bit ; dosés, il varie sans que la moyenne s'effondre")]
    public void Defauts_du_moteur()
    {
        float[] sans = Couples(null);
        Assert.Equal(sans, Couples(new EngineIrregularitySpecs()));
        foreach (EngineIrregularitySpecs defauts in (EngineIrregularitySpecs[])[new() { Burn = 1f }, new() { Drift = 1f }, new() { Transients = 1f }, new() { Burn = 1f, Drift = 1f, Transients = 1f }])
        {
            float[] avec = Couples(defauts);
            Assert.NotEqual(sans, avec);
            Assert.Equal(avec, Couples(defauts));
            Assert.InRange(avec.Average() / sans.Average(), 0.95f, 1.02f);
        }
        Assert.True(Couples(new EngineIrregularitySpecs { Burn = 3f, Drift = 3f, Transients = 3f }).All(float.IsFinite));
    }

    [Fact(DisplayName = "moteur : les défauts reprennent à l'identique après sauvegarde, sans allocation")]
    public void Defauts_sauves()
    {
        EngineCylindersSpecs specs = new() { Count = 6, Irregularity = new EngineIrregularitySpecs { Burn = 1f, Drift = 1f, Transients = 1f } };
        CylinderTorque joue = new(specs, 4f), repris = new(specs, 4f);
        for (int i = 0; i < 3000; i++) Pas(joue, i);
        byte[] etat = new byte[1024];
        StateWriter ecrit = new(etat);
        joue.Save(ref ecrit);
        StateReader lu = new(etat);
        repris.Load(ref lu);
        long avant = GC.GetAllocatedBytesForCurrentThread();
        bool pareils = true;
        for (int i = 3000; i < 6000; i++) pareils &= Pas(joue, i) == Pas(repris, i);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - avant);
        Assert.True(pareils);
        Assert.True(joue.BurnLagDeg.SequenceEqual(repris.BurnLagDeg));
    }

    private static float[] Couples(EngineIrregularitySpecs? defauts)
    {
        CylinderTorque cylindres = new(new EngineCylindersSpecs { Count = 6, Irregularity = defauts }, 4f);
        return [.. Enumerable.Range(0, 40_000).Select(i => Pas(cylindres, i))];
    }

    /// <summary>Une seconde de gaz, une demi-seconde de lâcher, une coupure de 50 ms au milieu des gaz.</summary>
    private static float Pas(CylinderTorque cylindres, int i)
    {
        int t = i % 1500;
        float gaz = t < 1000 ? 1f : 0.1f;
        return cylindres.Step(400f, t is >= 500 and < 550 ? 0f : 1f, 1f, 1f, 6000f, gaz, Dt);
    }

    [Theory(DisplayName = "moteur : ralenti irrégulier mais tenu, départ automatique sans caler")]
    [MemberData(nameof(Voitures))]
    public void Ralenti_et_depart(string voiture)
    {
        VehicleSpecs specs = Fiche(voiture);
        VehicleSimulator auto = Voiture(specs);
        (float mini, float maxi) = (float.MaxValue, 0f);
        for (int i = 0; i < 2000; i++)
        {
            auto.Advance(Dt, new DriverInputs { RequestedGear = 1, Brake = 1f });
            float regime = auto.ReadTelemetry().EngineRpm;
            if (i >= 1000) (mini, maxi) = (MathF.Min(mini, regime), MathF.Max(maxi, regime));
        }
        Assert.InRange(maxi - mini, 4f, 0.1f * specs.EngineIdleRpm);
        Assert.InRange((mini + maxi) / 2f, 0.97f * specs.EngineIdleRpm, 1.03f * specs.EngineIdleRpm);
        for (int i = 0; i < 4000; i++) auto.Advance(Dt, new DriverInputs { RequestedGear = 1, Throttle = 0.75f });
        PhysicsTelemetry t = auto.ReadTelemetry();
        Assert.True(t.Engine.Running && t.SpeedMps > 4f, $"{voiture} : {t.SpeedMps:F1} m/s, moteur {(t.Engine.Running ? "tournant" : "calé")}");
    }

    /// <summary>Rebond du régime (tr/min) après un lâcher des gaz en troisième.</summary>
    private static float Rebond(VehicleSpecs specs)
    {
        VehicleSimulator auto = Voiture(specs);
        float cible = 0.8f * specs.EngineRedlineRpm;
        int rapport = 1;
        for (int i = 0; i < 30000; i++)
        {
            PhysicsTelemetry t = auto.ReadTelemetry();
            if (rapport < 3 && t.EngineRpm > 0.93f * specs.EngineRedlineRpm && t.GearChange.EngagedGear == rapport) rapport++;
            if (rapport == 3 && t.GearChange.EngagedGear == 3 && t.GearChange.Phase == GearShiftPhase.Idle && t.EngineRpm > cible) break;
            auto.Advance(Dt, new DriverInputs { RequestedGear = rapport, Throttle = rapport == 1 ? 0.6f : 0.9f });
        }
        Assert.Equal(3, auto.ReadTelemetry().GearChange.EngagedGear);
        float creux = float.MaxValue, rebond = 0f;
        for (int i = 0; i < 400; i++)
        {
            auto.Advance(Dt, new DriverInputs { RequestedGear = 3 });
            float regime = auto.ReadTelemetry().EngineRpm;
            creux = MathF.Min(creux, regime);
            rebond = MathF.Max(rebond, regime - creux);
        }
        return rebond;
    }

    private static VehicleSpecs Fiche(string voiture) =>
        VehicleConfigLoader.LoadPackage(Path.Combine(TestPaths.Vehicles, voiture, "vehicle.json")).Physics.ToVehicleSpecs();

    private static VehicleSimulator Voiture(VehicleSpecs specs)
    {
        VehicleSimulator auto = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        auto.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - 0.05f), Quaternion.Identity, 1));
        return auto;
    }
}
