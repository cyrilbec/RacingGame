using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Pendant une montée et une descente de rapport, le son entend la physique et rien d'autre (voir <c>SonSansTricheTests</c>).</summary>
public sealed class SonSuitLaPhysiqueTests
{
    private const int Steps = 1000, Rate = 48000;
    private const float Dt = 1f / Steps, RpmPerRad = 60f / (2f * MathF.PI);

    public static TheoryData<string> Cars() => ["porsche_992_gt3_cup", "2024_porsche_992_gt3_r", "mercedes_amg_gt3", "indycar_2026_road"];

    [Theory(DisplayName = "son et physique : pendant un passage, le régime entendu est l'intégrale des couples du moteur et de l'embrayage")]
    [MemberData(nameof(Cars))]
    public void Le_regime_est_l_integrale_des_couples(string id)
    {
        // Couple moyen : les allumages ajoutent une ondulation que la télémétrie ne publie pas.
        VehicleSpecs specs = Fiche(id) with { EngineCylinders = null };
        float reponse = Dt / specs.EngineDynamics!.InertiaKgM2;
        float avant = 0f, pire = 0f, mini = float.MaxValue, maxi = 0f;
        Passages(specs, (auto, premier) =>
        {
            PhysicsTelemetry t = auto.ReadTelemetry();
            if (!premier)
            {
                float attendu = avant + (t.Engine.NetTorqueNm - t.Drivetrain.ClutchTorqueNm) * reponse * RpmPerRad;
                pire = MathF.Max(pire, MathF.Abs(t.EngineRpm - attendu));
                (mini, maxi) = (MathF.Min(mini, t.EngineRpm), MathF.Max(maxi, t.EngineRpm));
            }
            avant = t.EngineRpm;
        });
        Assert.True(maxi - mini > 1000f, "le régime n'a pas bougé : aucun passage mesuré");
        Assert.True(pire < .5f, $"régime déplacé de {pire:F2} tr/min en un pas sans couple qui l'explique");
    }

    [Theory(DisplayName = "son et physique : l'échantillon du son est l'état du solveur, au bit près, à chaque pas d'un passage")]
    [MemberData(nameof(Cars))]
    public void L_echantillon_est_l_etat_du_solveur(string id)
    {
        int pas = 0;
        Passages(Fiche(id), (auto, _) =>
        {
            PhysicsTelemetry t = auto.ReadTelemetry();
            auto.ReadDriveline(out DrivelineSample s);
            Assert.Equal(t.EngineRpm, s.EngineRpm);
            Assert.Equal(t.EngineThrottle01, s.Throttle01);
            Assert.Equal(t.Drivetrain.TransmissionInputRpm, s.InputRpm);
            Assert.Equal(t.GearChange.EngagedGear, s.Gear);
            pas++;
        });
        Assert.True(pas > 500);
    }

    [Fact(DisplayName = "son et physique : entre deux pas, le son n'entend qu'une valeur comprise entre les deux")]
    public void Le_son_n_ajoute_rien_entre_deux_pas()
    {
        List<DrivelineSample> pas = [];
        Passages(Fiche("porsche_992_gt3_cup"), (auto, _) => { auto.ReadDriveline(out DrivelineSample s); pas.Add(s); });
        DrivelineQueue file = new(Steps);
        DrivelineFeed lu = new(Rate);
        lu.Attach(file);
        (int ecrits, int k, int verifies) = (0, 0, 0);
        const int bloc = 480;
        for (int b = 0; ecrits < pas.Count; b++)
        {
            for (int voulu = Math.Min(pas.Count, (b + 3) * bloc * Steps / Rate); ecrits < voulu; ecrits++) file.TryWrite(pas[ecrits]);
            lu.BeginBlock(bloc);
            for (int i = 0; i < bloc; i++)
            {
                lu.Next();
                if (!lu.Live || lu.Rpm == 0) continue;
                int depart = k;
                while (k < ecrits && !Entre(pas[Math.Max(0, k - 1)], pas[k], lu)) k++;
                Assert.True(k < ecrits, $"régime {lu.Rpm:F1}, gaz {lu.Throttle01:F3} : entre aucun des pas qui suivent le n° {depart}");
                verifies++;
            }
        }
        Assert.True(verifies > Rate / 2, $"{verifies} échantillons vérifiés");

        static bool Entre(in DrivelineSample a, in DrivelineSample b, DrivelineFeed lu) =>
            Dans(a.EngineRpm, b.EngineRpm, lu.Rpm, .01) && Dans(a.Throttle01, b.Throttle01, lu.Throttle01, 1e-5) &&
            Dans(a.Combustion01, b.Combustion01, lu.Combustion01, 1e-5) && Dans(a.ShaftTorqueNm, b.ShaftTorqueNm, lu.ShaftTorqueNm, .01) &&
            Dans(a.InputRpm, b.InputRpm, lu.InputRpm, .01);
        static bool Dans(double a, double b, double x, double marge) => x >= Math.Min(a, b) - marge && x <= Math.Max(a, b) + marge;
    }

    [Theory(DisplayName = "son et physique : les allumages entendus sont aux angles de ceux que la physique calcule")]
    [MemberData(nameof(Cars))]
    public void Les_allumages_sont_ceux_de_la_physique(string id)
    {
        VehiclePackageDefinition fiche = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id));
        EngineCylindersSpecs cylindres = fiche.Physics.ToVehicleSpecs().EngineCylinders!;
        float[] physique = cylindres.FiringAnglesDeg ?? [.. Enumerable.Range(0, cylindres.Count).Select(c => 720f * c / cylindres.Count)];
        Assert.Equal(physique.Select(a => (double)a), AudioProfile.FromVehicle(fiche.Audio).PipeEngine!.Firing.Select(f => f.Angle).Order());
    }

    [Fact(DisplayName = "son et physique : la machine électrique ne s'entend que lorsque l'hybride travaille")]
    public void Le_sifflement_electrique_suit_l_hybride()
    {
        VehicleSpecs specs = Fiche("indycar_2026_road");
        float Couple(bool pousse)
        {
            VehicleSimulator auto = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
            auto.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity, 1));
            for (int i = 0; i < 1000; i++) auto.Advance(Dt, new DriverInputs { RequestedGear = 1, Throttle = 1f, HybridDeploy = pousse });
            auto.ReadDriveline(out DrivelineSample s);
            return s.HybridTorque01;
        }
        Assert.Equal(0f, Couple(false));
        Assert.InRange(Couple(true), .5f, 1f);

        double Ecart(double couple)
        {
            double[] avec = Entendre(1, couple), sans = Entendre(0, couple);
            return avec.Zip(sans, (a, b) => Math.Abs(a - b)).Max();
        }
        Assert.Equal(0, Ecart(0));
        Assert.True(Ecart(1) > 1e-3, "la machine électrique reste muette alors qu'elle pousse");

        static double[] Entendre(double niveau, double couple)
        {
            PipeEngine moteur = new(new PipeEngineSpec { ElectricWhine = niveau, Pops = 0, Wind = 0 }, Rate);
            moteur.Follow(new Tenu(couple));
            float[][] sorties = [.. Enumerable.Range(0, 5).Select(_ => new float[PipeEngine.BlockSize])];
            List<double> son = [];
            for (int b = 0; b < 100; b++)
            {
                moteur.Process(sorties[0], sorties[1], sorties[2], sorties[3], sorties[4]);
                son.AddRange(sorties[0].Select(x => (double)x));
            }
            return [.. son];
        }
    }

    /// <summary>Pleine charge à régime tenu, avec un couple de l'hybride donné.</summary>
    private sealed class Tenu : PipeDrive
    {
        public Tenu(double hybride) => (Rpm, InputRpm, Combustion01, Throttle01, Gear, Hybrid01, Running) = (5000, 5000, 1, 1, 1, hybride, true);

        public override void Next() { }
    }

    private static VehicleSpecs Fiche(string id) => VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id)).Physics.ToVehicleSpecs();

    /// <summary>Lance la voiture en troisième, monte en quatrième gaz ouverts, puis redescend au frein ; <paramref name="mesure"/> suit les deux passages.</summary>
    private static void Passages(VehicleSpecs specs, Action<VehicleSimulator, bool> mesure)
    {
        VehicleSimulator auto = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        auto.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity, 1));
        int rapport = 1;
        for (int i = 0; i < 40000; i++)
        {
            PhysicsTelemetry t = auto.ReadTelemetry();
            bool haut = t.GearChange.EngagedGear == rapport && t.GearChange.Phase == GearShiftPhase.Idle && t.EngineRpm > .92f * specs.EngineRedlineRpm;
            if (haut && rapport == 3) break;
            if (haut) rapport++;
            auto.Advance(Dt, new DriverInputs { RequestedGear = rapport, Throttle = rapport == 1 ? .6f : 1f });
        }
        Assert.Equal(3, auto.ReadTelemetry().GearChange.EngagedGear);
        Suivre(400, new DriverInputs { RequestedGear = 4, Throttle = 1f });
        for (int i = 0; i < 20000 && auto.ReadTelemetry().EngineRpm > .65f * specs.EngineRedlineRpm; i++)
            auto.Advance(Dt, new DriverInputs { RequestedGear = 4, Brake = .2f });
        Suivre(400, new DriverInputs { RequestedGear = 3, Brake = .2f });
        Assert.Equal(3, auto.ReadTelemetry().GearChange.EngagedGear);

        void Suivre(int pas, DriverInputs commandes)
        {
            for (int i = 0; i < pas; i++)
            {
                auto.Advance(Dt, commandes);
                mesure(auto, i == 0);
            }
        }
    }
}
