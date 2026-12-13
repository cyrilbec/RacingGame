using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « pause : ». Lisent <see cref="GameHost.PauseState"/> et
/// <see cref="GameHost.ResumeCountdown"/>, jamais <see cref="FrameView"/>.
/// </summary>
internal static class PauseScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "sebring";
    private const double Dt = 1d / 60d;

    public static void Verify() { Arbitre(); Echap(); Reprise(); Couple(); }

    /// <summary>Hôte de vérification, cadencé en temps virtuel : touche Maj pilotable, horodatage croissant, replay de 60 s optionnel.</summary>
    internal sealed class Rig : IDisposable
    {
        private readonly string _root;
        private readonly SteppedHost _pace = new();
        private long _stamp;
        public bool ShiftDown;
        public HashSet<int> Held { get; } = [];
        public GameHost Host { get; }

        public Rig(bool replay, string? linkName = null, bool replayCameras = false, RacingGame.Controls.IControlBackend? backend = null)
        {
            _root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-pause-"));
            Directory.CreateDirectory(_root);
            string? path = null;
            if (replay) path = WriteReplay(_root);
            Host = GameHost.Create(new HostOptions
            {
                LoopOptions = _pace.LoopOptions,
                Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), Path.Combine(_root, "user"), HostEngine.Godot),
                VehicleId = VehicleId,
                StageId = StageId,
                ReplayPath = path,
                ReplayCameras = replayCameras,
                LinkName = linkName,
                ControlBackendsFactory = backend is null ? null : _ => [backend],
                IsKeyDown = code => (code == HostKeys.Shift && ShiftDown) || Held.Contains(code),
            });
            _pace.Start(Host);
        }

        public void Press(int code) => Host.NotifyKeyPress(code, ++_stamp);

        /// <summary>Appui horodaté à l'horloge de la boucle : l'hôte écarte les appuis antérieurs au profil.</summary>
        public void PressNow(int code) => Host.NotifyKeyPress(code, Host.Loop!.Clock.GetTimestamp());

        public void Frames(int count, double dt = Dt)
        {
            FrameView view = default;
            for (int i = 0; i < count; i++) Frame(ref view, dt);
        }

        /// <summary>Une image du client suivie de la simulation due pendant sa durée.</summary>
        public void Frame(ref FrameView view, double dt = Dt) => _pace.Image(dt, ref view);

        public void Dispose()
        {
            _pace.Dispose();
            Host.Dispose();
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Replay de 60 s (assez long pour ne pas finir pendant un scénario), produit par le harnais des scénarios d'entrées.</summary>
    internal static string WriteReplay(string root)
    {
        using GameHost probe = GameHost.Create(new HostOptions
        {
            Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), Path.Combine(root, "probe"), HostEngine.Godot),
            VehicleId = VehicleId,
            StageId = StageId,
        });
        probe.Compose();
        ReplayFile file = new(new ReplayHeader { VehicleId = VehicleId, StageId = StageId, PhysicsHz = 1000 }, probe.Spawn, new DriverInputs[60_000]);
        string path = Path.Combine(root, "pause.rgreplay");
        using FileStream stream = File.Create(path);
        file.Write(stream);
        return path;
    }

    /// <summary>Boucle en pause tant qu'au moins une raison reste levée : Editing, Replay et User dans tous les ordres admis.</summary>
    public static void Arbitre()
    {
        using Rig rig = new(replay: true);
        GameHost host = rig.Host;
        rig.Frames(4);
        Require(!host.Loop!.IsPaused, "rejeu en cours : boucle active au départ");
        int[][] permutations = [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]];   // 0 = User, 1 = Editing, 2 = Replay
        foreach (int[] raise in permutations)
        {
            if (Array.IndexOf(raise, 0) > Array.IndexOf(raise, 1)) continue;   // Échap est ignoré tant qu'un écran d'édition est ouvert
            foreach (int[] lower in permutations)
            {
                if (Array.IndexOf(lower, 1) > Array.IndexOf(lower, 0)) continue;   // l'écran d'édition se ferme avant d'Échap
                bool user = false, editing = false, replay = false;
                string label = $"lever {string.Join("", raise)} baisser {string.Join("", lower)}";
                foreach (int reason in raise) { Apply(rig, reason, ref user, ref editing, ref replay); Check(rig, user || editing || replay, label); }
                foreach (int reason in lower) { Apply(rig, reason, ref user, ref editing, ref replay); Check(rig, user || editing || replay, label); }
                Require(!host.Loop!.IsPaused && host.PauseState == HostPauseState.Running, $"{label} : toutes les raisons baissées, boucle active");
            }
        }
    }

    private static void Apply(Rig rig, int reason, ref bool user, ref bool editing, ref bool replay)
    {
        switch (reason)
        {
            case 0: rig.Press(HostKeys.Escape); user = !user; break;
            case 1: rig.Host.SendAction(editing ? HostAction.EndEditing : HostAction.BeginEditing); editing = !editing; break;
            default: rig.Host.SendAction(HostAction.ReplayTogglePause); replay = !replay; break;
        }
        rig.Frames(3);
    }

    private static void Check(Rig rig, bool expectedPaused, string label)
    {
        Require(rig.Host.Loop!.IsPaused == expectedPaused, $"{label} : boucle {(rig.Host.Loop.IsPaused ? "en pause" : "active")}, attendu {(expectedPaused ? "en pause" : "active")}");
        // ReplayDirector ne lève jamais la pause de l'utilisateur : en rejeu, Échap met en pause et la remise de Replay ne la lève pas.
        if (rig.Host.PauseState == HostPauseState.Paused) Require(rig.Host.Loop.IsPaused, $"{label} : pause de l'utilisateur levée par un autre arbitre");
    }

    /// <summary>Échap bascule Running et Paused ; Maj+Échap demande la fermeture ; Échap n'atteint jamais les liaisons.</summary>
    public static void Echap()
    {
        using Rig rig = new(replay: false);
        GameHost host = rig.Host;
        rig.Frames(3);
        Require(host.PauseState == HostPauseState.Running, "au départ : Running");
        rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.Paused, "Échap : Paused");
        rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.Resuming, "Échap en pause (conduite) : Resuming");
        rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.Paused, "Échap pendant le décompte : Paused");
        Require(!Quit(host), "aucune demande de fermeture sans Maj");

        rig.ShiftDown = true;
        rig.Press(HostKeys.Escape);
        Require(Quit(host), "Maj+Échap : QuitRequested");
        rig.ShiftDown = false;

        // Échap ne change rien tant qu'un écran d'édition est ouvert, et ne lui est jamais remis comme touche.
        using Rig editing = new(replay: false);
        editing.Frames(3);
        editing.Host.SendAction(HostAction.BeginEditing);
        editing.Press(HostKeys.Escape);
        Require(editing.Host.PauseState == HostPauseState.Running, "édition ouverte : Échap ignoré par l'hôte");
        editing.ShiftDown = true;
        editing.Press(HostKeys.Escape);
        Require(!Quit(editing.Host), "édition ouverte : Maj+Échap ignoré aussi");
        editing.Host.SendAction(HostAction.EndEditing);
        Require(editing.Host.Controls.ActiveProfile.Bindings.All(b => !IsEscape(b.Primary) && !IsEscape(b.Secondary)),
            "Échap n'est affecté à aucune liaison");
    }

    private static bool IsEscape(RacingGame.Controls.DigitalBinding? binding) => binding?.Code == HostKeys.Escape;

    private static bool Quit(GameHost host)
    {
        bool found = false;
        while (host.Events.TryDequeueEvent(out HostEvent e)) found |= e.Kind == (int)HostEventKind.QuitRequested;
        return found;
    }

    /// <summary>Reprise de la conduite en 3 s de Tick ; en rejeu, reprise immédiate.</summary>
    public static void Reprise()
    {
        using (Rig rig = new(replay: false))
        {
            GameHost host = rig.Host;
            rig.Frames(3);
            rig.Press(HostKeys.Escape);
            rig.Frames(3);
            Require(host.Loop!.IsPaused && host.ResumeCountdown == 0f, "Paused : boucle en pause, pas de décompte");
            rig.Press(HostKeys.Escape);
            Require(host.PauseState == HostPauseState.Resuming && host.ResumeCountdown is > 2.9f and <= 3f, $"Resuming : décompte {host.ResumeCountdown}");
            float previous = host.ResumeCountdown;
            for (int i = 0; i < 5; i++)
            {
                rig.Frames(1, 0.5);
                Require(host.PauseState == HostPauseState.Resuming && host.Loop.IsPaused, $"décompte {i} : boucle en pause pendant les 3 s");
                Require(host.ResumeCountdown < previous, "le décompte décroît");
                previous = host.ResumeCountdown;
            }
            rig.Frames(1, 0.5);
            rig.Frames(2);
            Require(host.PauseState == HostPauseState.Running && !host.Loop.IsPaused && host.ResumeCountdown == 0f, "après 3 s : Running, boucle active");
        }
        using Rig replay = new(replay: true);
        replay.Frames(3);
        replay.Press(HostKeys.Escape);
        replay.Frames(3);
        Require(replay.Host.PauseState == HostPauseState.Paused && replay.Host.Loop!.IsPaused, "rejeu : Échap met en pause");
        replay.Press(HostKeys.Escape);
        replay.Frames(3);
        Require(replay.Host.PauseState == HostPauseState.Running && !replay.Host.Loop!.IsPaused && replay.Host.ResumeCountdown == 0f, "rejeu : reprise immédiate");
    }

    /// <summary>Couple nul en Paused et Resuming, gain de retour de force reparti de 0 à la reprise, aucune allocation par Tick.</summary>
    public static void Couple()
    {
        using Rig rig = new(replay: false);
        GameHost host = rig.Host;
        rig.Frames(60);
        rig.Press(HostKeys.Escape);
        rig.Frames(5);
        Require(!host.Loop!.TryReadSteeringTorque(out _), "Paused : couple nul (aucun échantillon)");
        FrameView view = default;
        host.Tick(Dt, ref view);
        long before = GC.GetAllocatedBytesForCurrentThread();
        host.Tick(Dt, ref view);
        Require(GC.GetAllocatedBytesForCurrentThread() - before == 0, "Paused : 0 octet par Tick");
        rig.Press(HostKeys.Escape);
        rig.Frames(2, 0.5);
        Require(host.PauseState == HostPauseState.Resuming && !host.Loop.TryReadSteeringTorque(out _), "Resuming : couple nul");
        // Le travailleur FFB reste cadencé en temps réel : on attend qu'il ait publié le gain nul de la pause.
        RacingGame.ForceFeedback.ForceFeedbackTelemetry[] points = new RacingGame.ForceFeedback.ForceFeedbackTelemetry[1200];
        HeadlessEnvironment.Until(() =>
        {
            int published = host.Controls.Feedback.History.CopyLatest(points);
            return points.Take(published).Any(p => p.GlobalGain == 0f);
        }, "à la reprise, le gain appliqué repart de 0");
        host.Tick(Dt, ref view);
        before = GC.GetAllocatedBytesForCurrentThread();
        host.Tick(Dt, ref view);
        Require(GC.GetAllocatedBytesForCurrentThread() - before == 0, "Resuming : 0 octet par Tick");
        rig.Frames(6, 0.5);
        rig.Frames(10);
        Require(host.PauseState == HostPauseState.Running, "reprise terminée");
        int count = host.Controls.Feedback.History.CopyLatest(points);
        Require(points.Take(count).All(p => p.GlobalGain >= 0f), "après la reprise, le gain appliqué n'est jamais négatif");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
