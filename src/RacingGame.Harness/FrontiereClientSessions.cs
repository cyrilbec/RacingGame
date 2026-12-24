using RacingGame.Physics;
using RacingGame.Harness;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.AI;
using RacingGame.Controls;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

/// <summary>
/// Sessions factices de « frontière : champs consommés » : chacune est un <see cref="GameHost"/> propre, joué par <see cref="ProbeClient"/> ;
/// un état se provoque par l'entrée du pilote, les commandes du client, les réglages ou un rejeu enregistré, jamais par une écriture
/// dans l'hôte. Une session est jouée une fois par processus (cache par script).
/// </summary>
public static partial class FrontiereClientScenarios
{
    /// <summary>Sessions factices : le script de base (10 s sous la pluie), puis une session par état que le script de base ne provoque pas.</summary>
    public enum ProbeScript { Base, Replay, Lap, Crash, Heat, Fault, Camera, Hot, Controls, Rain, SeasonAutumn, SeasonSpring, Powertrain, Race }

    public sealed record Played(ProbeScript Script, ProbeClient Client, byte[] Written, long TickAllocation, long ReadAllocation, float Settings, TimeSpan Elapsed);

    public static readonly Dictionary<ProbeScript, Played> Sessions = [];

    /// <summary>Une image : rend faux pour arrêter la session avant d'avoir joué toutes ses images.</summary>
    public delegate bool FrameStep(GameHost host, int frame, in FrameView last);

    public static Played Play(ProbeScript script)
    {
        if (Sessions.TryGetValue(script, out Played? known)) return known;
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-probe-"));
        Directory.CreateDirectory(userData);
        InfoTimingBench timer = InfoTimingBench.Start();
        try
        {
            Played played = script switch
            {
                ProbeScript.Base => RunBase(clientRoot, userData),
                ProbeScript.Replay => RunReplay(clientRoot, userData),
                ProbeScript.Lap => RunLap(clientRoot, userData),
                ProbeScript.Crash => RunCrash(clientRoot, userData),
                ProbeScript.Heat => RunHeat(clientRoot, userData),
                ProbeScript.Fault => RunFault(clientRoot, userData),
                ProbeScript.Camera => RunCamera(clientRoot, userData),
                ProbeScript.Hot => RunHot(clientRoot, userData),
                ProbeScript.Controls => RunControls(clientRoot, userData),
                ProbeScript.Rain => RunRain(clientRoot, userData),
                ProbeScript.SeasonAutumn => RunSeason(ProbeScript.SeasonAutumn, clientRoot, userData, new DateOnly(2026, 10, 12)),
                ProbeScript.SeasonSpring => RunSeason(ProbeScript.SeasonSpring, clientRoot, userData, new DateOnly(2026, 5, 25)),
                ProbeScript.Powertrain => RunPowertrain(clientRoot, userData),
                ProbeScript.Race => RunRace(clientRoot, userData),
                _ => throw new ArgumentOutOfRangeException(nameof(script)),
            };
            return Sessions[script] = played with { Elapsed = TimeSpan.FromSeconds(timer.Seconds) };
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Véhicule de test : celui du dépôt avec un turbo à antiretard et un groupe d'aérodynamique active (<c>testdata/vehicules/</c>).</summary>
    public const string TurboAeroId = "test_turbo_aero";

    public static HostOptions Options(string clientRoot, string userData, SteppedHost? pace, IDriverCommandSource? driver, string vehicleId = VehicleId) => new()
    {
        LoopOptions = pace?.LoopOptions,
        Content = new TestVehicleContent(clientRoot, userData),
        VehicleId = vehicleId,
        StageId = StageId,
        WindowHandle = 0,
        DriverOverride = driver,
        RubberLevel = .5f,
        Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
    };

    /// <summary>Cumul des images d'une session : OU de tous les octets de <see cref="FrameView"/> et allocations de <c>Tick</c> et de la lecture.</summary>
    public sealed class Recording
    {
        public readonly byte[] Written = new byte[Unsafe.SizeOf<FrameView>()];
        public long TickBytes, ReadBytes;
        public int Frames;

        public void Frame(GameHost host, ProbeClient client, ref FrameView view, double seconds)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            host.Tick(seconds, ref view);
            long middle = GC.GetAllocatedBytesForCurrentThread();
            client.Apply(in view, host.Buffers, host.Events);
            long after = GC.GetAllocatedBytesForCurrentThread();
            if (Frames >= 30) { TickBytes += middle - before; ReadBytes += after - middle; }
            Frames++;
            Accumulate(in view);
        }

        private void Accumulate(in FrameView view)
        {
            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in view, 1));
            int words = bytes.Length / 8;
            Span<ulong> target = MemoryMarshal.Cast<byte, ulong>(Written.AsSpan(0, words * 8));
            ReadOnlySpan<ulong> source = MemoryMarshal.Cast<byte, ulong>(bytes[..(words * 8)]);
            for (int i = 0; i < source.Length; i++) target[i] |= source[i];
            for (int i = words * 8; i < bytes.Length; i++) Written[i] |= bytes[i];
        }
    }

    /// <summary>Joue une session cadencée en temps virtuel : <paramref name="step"/> avant chaque image, <c>Tick</c>, lecture du client, avance du temps.</summary>
    public static Played Drive(ProbeScript script, HostOptions options, SteppedHost pace, int frames, Action<GameHost>? setup, FrameStep? step,
        Action<GameHost>? created = null)
    {
        using GameHost host = GameHost.Create(options);
        created?.Invoke(host);
        host.Compose();
        setup?.Invoke(host);
        ProbeClient client = new(host.Info);
        float settings = ProbeClient.ReadSettings(host.Settings);
        using SteppedHost running = pace.Start(host);
        Recording recording = new();
        FrameView view = default;
        for (int i = 0; i < frames; i++)
        {
            if (step is not null && !step(host, i, in view)) break;
            recording.Frame(host, client, ref view, Frame);
            pace.Advance(Frame);
        }
        return new Played(script, client, recording.Written, recording.TickBytes, recording.ReadBytes, settings, default);
    }

    // ---- Base : 10 s sous la pluie, essuie-glaces, sortie de piste contre un obstacle, pause, reset -------------------------------------

    public static Played RunBase(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        long keyStamp = 0;
        return Drive(ProbeScript.Base, BaseOptions(clientRoot, userData, pace), pace, Frames, BaseSetup, (GameHost host, int i, in FrameView _) =>
        {
            BaseStep(host, i, ref keyStamp);
            return true;
        });
    }

    // Options, préparation et commandes de la session de base, partagées avec « l'hôte calcule : équivalence » (contrat-champs.md, « Base+ »).
    public static HostOptions BaseOptions(string clientRoot, string userData, SteppedHost pace) =>
        Options(clientRoot, userData, pace, new ScriptedDriver(Script())) with
        {
            // Un adversaire qui roule et braque : la vue publie la pose, les roues et la surface des adversaires.
            Opponents = [VehicleId],
            OpponentDriverFactory = _ => new AdversairesScenarios.ConstantDriver(new DriverInputs { RequestedGear = 1, Throttle = .6f, SteeringWheelAngleRad = .6f }),
            // Pluie progressive : l'horloge météo est accélérée, 10 s de jeu parcourent 20 minutes de la chronologie.
            Conditions = new HostConditions(HostWeatherPreset.SettlingRain, 70f, 1, 120d, HostInitialWater.FromWeather, "wet") { Wind = new HostWind(HostWindMode.FromWeather, 45f, 1u, true) },
            WiperGeometryProvider = () => new WiperGeometry([new WiperBladeGeometry(Quaternion.Identity, new Vector3(.6f, 0f, .9f))], new Vector3(.6f, .3f, .9f)),
            HoodMountProvider = () => new Vector3(.6f, 0f, 1f),
        };

    public static void BaseSetup(GameHost host)
    {
        // Réglages de rétroviseurs de l'utilisateur : visée personnalisée publiée par View.Mirrors.
        host.Settings.SetMirror(HostMirror.Left, 4f, 2f); host.Settings.SetMirrorCustom(HostMirror.Left, true);
        host.Settings.SetMirror(HostMirror.Right, -3f, 1.5f); host.Settings.SetMirrorCustom(HostMirror.Right, true);
        host.Settings.SetMirror(HostMirror.Center, 2f, -1f); host.Settings.SetMirrorCustom(HostMirror.Center, true);
        // Ce que le client envoie avant le départ : géométrie des pneus mesurée sur le modèle.
        for (int wheel = 0; wheel < 4; wheel++) host.SetTirePoints(wheel, TirePoints(.3475f, .22f, .15f), out _);
        // Volumes de contact de la peluche mesurés sur le modèle : une vitre juste sous elle, qu'elle écrase au repos (Keychain.Squash).
        host.Commands.SetKeychainContacts(new KeychainContactsCommand(null, null, new Vector3(0f, -.1f, 0f), Vector3.UnitY));
    }

    // Sommets d'un pneu aux dimensions données (repère de la roue), dans les axes pour que l'hôte les mesure au bit près.
    public static Vector3[] TirePoints(float outer, float rim, float half) => ScenarioFixtures.TirePoints(outer, rim, half);

    public static void BaseStep(GameHost host, int i, ref long keys)
    {
        // Échap deux fois : pause (Paused) puis reprise par le décompte de 3 s (Resuming), par l'entrée clavier de l'hôte ; la simulation s'arrête
        // environ 200 images, d'où le reset plus tard et la session plus longue.
        if (i == 100 || i == 120) host.NotifyKeyPress(HostKeys.Escape, ++keys);
        if (i == ResetFrame) host.Commands.Send(HostAction.ResetAttempt);
        if (i == 20) { host.Commands.Send(HostAction.DashboardPageNext); host.Commands.Send(HostAction.ToggleInputHud); host.Commands.Send(HostAction.ToggleSuspensionHub); host.Commands.Send(HostAction.NextCameraView); }
        if (i == 200) host.Commands.SetFreeCamera(new FreeCameraCommand(Op: FreeCameraOp.ToggleFree));
        if (i == 300) host.Commands.SetFreeCamera(new FreeCameraCommand(Op: FreeCameraOp.SetMode, A: 1f));
    }

    // ---- Rejeu : la base du script enregistrée, puis rejouée avec ses caméras, en attente d'accord, pausée, terminée --------------------

    public const int ReplaySteps = 4000;

    public static Played RunReplay(string clientRoot, string userData)
    {
        string path = Path.Combine(userData, "essai.rgreplay");
        using (GameHost probe = GameHost.Create(Options(clientRoot, Path.Combine(userData, "enregistrement"), null, null)))
        {
            probe.Compose();
            new ReplayFile(new ReplayHeader { VehicleId = VehicleId, StageId = StageId, PhysicsHz = 1000 }, probe.Spawn, Script()[..ReplaySteps]).Save(path);
        }
        SteppedHost pace = new();
        HostOptions options = Options(clientRoot, Path.Combine(userData, "lecture"), pace, null) with
        {
            ReplayPath = path,
            ReplayCameras = true,
            ReplayStartsPaused = true,
            ReplayVerdictMessage = "Rejeu possible, mais le résultat peut différer : essai factice.",
        };
        return Drive(ProbeScript.Replay, options, pace, 600, null, (GameHost host, int i, in FrameView _) =>
        {
            // Attente de l'accord (AwaitingStart), lecture, pause de l'utilisateur, reprise, vitesse ; la fin du rejeu vient d'elle-même.
            if (i == 30 || i == 150 || i == 200) host.Commands.Replay(new RacingGame.Host.ReplayCommand(ReplayCommandKind.TogglePause));
            if (i == 240) host.Commands.Replay(new RacingGame.Host.ReplayCommand(ReplayCommandKind.SpeedUp));
            return true;
        });
    }

    // ---- Tour : l'IA boucle Sebring, puis un second essai montre l'écart au meilleur temps ----------------------------------------------

    public sealed class LateDriver(Func<IDriverCommandSource> make) : IDriverCommandSource
    {
        private IDriverCommandSource? _inner;
        private IDriverCommandSource Inner => _inner ??= make();
        public bool ReadsSharedTrackState => true;
        public void Reset() => Inner.Reset();
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => Inner.GetCommand(in step, in observation);
    }

    public static Played RunLap(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        GameHost? created = null;
        IDriverCommandSource ai = new LateDriver(() =>
        {
            VehicleSpecs specs = created!.Specs;
            RacingLine line = RacingLine.Constant(new DrivableCorridor(created.Stage), 0);
            // Sans la correction de sous-virage : avec elle, cette trajectoire précise part en tête-à-queue au virage 1 de Sebring, et les chocs qui suivent finissent par
            // serrer le moteur (aucun recul n'y peut rien). La correction n'en est pas la cause : sans elle, le pilote part en tête-à-queue plus souvent d'un rythme à l'autre.
            return new AiDriver(in specs, line, AiDriverScenarios.CapabilityOf(VehicleId, in specs), .85f) { UnderSteerLearnRate = 0f };
        });
        // Fantôme du meilleur tour : le second essai le montre.
        HostOptions options = Options(clientRoot, userData, pace, ai) with { Ghost = true };
        int resetFrame = -1;
        return Drive(ProbeScript.Lap, options, pace, 60 * 400, null, (GameHost host, int i, in FrameView last) =>
        {
            // Premier essai fini : un second essai, dont l'écart au meilleur temps de la session s'affiche.
            if (resetFrame < 0 && last.Stage.IsFinished)
            {
                resetFrame = i;
                host.Commands.Send(HostAction.ResetAttempt);
            }
            return resetFrame < 0 || i < resetFrame + 60 * 8;
        }, host => created = host);
    }

    // ---- Choc : accélération, freinage bloqué, surrégime, chocs ---------------------------------------------------------------------------

    public readonly record struct Seg(double Until, int Gear = 1, float Throttle = 0f, float Brake = 0f, float Steer = 0f, float Handbrake = 0f, bool AbsOff = false);

    public static DriverInputs[] Build(params Seg[] segments)
    {
        DriverInputs[] commands = new DriverInputs[60_000];
        int segment = 0;
        for (int i = 0; i < commands.Length; i++)
        {
            double seconds = i / 1000d;
            while (segment < segments.Length - 1 && seconds >= segments[segment].Until) segment++;
            Seg s = segments[segment];
            commands[i] = new DriverInputs
            {
                RequestedGear = s.Gear, Throttle = s.Throttle, Brake = s.Brake, Handbrake = s.Handbrake, SteeringWheelAngleRad = s.Steer,
                Cockpit = s.AbsOff ? new CockpitSelection { AbsLevel = 0 } : default,
            };
        }
        return commands;
    }

    /// <summary>
    /// Pilote du choc. Premier essai : marche arrière à fond, braquée après 2 s, jusqu'à la bordure (arrière et roue avant touchés, aileron arraché),
    /// puis freinage à l'arrêt. Essai suivant : l'IA lance la voiture, freinage sans ABS à 165 km/h (plat de pneu), puis plein gaz tout droit
    /// jusqu'au hors-piste (gomme jetée).
    /// </summary>
    public sealed class CrashDriver(IDriverCommandSource ai) : IDriverCommandSource
    {
        private const float BrakeMps = 46f;
        private const long LockedBrakeSteps = 1500;
        private long _firstAttempt = -1, _brakeStart = -1;

        public bool ReadsSharedTrackState => true;

        public void Reset() => ai.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            if (_firstAttempt < 0) _firstAttempt = step.Attempt;
            if (step.Attempt == _firstAttempt)
            {
                return step.StepNumber < 8000
                    ? new DriverInputs { RequestedGear = -1, Throttle = 1f, SteeringWheelAngleRad = step.StepNumber < 2000 ? 0f : -.3f }
                    : new DriverInputs { RequestedGear = 0, Brake = 1f };
            }
            DriverInputs auto = ai.GetCommand(in step, in observation);
            if (_brakeStart < 0 && observation.SpeedMps >= BrakeMps) _brakeStart = step.StepNumber;
            if (_brakeStart < 0) return auto;
            if (step.StepNumber - _brakeStart < LockedBrakeSteps)
                return auto with { Throttle = 0f, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } };
            return new DriverInputs { RequestedGear = 2, Throttle = 1f };
        }
    }

    public static Played RunCrash(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        GameHost? created = null;
        IDriverCommandSource driver = new CrashDriver(new LateDriver(() =>
        {
            VehicleSpecs specs = created!.Specs;
            RacingLine line = RacingLine.Constant(new DrivableCorridor(created.Stage), 0);
            return new AiDriver(in specs, line, AiDriverScenarios.CapabilityOf(VehicleId, in specs), .85f);
        }));
        // Un adversaire qui recule à fond : son arrière touche la bordure (aileron arraché).
        HostOptions options = Options(clientRoot, userData, pace, driver) with
        {
            Opponents = [VehicleId],
            OpponentDriverFactory = _ => new AdversairesScenarios.ConstantDriver(new DriverInputs { RequestedGear = -1, Throttle = 1f }),
        };
        int resetFrame = -1, debrisFrame = -1;
        return Drive(ProbeScript.Crash, options, pace, 60 * 40, null, (GameHost host, int i, in FrameView last) =>
        {
            // Dix secondes de marche arrière, puis un nouvel essai (reset du client) jusqu'à la gomme jetée hors piste.
            if (i == 60 * 10) { resetFrame = i; host.Commands.Send(HostAction.ResetAttempt); }
            if (resetFrame >= 0 && debrisFrame < 0 && last.Scatter.DebrisCount != 0) debrisFrame = i;
            return debrisFrame < 0 || i < debrisFrame + 30;
        }, host => created = host);
    }

    // ---- Surchauffe : moteur tenu à plein gaz à l'arrêt, seuils d'eau et d'huile abaissés par le contenu de test, moteur serré -----------

    public static Played RunHeat(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        // Sans radiateur écrasé, il faut plus de 400 s de jeu pour serrer le moteur : le véhicule de test s'échauffe dès 40 °C.
        HostOptions options = Options(clientRoot, userData, pace, new AdversairesScenarios.ConstantDriver(new DriverInputs { RequestedGear = 1, Throttle = 1f, Brake = 1f })) with
        {
            SimulationFactory = setup =>
            {
                VehicleSpecs specs = setup.Specs;
                DamageSpecs damage = specs.Damage ?? new DamageSpecs();
                specs.Damage = damage with { Engine = damage.Engine with { OverheatWaterC = 40f, OverheatOilC = 40f } };
                return new VehicleSimulator(setup with { Specs = specs });
            },
        };
        int seizedFrame = -1;
        return Drive(ProbeScript.Heat, options, pace, 60 * 60, null, (GameHost host, int i, in FrameView last) =>
        {
            if (seizedFrame < 0 && last.Damage.EngineSeized != 0) seizedFrame = i;
            return seizedFrame < 0 || i < seizedFrame + 30;
        });
    }

    // ---- Défaut : une sortie non finie du solveur arrête la boucle -----------------------------------------------------------------------------

    public static Played RunFault(string clientRoot, string userData)
    {
        HostOptions options = Options(clientRoot, userData, null, new ScriptedDriver(Build(new Seg(60, 1, 1f)))) with
        {
            SimulationFactory = setup => new SimulationFaultScenarios.NanFrameSolver(new VehicleSimulator(setup), 500),
            LoopOptions = new RealtimeLoopOptions(HighPriority: false, Clock: new VirtualClock(free: true)),
            Log = (_, _) => { },
        };
        using GameHost host = GameHost.Create(options);
        host.Compose();
        ProbeClient client = new(host.Info);
        float settings = ProbeClient.ReadSettings(host.Settings);
        host.Start();
        Recording recording = new();
        FrameView view = default;
        int afterFault = 0;
        // Le défaut publié, puis 30 images de plus.
        HeadlessEnvironment.Until(() =>
        {
            recording.Frame(host, client, ref view, Frame);
            if (view.Health.Faulted != 0) afterFault++;
            return afterFault >= 30;
        }, "l'hôte n'a pas publié le défaut");
        return new Played(ProbeScript.Fault, client, recording.Written, recording.TickBytes, recording.ReadBytes, settings, default);
    }

    // ---- Caméra : regard arrière tenu par une touche, réglage de siège par le client ---------------------------------------------------------

    public static Played RunCamera(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        HashSet<int> held = [];
        HostOptions options = Options(clientRoot, userData, pace, null) with
        {
            IsKeyDown = held.Contains,
            // Circuit à oiseaux (plan 64) : seule session où l'hôte écrit BirdCount.
            StageId = "sebring",
        };
        return Drive(ProbeScript.Camera, options, pace, 120, host =>
        {
            ControlProfile draft = host.Controls.ActiveProfile.Clone();
            draft.SetBindings(draft.GetBindings(ControlActionKind.LookBack) with { Primary = new DigitalBinding(ControlDefaults.KeyboardDevice, HostKeys.B) });
            string? error = host.Controls.Apply(draft);
            if (error is not null) throw new InvalidOperationException($"profil refusé : {error}");
            // Boîte de la caisse mesurée sur le modèle : l'hôte publie les ancres capot et arrière.
            host.Commands.SetBodyBounds(new Vector3(-2.30f, -1.02f, -.45f), new Vector3(2.20f, 1.02f, .85f));
        }, (GameHost host, int i, in FrameView _) =>
        {
            host.UpdateControls(Frame); // lecture des périphériques, comme le client à chaque image
            if (i == 10) { host.AdjustSeatNamed("SeatForward"); host.AdjustSeatNamed("SeatUp"); }
            if (i == 30) held.Add(HostKeys.B); // le profil appliqué n'écoute les touches qu'après les avoir vues relâchées
            if (i == 90) held.Remove(HostKeys.B);
            return true;
        });
    }
}
