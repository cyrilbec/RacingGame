using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>
/// Passages de la GT3 Cup comparés à la « Porsche 911 GT3 Cup (992) » de keir.is, un point toutes les 12 ms : relevés du portage du site,
/// vérifié échantillon par échantillon (commit 16597596).
/// La référence ne sert qu'ici : le jeu ne règle que des actionneurs et des grandeurs physiques, le régime en découle.
/// </summary>
public sealed class PassagesDeReferenceTests(ITestOutputHelper sortie)
{
    private const float Dt = .001f;
    private const int PasMs = 12;

    /// <param name="Regime">tr/min</param>
    /// <param name="Gaz">ouverture du papillon, en centièmes</param>
    /// <param name="Embrayage">part de la capacité de l'embrayage, en centièmes</param>
    /// <param name="Tolerance">écart efficace admis sur le régime : pneus et couple du jeu, que le site n'a pas (tr/min)</param>
    private sealed record Passage(int De, int Vers, float Depart, float Pedale, float Frein, float Tolerance, int[] Regime, int[] Gaz, int[] Embrayage);

    private static readonly Passage[] Passages =
    [
        new(2, 3, 8300f, 1f, 0f, 115f,
            [8279, 8277, 8248, 8159, 8044, 7965, 7966, 7924, 7764, 7496, 7127, 6751, 6411, 6264, 6341, 6584, 6803, 6899, 6811, 6671, 6519, 6512, 6606, 6738, 6795, 6820, 6754, 6708, 6656, 6690, 6741, 6805, 6830],
            [93, 34, 13, 5, 2, 20, 37, 50, 61, 69, 76, 81, 85, 88, 91, 93, 94, 96, 96, 97, 98, 98, 99, 99, 99, 99, 99, 100, 100, 100, 100, 100, 100],
            [72, 0, 0, 0, 0, 0, 4, 21, 40, 57, 70, 79, 86, 90, 94, 96, 97, 98, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100]),
        new(3, 4, 8300f, 1f, 0f, 105f,
            [8286, 8296, 8271, 8183, 8068, 8013, 8025, 7999, 7840, 7588, 7226, 6823, 6528, 6495, 6713, 6911, 6963, 6848, 6683, 6669, 6735, 6867, 6886, 6845, 6794, 6760, 6804, 6824, 6880, 6870, 6828, 6835, 6845],
            [93, 34, 13, 5, 4, 24, 40, 53, 63, 71, 77, 82, 86, 89, 91, 93, 95, 96, 97, 97, 98, 98, 99, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100],
            [72, 0, 0, 0, 0, 0, 4, 21, 40, 57, 70, 79, 86, 90, 94, 96, 97, 98, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100]),
        new(4, 5, 8300f, 1f, 0f, 100f,
            [8279, 8274, 8247, 8161, 8043, 7993, 8017, 7987, 7840, 7573, 7231, 6844, 6708, 6837, 7062, 7085, 6932, 6824, 6887, 6997, 7031, 6941, 6871, 6928, 7002, 7000, 6958, 6946, 6947, 6967, 7008, 7013, 6954],
            [93, 34, 13, 5, 4, 24, 40, 53, 63, 71, 77, 82, 86, 89, 91, 93, 95, 96, 97, 97, 98, 98, 99, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100],
            [72, 0, 0, 0, 0, 0, 4, 21, 40, 57, 70, 79, 86, 90, 94, 96, 97, 98, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100]),
        new(5, 4, 6430f, 0f, .3f, 145f,
            [6451, 6494, 6504, 6578, 6724, 6882, 7106, 7326, 7542, 7712, 7794, 7713, 7509, 7364, 7284, 7417, 7635, 7723, 7631, 7518, 7407, 7305, 7333, 7462, 7553, 7522, 7413, 7313, 7295, 7356, 7418, 7417, 7354],
            [2, 23, 39, 52, 62, 70, 77, 80, 78, 56, 30, 11, 4, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            [72, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 21, 40, 57, 70, 79, 86, 90, 94, 96, 97, 98, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100, 100]),
        new(4, 3, 6430f, 0f, .3f, 180f,
            [6461, 6508, 6520, 6616, 6748, 6932, 7131, 7341, 7566, 7774, 7922, 7883, 7738, 7607, 7502, 7486, 7622, 7796, 7889, 7847, 7729, 7615, 7503, 7455, 7510, 7610, 7678, 7670, 7591, 7490, 7423, 7415, 7455],
            [2, 23, 39, 52, 62, 70, 77, 82, 86, 73, 41, 15, 6, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            [72, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 21, 40, 57, 70, 79, 86, 90, 94, 96, 97, 98, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100, 100]),
        new(3, 2, 6430f, 0f, .3f, 140f,
            [6456, 6504, 6514, 6583, 6711, 6885, 7074, 7298, 7532, 7761, 7961, 8110, 8137, 8053, 7907, 7773, 7662, 7590, 7645, 7782, 7929, 8021, 8019, 7927, 7808, 7692, 7580, 7523, 7541, 7609, 7687, 7736, 7732],
            [2, 23, 39, 52, 62, 70, 77, 82, 86, 87, 77, 60, 23, 8, 3, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            [72, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 10, 30, 48, 63, 74, 82, 88, 92, 95, 96, 98, 98, 99, 99, 99, 100, 100, 100, 100, 100, 100]),
        new(4, 3, 3500f, 0f, .3f, 245f,
            [3510, 3556, 3601, 3708, 3869, 4080, 4307, 4466, 4486, 4290, 4031, 3896, 3854, 3963, 4176, 4342, 4358, 4292, 4200, 4057, 3949, 3891, 3849, 3920, 4049, 4143, 4142, 4079, 4018, 3959, 3899, 3840, 3792],
            [2, 23, 39, 52, 62, 65, 52, 33, 12, 4, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            [72, 0, 0, 0, 0, 0, 0, 1, 14, 34, 52, 66, 77, 84, 89, 93, 95, 97, 98, 98, 99, 99, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100]),
        new(3, 2, 4500f, 0f, .6f, 245f,
            [4510, 4565, 4595, 4705, 4859, 5089, 5374, 5657, 5800, 5851, 5736, 5491, 5212, 5020, 4944, 4931, 5057, 5244, 5398, 5451, 5388, 5311, 5184, 5024, 4887, 4807, 4737, 4713, 4775, 4875, 4958, 4980, 4930],
            [2, 23, 39, 52, 62, 70, 71, 59, 32, 15, 5, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            [72, 0, 0, 0, 0, 0, 0, 0, 0, 5, 23, 42, 59, 71, 80, 86, 91, 94, 96, 97, 98, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100, 100, 100]),
        new(4, 3, 5000f, 0f, .3f, 210f,
            [5021, 5078, 5118, 5228, 5412, 5621, 5884, 6146, 6366, 6441, 6312, 6016, 5749, 5645, 5659, 5872, 6120, 6240, 6179, 6085, 5929, 5782, 5696, 5634, 5707, 5859, 5979, 5990, 5908, 5823, 5739, 5656, 5600],
            [2, 23, 39, 52, 62, 70, 73, 73, 40, 18, 7, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            [72, 0, 0, 0, 0, 0, 0, 0, 0, 5, 23, 42, 59, 71, 80, 86, 91, 94, 96, 97, 98, 99, 99, 99, 100, 100, 100, 100, 100, 100, 100, 100, 100]),
    ];

    public static TheoryData<int> Numeros => [0, 1, 2, 3, 4, 5, 6, 7, 8];

    [Theory(DisplayName = "passages de la GT3 Cup : régime, gaz et embrayage suivent la référence")]
    [MemberData(nameof(Numeros))]
    public void Suit_la_reference(int numero)
    {
        Passage p = Passages[numero];
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest("porsche_992_gt3_cup")).Physics.ToVehicleSpecs();
        VehicleSimulator auto = AmenerAuDepart(specs, p);
        (double regime, double gaz, double embrayage) = (0, 0, 0);
        int[] regimes = new int[p.Regime.Length];
        float capacite = specs.ClutchDynamics!.StaticCapacityNm;
        for (int i = 0; i < p.Regime.Length; i++)
        {
            Avancer(auto, i == 0 ? 1 : PasMs, new DriverInputs { RequestedGear = p.Vers, Throttle = p.Pedale, Brake = p.Frein });
            PhysicsTelemetry t = auto.ReadTelemetry();
            regimes[i] = (int)t.EngineRpm;
            regime += Math.Pow(t.EngineRpm - p.Regime[i], 2);
            gaz += Math.Pow(100 * t.EngineThrottle01 - p.Gaz[i], 2);
            embrayage += Math.Pow(100 * t.Drivetrain.ClutchCapacityNm / capacite - p.Embrayage[i], 2);
        }
        (regime, gaz, embrayage) = (Efficace(regime), Efficace(gaz), Efficace(embrayage));
        sortie.WriteLine($"{p.De}→{p.Vers} : écart efficace {regime:F0} tr/min, gaz {gaz:F1} %, embrayage {embrayage:F1} %");
        Assert.True(regime <= p.Tolerance, $"régime à {regime:F0} tr/min de la référence");
        Assert.True(gaz <= 9, $"gaz à {gaz:F1} % de la référence");
        // Embrayage de 700 N·m contre 799 sur le site : il se referme un peu plus vite pour freiner autant le moteur.
        Assert.True(embrayage <= 11, $"embrayage à {embrayage:F1} % de la référence");

        if (p.Vers < p.De)
        {
            // Le coup de gaz seul, de la demande au papillon refermé : ensuite, le régime dépend des arbres et des pneus.
            int fin = Array.FindIndex(p.Gaz, 5, g => g < 10) + 1;
            double coup = Math.Sqrt(regimes.Take(fin).Select((r, i) => Math.Pow(r - p.Regime[i], 2)).Average());
            int pic = regimes.Take(fin + 2).Max() - p.Regime.Take(fin + 2).Max();
            sortie.WriteLine($"coup de gaz : écart efficace {coup:F0} tr/min sur {fin * PasMs} ms, maximum à {pic} tr/min près");
            Assert.True(coup <= 110, $"coup de gaz à {coup:F0} tr/min de la référence");
            // Le site décide à 60 Hz : une image de décalage vaut déjà une centaine de tours.
            Assert.InRange(pic, -130, 130);
        }

        // L'embrayage refermé, l'arbre se détend et le régime rebondit : c'est ce qui fait entendre la durée d'un passage.
        (double rebond, double attendu) = (Rebond(regimes), Rebond(p.Regime));
        sortie.WriteLine($"rebond {rebond:F0} tr/min, référence {attendu:F0}");
        // En descente, frein moteur seul : le glissement des pneus du jeu amortit davantage que les pneus rigides du site.
        Assert.InRange(rebond / attendu, p.Vers > p.De ? .5 : .33, 1.5);

        double Efficace(double somme) => Math.Sqrt(somme / p.Regime.Length);
    }

    /// <summary>Écart efficace du régime à sa droite moyenne, de 144 à 384 ms après la demande.</summary>
    private static double Rebond(int[] regime)
    {
        double[] y = [.. regime.Skip(12).Select(r => (double)r)];
        double milieu = (y.Length - 1) / 2.0, moyenne = y.Average();
        double pente = y.Select((r, i) => (i - milieu) * (r - moyenne)).Sum() / y.Select((_, i) => (i - milieu) * (i - milieu)).Sum();
        return Math.Sqrt(y.Select((r, i) => Math.Pow(r - moyenne - pente * (i - milieu), 2)).Average());
    }

    /// <summary>Accélère jusqu'au rapport de départ ; pour une descente, freine assez longtemps pour que les arbres se calment.</summary>
    private static VehicleSimulator AmenerAuDepart(VehicleSpecs specs, Passage p)
    {
        VehicleSimulator auto = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        auto.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity, 1));
        bool monte = p.Vers > p.De;
        int rapport = 1;
        for (int i = 0; i < 60000; i++)
        {
            PhysicsTelemetry t = auto.ReadTelemetry();
            bool pose = t.GearChange.EngagedGear == rapport && t.GearChange.Phase == GearShiftPhase.Idle;
            if (rapport == p.De && pose && t.EngineRpm >= (monte ? p.Depart : p.Depart + 1000f)) break;
            if (rapport < p.De && pose && t.EngineRpm > 8200f) rapport++;
            Avancer(auto, 1, new DriverInputs { RequestedGear = rapport, Throttle = rapport == 1 ? .7f : 1f });
        }
        // Le régime du moteur oscille avec les arbres : le départ d'une descente se juge à la vitesse de la voiture.
        float parMetre = specs.ForwardGearRatios![p.De - 1] * specs.FinalDriveRatio / specs.WheelRadiusMeters * 30f / MathF.PI;
        for (int i = 0; !monte && i < 9000 && auto.ReadTelemetry().SpeedMps * parMetre > p.Depart; i++)
            Avancer(auto, 1, new DriverInputs { RequestedGear = p.De, Brake = p.Frein });
        Assert.Equal(p.De, auto.ReadTelemetry().GearChange.EngagedGear);
        return auto;
    }

    private static void Avancer(VehicleSimulator auto, int pas, DriverInputs commandes)
    {
        for (int i = 0; i < pas; i++) auto.Advance(Dt, commandes);
    }
}
