using System.Numerics;
using System.Text.Json;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Hosting;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Scénarios de réception du plan 113 (contrat-scenarios.md) : plot et panneau réels de Sebring, voiture lancée droit sur leur centre.</summary>
internal static class BordDePisteScenarios
{
    private static readonly FlatTrack Terrain = new(SurfaceType.TarmacDry);
    private static readonly IDriverCommandSource Neutral = new AdversairesScenarios.ConstantDriver(default);
    private const float Gravity = 9.81f;
    private const float CarRadius = .1f;

    private static void Check(bool value, string why)
    { if (!value) throw new InvalidOperationException(why); }

    /// <summary>Profil lu dans la sortie réelle de Sebring, replacé au point voulu.</summary>
    private static MobileObjectDefinition Load(string stageDirectory, string id, Vector3 position)
    {
        Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
        using Stream source = Open("obstacles.json");
        StageSolid[] originals = JsonSerializer.Deserialize(source, SessionJsonContext.Stage.StageSolidArray)!;
        TireBarrierManifest.Result manifest = TireBarrierManifest.Load(Open, originals);
        Check(manifest.Diagnostics.Length == 0, string.Join("; ", manifest.Diagnostics));
        MobileObjectDefinition d = manifest.Mobiles.Single(x => x.Id == id);
        return new(d.Id, position, Vector3.UnitX, Vector3.UnitZ, d.HalfSizeMeters, d.MassKg, d.InertiaKgM2, d.GroundFriction,
            d.Restitution, d.SleepSpeedMps, d.SleepAngularRadPerSec, d.SleepSeconds, d.RollingResistance,
            d.BreakForceNewtons, d.BreakWindowSeconds, d.Pieces, d.VisualBindings, d.VisualOriginOffsetMeters);
    }

    /// <summary>Voiture et objet posés au sol, la voiture à <paramref name="gap"/> m du premier contact.</summary>
    private static (MobileObjectScenarios.Particle Car, PhysicsSession Session) Setup(MobileObjectDefinition def, float speed, float gap = .3f)
    {
        MobileObjectScenarios.Particle car = new();
        PhysicsSession session = new(car, Neutral);
        session.ConfigureMobileObjects([def], Terrain);
        session.Reset(new(new(def.PositionMeters.X - def.HalfSizeMeters.X - CarRadius - gap, def.PositionMeters.Y, def.PositionMeters.Z), Quaternion.Identity));
        car.Velocity = new(speed, 0, 0);
        return (car, session);
    }

    public static void ConeProjete(string stageDirectory)
    {
        const float v = 13.89f;
        MobileObjectDefinition cone = Load(stageDirectory, "sebring-cone-490", new(0, 0, .318842f));
        (MobileObjectScenarios.Particle car, PhysicsSession session) = Setup(cone, v);
        using (session)
        {
            int hz = session.Rate.FrequencyHz;
            Vector3 start = session.MobileObjects[0].PositionMeters;
            int contact = -1;
            for (int i = 0; i < 2 * hz && contact < 0; i++)
            { session.Advance(); if (car.TotalImpulse != default) contact = i; }
            Check(contact >= 0, "ConeProjete : aucun contact");
            float vc = 0, carSpeedAtContact = car.Velocity.X, carSpeed05 = 0;
            for (int i = 0; i < (int)(.5f * hz); i++)
            {
                session.Advance();
                if (i < (int)(.2f * hz))
                { Vector3 w = session.MobileObjects[0].VelocityMps; vc = MathF.Max(vc, MathF.Sqrt(w.X * w.X + w.Y * w.Y)); }
            }
            carSpeed05 = car.Velocity.X;
            float loss = v - carSpeed05;
            car.Park();
            int slept = -1;
            for (int i = 0; i < 10 * hz && slept < 0; i++)
            { session.Advance(); if (session.MobileObjects[0].Sleeping) slept = i; }
            Vector3 end = session.MobileObjects[0].PositionMeters;
            if (slept < 0) Console.WriteLine(FormattableString.Invariant($"  plot non endormi : v {session.MobileObjects[0].VelocityMps.Length():F3} m/s, w {session.MobileObjects[0].AngularVelocityRadPerSec.Length():F3} rad/s, z {end.Z:F3}"));
            float d = MathF.Sqrt((end.X - start.X) * (end.X - start.X) + (end.Y - start.Y) * (end.Y - start.Y));
            float dMax = 1.2f * vc * vc / (2 * cone.GroundFriction * Gravity);
            Console.WriteLine(FormattableString.Invariant(
                $"  plot : v_c {vc:F2} m/s ({vc / v:F2}·v), perte voiture {loss:F3} m/s, distance {d:F2} m (max {dMax:F2}), endormi {(slept < 0 ? "non" : $"{.7f + slept / (float)hz:F2} s après contact")}"));
            Check(vc >= .8f * v && vc <= 2.2f * v, $"ConeProjete : v_c = {vc:F3} m/s hors [{.8f * v:F2} ; {2.2f * v:F2}]");
            Check(loss <= .3f, $"ConeProjete : perte de vitesse {loss:F3} m/s > 0,3");
            Check(slept >= 0, "ConeProjete : plot non endormi en 10 s");
            Check(d >= 2 && d <= dMax, $"ConeProjete : distance {d:F3} m hors [2 ; {dMax:F2}]");
        }
    }

    public static void PanneauIntactLent(string stageDirectory)
    {
        MobileObjectDefinition board = Load(stageDirectory, "sebring-board-590", new(0, 0, 1.035f));
        (MobileObjectScenarios.Particle car, PhysicsSession session) = Setup(board, 2.78f);
        using (session)
        {
            int hz = session.Rate.FrequencyHz;
            float peak = 0;
            for (int i = 0; i < 3 * hz; i++)
            {
                session.Advance();
                peak = MathF.Max(peak, session.MobileObjects[0].MeanForceNewtons);
                Check(!session.MobileObjects[0].Broken, $"PanneauIntactLent : cassé à {(i + 1) / (float)hz:F3} s (pic moyen {peak:F0} N, seuil {board.BreakForceNewtons:F0} N sur {board.BreakWindowSeconds * 1000:F0} ms)");
            }
            Console.WriteLine(FormattableString.Invariant($"  panneau lent : pic moyen {peak:F0} N, seuil {board.BreakForceNewtons:F0} N, intact sur 3 s"));
        }
    }

    public static void PanneauCasseRapide(string stageDirectory)
    {
        MobileObjectDefinition board = Load(stageDirectory, "sebring-board-590", new(0, 0, 1.035f));
        (MobileObjectScenarios.Particle car, PhysicsSession session) = Setup(board, 22.22f);
        using (session)
        {
            int hz = session.Rate.FrequencyHz;
            int contact = -1, broke = -1;
            for (int i = 0; i < 2 * hz && broke < 0; i++)
            {
                session.Advance();
                if (contact < 0 && car.TotalImpulse != default) contact = i;
                if (session.MobileObjects[0].Broken) broke = i;
            }
            Check(contact >= 0, "PanneauCasseRapide : aucun contact");
            Check(broke >= 0, "PanneauCasseRapide : panneau non cassé");
            float delay = (broke - contact) / (float)hz;
            Check(delay <= .1f, $"PanneauCasseRapide : bit cassé {delay * 1000:F1} ms après le contact (> 100 ms)");
            int active = 0;
            for (int i = 1; i < session.MobileObjects.Length; i++) if (session.MobileObjects[i].Active) active++;
            Check(active == board.Pieces.Length, $"PanneauCasseRapide : {active} morceaux actifs pour {board.Pieces.Length} pièces");
            car.Park();
            int asleep = -1;
            for (int i = 0; i < 15 * hz && asleep < 0; i++)
            {
                session.Advance();
                bool all = true;
                for (int p = 1; p < session.MobileObjects.Length; p++) all &= session.MobileObjects[p].Sleeping;
                if (all) asleep = i;
            }
            if (asleep < 0)
                for (int p = 1; p < session.MobileObjects.Length; p++)
                    Console.WriteLine(FormattableString.Invariant($"  morceau {p} : v {session.MobileObjects[p].VelocityMps.Length():F3} m/s, w {session.MobileObjects[p].AngularVelocityRadPerSec.Length():F3} rad/s, endormi {session.MobileObjects[p].Sleeping}"));
            Check(asleep >= 0, "PanneauCasseRapide : morceaux non endormis en 15 s");
            Console.WriteLine(FormattableString.Invariant(
                $"  panneau rapide : casse {delay * 1000:F1} ms après contact, {active} morceaux actifs, tous endormis {asleep / (float)hz:F2} s après la casse"));
        }
    }

    /// <summary>Sebring option coupée : empreinte identique, au bit, à la même session sans manifeste.</summary>
    public static void OptionCoupee(string stageDirectory, VehicleConfiguration configuration, VehicleSpecs specs)
    {
        Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
        Stream WithoutManifest(string file) => file == "trackside_physics.json" ? throw new FileNotFoundException(file) : Open(file);
        StagePackage package = StagePackage.Read(Open);
        string Run(StageSetup stage)
        {
            SimulationRate rate = new(SimulationRate.DefaultFrequencyHz);
            DriverInputs throttle = new() { Throttle = 1f };
            ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, rate,
                DriverOverride: new AdversairesScenarios.ConstantDriver(throttle)));
            using PhysicsSession session = composed.Session;
            using SolverFingerprintScenarios.BitHasher hasher = new();
            session.Reset(composed.Spawn);
            for (int i = 0; i < 20 * rate.FrequencyHz; i++) { VehicleFrame frame = session.Advance().Vehicle; hasher.Frame(in frame); }
            return hasher.Finish();
        }
        StageSetup off = package.Load(Open, tracksidePhysics: false);
        Check(off.MobileObjects.Length == 0 && off.TireBarriers.Length == 0 && off.TracksideDiagnostics.Length == 0, "OptionCoupee : option coupée mais mobiles, barrières ou diagnostics présents");
        string coupee = Run(off), sansManifeste = Run(package.Load(WithoutManifest));
        Console.WriteLine($"  empreinte option coupée {coupee[..16]}, sans manifeste {sansManifeste[..16]}");
        Check(coupee == sansManifeste, "OptionCoupee : empreinte différente de la session sans manifeste");
    }
}
