using RacingGame.Physics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using RacingGame.Frontend;
using RacingGame.Frontend.Settings;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Hosting;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Scénarios de réception du plan 113 (contrat-scenarios.md) : plot et panneau réels de Sebring, voiture lancée droit sur leur centre.</summary>
public static class BordDePisteScenarios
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

    /// <summary>Vraie voiture sur sol plat : un plot dans l'axe d'une roue avant est percuté, un plot hors de la roue reste en place.</summary>
    public static void PlotPercuteParRoue(string stageDirectory, VehicleSpecs specs)
    {
        float halfTrack = specs.FrontTrackMeters * .5f, tire = (specs.TireWidthMeters ?? specs.FrontWheelRadiusMeters * .64f) * .5f;
        float inWheel = Displacement(halfTrack), inOtherWheel = Displacement(-halfTrack);
        float beside = Displacement(halfTrack + tire + .45f);
        Console.WriteLine(FormattableString.Invariant(
            $"  plot à ±{halfTrack:F2} m de l'axe : déplacé de {inWheel:F2} / {inOtherWheel:F2} m ; hors roue : {beside:F2} m"));
        Check(inWheel > 1 && inOtherWheel > 1, "PlotPercuteParRoue : une roue traverse le plot");
        Check(beside == 0, "PlotPercuteParRoue : contact à côté de la roue");

        float Displacement(float lateral)
        {
            MobileObjectDefinition cone = Load(stageDirectory, "sebring-cone-490", new(8, lateral, .318842f));
            using PhysicsSession session = new(new VehicleSimulator(new SimulationSetup(specs, Terrain)),
                new AdversairesScenarios.ConstantDriver(new DriverInputs { RequestedGear = 1, Throttle = 1f }));
            session.ConfigureMobileObjects([cone], Terrain);
            session.Reset(new(new(0, 0, specs.CenterOfMassHeightMeters), Quaternion.Identity));
            Vector3 start = session.MobileObjects[0].PositionMeters;
            float travelled = 0;
            for (int i = 0; i < 20 * session.Rate.FrequencyHz && travelled < 15; i++)
                travelled = session.Advance().Vehicle.State.PositionMeters.X;
            Check(travelled >= 15, FormattableString.Invariant($"PlotPercuteParRoue : la voiture n'a parcouru que {travelled:F1} m"));
            return Vector3.Distance(start, session.MobileObjects[0].PositionMeters);
        }
    }

    /// <summary>Un réglage absent d'un fichier ancien garde son défaut (le désérialiseur généré ignore les initialiseurs des propriétés init).</summary>
    public static void ReglageAbsentActif()
    {
        string userData = Directory.CreateTempSubdirectory("rg-reglage-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(userData, SimulationSettings.FileName), """{"frequencyHz":1000}""");
            SimulationSettings read = SimulationSettings.Load(userData);
            Check(read.TracksidePhysics && read.TireBarriers, $"ReglageAbsentActif : bord de piste {read.TracksidePhysics}, barrières {read.TireBarriers}");
            Check(read.HighPriority == SimulationSettings.Default.HighPriority && read.MaxCatchUpBatches == SimulationSettings.Default.MaxCatchUpBatches,
                $"ReglageAbsentActif : priorité {read.HighPriority}, rattrapage {read.MaxCatchUpBatches}");
        }
        finally { Directory.Delete(userData, true); }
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

    /// <summary>Panneau cassé à grande vitesse : 1 à 16 débris dans la trame de la casse, aucun avant le premier contact.</summary>
    public static void DebrisCasse(string stageDirectory)
    {
        MobileObjectDefinition board = Load(stageDirectory, "sebring-board-590", new(0, 0, 1.035f));
        (MobileObjectScenarios.Particle car, PhysicsSession session) = Setup(board, 22.22f);
        using (session)
        {
            EngineCoordinates coordinates = new(EngineAxes.Godot);
            HostBuffers buffers = new(16, 0, 0, HostBufferLimits.ParticleSpawnCapacity, tracksideCapacity: session.MobileObjects.Length);
            ParticlePublisher publisher = new();
            publisher.ConfigureTrackside(session.MobileObjects.Length);
            FrameView[] view = new FrameView[1];
            int hz = session.Rate.FrequencyHz, contact = -1, broke = -1, debrisAtBreak = -1;
            for (int i = 0; i < 2 * hz && broke < 0; i++)
            {
                PublishedStep step = session.Advance();
                if (contact < 0 && car.TotalImpulse != default) contact = i;
                buffers.PublishTrackside(in step, coordinates);
                publisher.Publish(in view[0], coordinates, buffers);
                int debris = 0, wrong = 0;
                foreach (ParticleSpawnView p in buffers.ParticleSpawns)
                    if (p.Kind == (byte)ParticleKind.Debris) { debris++; if (p.Car != 255) wrong++; }
                Check(wrong == 0, "DebrisCasse : débris avec Car != 255");
                if (session.MobileObjects[0].Broken) { broke = i; debrisAtBreak = debris; }
                else Check(debris == 0, $"DebrisCasse : {debris} débris à la trame {i} avant la casse (contact {(contact < 0 ? "non" : contact.ToString())})");
            }
            Check(contact >= 0 && broke >= 0, "DebrisCasse : ni contact ni casse");
            Check(debrisAtBreak is >= 1 and <= 16, $"DebrisCasse : {debrisAtBreak} débris dans la trame de la casse (attendu 1 à 16)");
            Console.WriteLine($"  débris à la casse : {debrisAtBreak}");
        }
    }

    /// <summary>Empreinte des <c>ParticleSpawns</c> de Sebring option coupée (5 s, 60 images/s), calculée sur l'arbre avant le plan.</summary>
    private const string ReferenceParticuleSansObjet = "655A3EF0465A9F30FDDF25F4DDE0C19A05C6F9069B83961800C1944165955273";

    /// <summary>Sebring option coupée : aucune particule débris, publication des autres particules inchangée au bit.</summary>
    public static void DebrisAbsentSansObjet()
    {
        string clientRoot = Path.Combine(FrameViewLeaves.Repository(), "content");
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-debris-"));
        Directory.CreateDirectory(userData);
        try
        {
            Check(new SimulationSettings { TracksidePhysics = false }.Save(userData), "DebrisAbsentSansObjet : réglages non écrits");
            SteppedHost pace = new();
            DriverInputs[] script = new DriverInputs[20_000];
            for (int i = 0; i < script.Length; i++) script[i] = new DriverInputs { RequestedGear = 1, Throttle = 1f, RestartEngine = i < 500, SteeringWheelAngleRad = i < 2500 ? 0f : .6f };
            GameHost host = GameHost.Create(new HostOptions
            {
                LoopOptions = pace.LoopOptions,
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
                VehicleId = "2024_porsche_992_gt3_r",
                StageId = "sebring",
                WindowHandle = 0,
                DriverOverride = new ScriptedDriver(script),
            });
            try
            {
                using SteppedHost running = pace.Start(host);
                FrameView view = default;
                const double frame = 1d / 60d;
                using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                int total = 0, debris = 0;
                for (int i = 0; i < 5 * 60; i++)
                {
                    host.Tick(frame, ref view);
                    pace.Advance(frame);
                    ReadOnlySpan<ParticleSpawnView> spawns = host.Buffers.ParticleSpawns;
                    total += spawns.Length;
                    foreach (ParticleSpawnView p in spawns) if (p.Kind == (byte)ParticleKind.Debris) debris++;
                    hash.AppendData(BitConverter.GetBytes(spawns.Length));
                    hash.AppendData(MemoryMarshal.AsBytes(spawns));
                }
                string value = Convert.ToHexString(hash.GetHashAndReset());
                Console.WriteLine($"  particules {total}, débris {debris}, empreinte {value}");
                Check(debris == 0, $"DebrisAbsentSansObjet : {debris} particules Debris");
                Check(value == ReferenceParticuleSansObjet, $"DebrisAbsentSansObjet : empreinte {value} différente de la référence {ReferenceParticuleSansObjet}");
            }
            finally { host.Dispose(); }
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
        }
    }
}
