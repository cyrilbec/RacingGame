using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Tests;

/// <summary>Retard de l'écoulement de la carte aéro (<c>flowLagLengthMeters</c>) : constante L / V sur la forme, jamais sur la pression.</summary>
internal static class AeroFlowLagScenarios
{
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    public static VehicleSpecs WithLag(VehicleSpecs specs, float lengthMeters)
    {
        AerodynamicsSpec aero = specs.Aerodynamics!;
        specs.Aerodynamics = aero with { AeroMap = aero.AeroMap! with { FlowLagLengthMeters = lengthMeters } };
        return specs;
    }

    private static float Downforce(VehicleSimulator car)
    {
        AeroTelemetry aero = car.ReadTelemetry().Aero!.Value;
        return aero.FrontDownforceNewtons + aero.RearDownforceNewtons;
    }

    /// <summary>Voiture lancée à vitesse imposée et assiette établie, puis sillage de 30 % imposé : suite des appuis par pas.</summary>
    public static (float Before, float[] After, float Settled) WakeStep(VehicleSpecs specs, float speed, float dt, float seconds)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, Flat));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new(speed, 0f, 0f));
        int settle = (int)(2f / dt);
        for (int i = 0; i < settle; i++)
        {
            AeroScenarios.Velocity(car).X = speed;
            car.Step(dt, default, AeroWake.CleanAir);
        }
        float before = Downforce(car);
        AeroWake wake = new(1f, 1f, .3f, .3f, .3f);
        float[] after = new float[(int)(seconds / dt)];
        for (int i = 0; i < after.Length; i++)
        {
            AeroScenarios.Velocity(car).X = speed;
            car.Step(dt, default, wake);
            after[i] = Downforce(car);
        }
        return (before, after, after[^1]);
    }

    /// <summary>Même état permanent avec ou sans retard, réponse de 1 − 1/e à une distance L, indépendante du pas.</summary>
    public static void Response(VehicleSpecs specs, float lengthMeters)
    {
        const float speed = 200f / 3.6f;
        float time = lengthMeters / speed;
        (float before, float[] instant, float instantSettled) = WakeStep(WithLag(specs, 0f), speed, 1f / 400f, 1.5f);
        Require(instantSettled < .8f * before, $"le sillage de 30 % doit retirer de l'appui : {before:F0} → {instantSettled:F0} N");
        Require(MathF.Abs(instant[0] - instantSettled) < .03f * before, "sans retard, l'appui suit le sillage dès le premier pas");

        foreach (float dt in new[] { 1f / 400f, 1f / 1000f, 1f / 2000f })
        {
            (float lagBefore, float[] lagged, float lagSettled) = WakeStep(WithLag(specs, lengthMeters), speed, dt, 1.5f);
            Require(lagBefore == before || MathF.Abs(lagBefore - before) < 1e-3f * before, $"état permanent changé à {1f / dt:F0} Hz : {before:F2} → {lagBefore:F2} N");
            Require(MathF.Abs(lagSettled - instantSettled) < 2e-3f * before, $"état permanent après sillage changé à {1f / dt:F0} Hz : {instantSettled:F1} → {lagSettled:F1} N");
            float first = (lagBefore - lagged[0]) / (lagBefore - lagSettled);
            Require(first < .08f, $"à {1f / dt:F0} Hz le premier pas doit à peine bouger : {first:P1} de la chute");
            float atTau = (lagBefore - lagged[(int)(time / dt) - 1]) / (lagBefore - lagSettled);
            Require(atTau is > .55f and < .72f, $"à {1f / dt:F0} Hz, après la distance L la réponse doit valoir 1 − 1/e : {atTau:P1}");
            float late = MathF.Abs(lagged[(int)(6f * time / dt) - 1] - lagSettled) / (lagBefore - lagSettled);
            Require(late < .03f, $"à {1f / dt:F0} Hz, après 6 L il reste {late:P1} de la chute");
            Console.WriteLine($"  retard {lengthMeters} m à {1f / dt:F0} Hz : 1er pas {first:P1}, à L {atTau:P1}, à 6 L reste {late:P1} ({before:F0} → {lagSettled:F0} N)");
        }
    }

    /// <summary>À la sortie d'un sillage, l'appui revient avec le même retard qu'à l'entrée, sans saut au premier pas.</summary>
    public static void WakeExit(VehicleSpecs specs)
    {
        const float speed = 60f, dt = 1f / 1000f, length = 3f;
        VehicleSimulator car = new(new SimulationSetup(WithLag(specs, length), Flat));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new(speed, 0f, 0f));
        AeroWake wake = new(1f, 1f, .3f, .3f, .3f);
        for (int i = 0; i < 2000; i++) { AeroScenarios.Velocity(car).X = speed; car.Step(dt, default, wake); }
        float inside = Downforce(car);
        float[] after = new float[1500];
        for (int i = 0; i < after.Length; i++) { AeroScenarios.Velocity(car).X = speed; car.Step(dt, default, AeroWake.CleanAir); after[i] = Downforce(car); }
        float gain = after[^1] - inside, first = (after[0] - inside) / gain, atTau = (after[(int)(length / speed / dt) - 1] - inside) / gain;
        Require(gain > 0f && first < .08f, $"l'appui saute de {first:P1} de son retour au premier pas hors du sillage");
        Require(atTau is > .55f and < .72f, $"après la distance L hors du sillage, le retour doit valoir 1 − 1/e : {atTau:P1}");
    }

    /// <summary>À l'arrêt et à basse vitesse : rien de non fini, le retard reste borné, la pression nulle donne un appui nul.</summary>
    public static void Standstill(VehicleSpecs specs)
    {
        VehicleSimulator car = new(new SimulationSetup(WithLag(specs, 3f), Flat));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), default);
        for (int i = 0; i < 800; i++)
            car.Step(1f / 400f, default, i > 400 ? new AeroWake(1f, 1f, .2f, .2f, .2f) : AeroWake.CleanAir);
        float rest = Downforce(car);
        Require(float.IsFinite(rest) && MathF.Abs(rest) < 1f, $"appui à l'arrêt : {rest} N");
        float speed = 5f;
        for (int i = 0; i < 800; i++)
        {
            AeroScenarios.Velocity(car).X = speed;
            car.Step(1f / 400f, default, AeroWake.CleanAir);
        }
        Require(float.IsFinite(Downforce(car)) && Downforce(car) > 0f, "appui à 5 m/s fini et positif");
    }

    /// <summary>L'état du retard est dans l'instantané : restauré, il redonne les mêmes appuis au bit près.</summary>
    public static void Snapshot(VehicleSpecs specs)
    {
        const float speed = 70f, dt = 1f / 1000f;
        VehicleSimulator car = new(new SimulationSetup(WithLag(specs, 3f), Flat));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new(speed, 0f, 0f));
        AeroWake wake = new(1f, 1f, .3f, .3f, .3f);
        for (int i = 0; i < 400; i++) { AeroScenarios.Velocity(car).X = speed; car.Step(dt, default, i < 300 ? AeroWake.CleanAir : wake); }
        byte[] state = new byte[car.StateSizeBytes];
        car.SaveState(state);
        float[] reference = new float[120];
        for (int i = 0; i < reference.Length; i++) { AeroScenarios.Velocity(car).X = speed; car.Step(dt, default, wake); reference[i] = Downforce(car); }
        car.LoadState(state);
        for (int i = 0; i < reference.Length; i++)
        {
            AeroScenarios.Velocity(car).X = speed;
            car.Step(dt, default, wake);
            Require(BitConverter.SingleToInt32Bits(Downforce(car)) == BitConverter.SingleToInt32Bits(reference[i]), $"appui différent au pas {i} après restauration");
        }
    }

    /// <summary>Un coup de hauteur à grande vitesse s'éteint : le retard n'entretient aucune oscillation couplant appui et hauteur de caisse.</summary>
    public static void NoSustainedOscillation(VehicleSpecs specs, float lengthMeters, float speed)
    {
        const float dt = 1f / 1000f;
        VehicleSimulator car = new(new SimulationSetup(WithLag(specs, lengthMeters), Flat));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new(speed, 0f, 0f));
        for (int i = 0; i < 3000; i++) { AeroScenarios.Velocity(car).X = speed; car.Step(dt, default, AeroWake.CleanAir); }
        float rest = Downforce(car);
        Vector3 center = AeroScenarios.Center(car);
        AeroScenarios.Center(car) = center + Vector3.UnitZ * .004f; // pompage : 4 mm de hauteur de caisse en plus
        float[] early = new float[1000], late = new float[1000];
        for (int i = 0; i < 6000; i++)
        {
            AeroScenarios.Velocity(car).X = speed;
            car.Step(dt, default, AeroWake.CleanAir);
            if (i < 1000) early[i] = Downforce(car);
            else if (i >= 5000) late[i - 5000] = Downforce(car);
        }
        float earlySwing = early.Max() - early.Min(), lateSwing = late.Max() - late.Min();
        Require(earlySwing > 10f, $"le coup de hauteur doit se voir : {earlySwing:F1} N");
        Require(lateSwing < .25f * earlySwing, $"oscillation entretenue à {speed * 3.6f:F0} km/h : {earlySwing:F1} N puis {lateSwing:F1} N");
        Console.WriteLine($"  coup de 4 mm à {speed * 3.6f:F0} km/h, L {lengthMeters} m : excursion d'appui {earlySwing:F0} N puis {lateSwing:F1} N sur 1 s à t = 5 s");
    }

    /// <summary>Les quatre voitures déclarent un retard dans leur manifeste (estimation, 2 à 5 m).</summary>
    public static void Manifests(Func<string, VehicleSpecs> specs)
    {
        foreach (string id in new[] { "2024_porsche_992_gt3_r", "mercedes_amg_gt3", "porsche_992_gt3_cup", "indycar_2026_road" })
        {
            float length = specs(id).Aerodynamics!.AeroMap!.FlowLagLengthMeters;
            Require(length is >= 2f and <= 5f, $"{id} : flowLagLengthMeters {length}");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
