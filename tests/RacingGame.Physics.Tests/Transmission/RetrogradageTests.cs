using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Coup de gaz au rétrogradage des boîtes à crabots : le moteur rejoint seul le régime du rapport inférieur avant l'engagement.</summary>
public sealed class RetrogradageTests(ITestOutputHelper sortie)
{
    private const float Dt = 0.001f;
    private const int Haut = 5;

    public static TheoryData<string> Voitures => ["2024_porsche_992_gt3_r", "indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup"];

    [Theory(DisplayName = "rétrogradage : pied sur le frein, chaque descente donne un coup de gaz franc qui accorde le régime avant l'engagement")]
    [MemberData(nameof(Voitures))]
    public void Coup_de_gaz(string voiture)
    {
        VehicleSpecs specs = Fiche(voiture);
        VehicleSimulator auto = Lancee(specs);
        for (int cible = Haut - 1; cible >= 1; cible--)
        {
            Passage p = Descendre(auto, specs, cible);
            sortie.WriteLine($"{voiture} {cible + 1}→{cible} : gaz {p.GazMs} ms, maximum {p.GazMax:F2}, engagé à {p.EngageMs} ms, écart {p.Ecart:F0} tr/min");
            Assert.True(p.GazMs >= 60, $"{cible + 1}→{cible} : gaz ouverts {p.GazMs} ms");
            Assert.True(p.GazMax >= 0.35f, $"{cible + 1}→{cible} : papillon {p.GazMax:F2}");
            // Le papillon a son inertie : le régime dépasse un peu l'accord (jusqu'à 414 tr/min sur le site keir.is, relevé en 3→2 ;
            // la Cup va plus loin en 2→1, où son vrai couple la fait monter plus vite que là-bas).
            Assert.InRange(p.Ecart, -200f, 540f);
            Assert.True(p.EngageMs <= 250, $"{cible + 1}→{cible} : rapport engagé en {p.EngageMs} ms");
        }
    }

    [Fact(DisplayName = "rétrogradage : la GT3 Cup dépasse franchement le régime visé, même à bas régime, comme sur keir.is/revving")]
    public void Coup_de_gaz_franc()
    {
        // Relevés sur le site en 4→3 : 287 tr/min de trop à 3 500 tr/min, 394 à 5 000. L'ancien calage en donnait 100 et 148.
        VehicleSpecs specs = Fiche("porsche_992_gt3_cup");
        VehicleSimulator auto = Lancee(specs);
        Descendre(auto, specs, 4);
        Passage p = Descendre(auto, specs, 3, 0.57f);
        sortie.WriteLine($"dépassement {p.Exces:F0} tr/min");
        Assert.InRange(p.Exces, 250f, 450f);
    }

    [Fact(DisplayName = "rétrogradage : blipThrottle à zéro, le papillon reste fermé et le régime n'est pas accordé")]
    public void Sans_coup_de_gaz()
    {
        VehicleSpecs specs = Fiche("porsche_992_gt3_cup");
        specs = specs with { GearChange = specs.GearChange!.Value with { BlipThrottle = 0f } };
        Passage p = Descendre(Lancee(specs), specs, Haut - 1);
        Assert.Equal(0f, p.GazMax);
        Assert.True(p.Ecart < -600f, $"écart {p.Ecart:F0} tr/min");
    }

    private static VehicleSpecs Fiche(string voiture) =>
        VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(voiture)).Physics.ToVehicleSpecs();

    private readonly record struct Passage(int GazMs, float GazMax, int EngageMs, float Ecart, float Exces);

    /// <summary>Voiture en cinquième, gaz ouverts jusque vers le régime maximal.</summary>
    private static VehicleSimulator Lancee(VehicleSpecs specs)
    {
        VehicleSimulator auto = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        auto.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - 0.05f), Quaternion.Identity, 1));
        int rapport = 1;
        for (int i = 0; i < 40000; i++)
        {
            PhysicsTelemetry t = auto.ReadTelemetry();
            bool pose = t.GearChange.EngagedGear == rapport && t.GearChange.Phase == GearShiftPhase.Idle;
            if (rapport == Haut && pose && t.EngineRpm > 0.8f * specs.EngineRedlineRpm) break;
            if (rapport < Haut && pose && t.EngineRpm > 0.93f * specs.EngineRedlineRpm) rapport++;
            auto.Advance(Dt, new DriverInputs { RequestedGear = rapport, Throttle = rapport == 1 ? 0.6f : 1f });
        }
        Assert.Equal(Haut, auto.ReadTelemetry().GearChange.EngagedGear);
        return auto;
    }

    /// <summary>Freine jusqu'à une part du régime maximal, puis demande <paramref name="cible"/>, gaz lâchés.</summary>
    private static Passage Descendre(VehicleSimulator auto, VehicleSpecs specs, int cible, float part = 0.6f)
    {
        for (int i = 0; i < 20000 && auto.ReadTelemetry().EngineRpm > part * specs.EngineRedlineRpm; i++)
            auto.Advance(Dt, new DriverInputs { RequestedGear = cible + 1, Brake = 0.2f });
        (int ouvert, float maximum, float exces, Passage? engage) = (0, 0f, float.MinValue, null);
        for (int ms = 1; ms <= 600; ms++)
        {
            auto.Advance(Dt, new DriverInputs { RequestedGear = cible, Brake = 0.2f });
            PhysicsTelemetry t = auto.ReadTelemetry();
            if (t.EngineThrottle01 > 0.1f) ouvert++;
            maximum = MathF.Max(maximum, t.EngineThrottle01);
            exces = MathF.Max(exces, t.EngineRpm - t.GearChange.TargetInputRpm);
            // Avec un actionneur, les crabots engagent embrayage ouvert : l'accord se juge quand l'embrayage se referme.
            if (t.GearChange.EngagedGear == cible && t.GearChange.Phase is GearShiftPhase.TorqueRecovery or GearShiftPhase.Idle) engage ??= new Passage(ouvert, maximum, ms, t.EngineRpm - t.GearChange.TargetInputRpm, 0f);
            // Le régime culmine un peu après l'engagement, embrayage encore ouvert.
            if (engage is { } p && ms >= p.EngageMs + 60) return p with { Exces = exces };
        }
        Assert.Fail($"rapport {cible} jamais engagé");
        return default;
    }
}
