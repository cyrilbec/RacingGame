using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using RacingGame.Controls;
using RacingGame.Controls.DirectInput;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « lien : » du plan 43 (contrat-lien.md), écrits avant l'implémentation : rouges par
/// <see cref="NotImplementedException"/> tant que le lien, la pause liée et <see cref="EngineSession"/> manquent.
/// Les deux bouts du tube vivent dans le même processus ; chaque attente est une boucle bornée (2 s) qui appelle
/// <c>Tick</c> ou <c>Update</c> à chaque tour.
/// </summary>
internal static class LinkScenarios
{
    private const double WaitSeconds = 2;
    private static int _counter;

    private static string PipeName() => $"RacingGame.Link.Test.{Environment.ProcessId}.{Interlocked.Increment(ref _counter)}";

    // ---- protocole (vert au prompt 03) ----

    public static void Protocole()
    {
        ILinkMessage[] messages =
        [
            new HelloMessage(1, "godot", 4242, 0x1234),
            new WelcomeMessage(1, 777, 0x5678),
            new StateMessage(7,
            [
                new WireOption("ffb.gain", 40, null, true, true, null),
                new WireOption("car.damage", 0, "VisualOnly", true, false, [new OptionChoice("Off", "Aucun"), new OptionChoice("VisualOnly", "Visuel")]),
            ]),
            new SetMessage(3, "ffb.gain", 55, null),
            new SetMessage(4, "car.damage", 0, "Off"),
            new SetResultMessage(3, OptionSetStatus.Pending),
            new PausedMessage("session"),
            new PausedMessage("ffb"),
            new ResumedMessage(),
            new EndedMessage("quit"),
            new ResumeMessage(),
            new RestartMessage(),
            new QuitMessage(),
        ];
        foreach (ILinkMessage message in messages)
        {
            string line = LinkProtocol.Serialize(message);
            string name = message.GetType().Name;
            Require(line.StartsWith("{\"type\":\"", StringComparison.Ordinal) && !line.Contains('\n'), $"{name} : une ligne JSON, type en tête");
            ILinkMessage? parsed = LinkProtocol.Parse(line);
            Require(parsed is not null && parsed.GetType() == message.GetType(), $"{name} : relu du même type");
            Require(LinkProtocol.Serialize(parsed!) == line, $"{name} : aller-retour identique");
        }
        Require(LinkProtocol.Parse("{\"type\":\"inconnu\",\"x\":1}") is null, "type inconnu : ligne ignorée");

        // Version 2 : le serveur ferme le lien, sans répondre.
        using LauncherLink link = LauncherLink.Create(PipeName(), 0);
        using NamedPipeClientStream raw = new(".", link.Name, PipeDirection.InOut, PipeOptions.Asynchronous);
        raw.Connect(2000);
        byte[] hello = Encoding.UTF8.GetBytes(LinkProtocol.Serialize(new HelloMessage(2, "godot", 1, 0)) + "\n");
        raw.Write(hello, 0, hello.Length);
        raw.Flush();
        byte[] buffer = new byte[256];
        Task<int> read = raw.ReadAsync(buffer, 0, buffer.Length);
        Wait(() => { link.Update(); return read.IsCompleted; }, "fermeture du lien sur version 2");
        Require(read.Result == 0 && !link.IsConnected && link.GamePid == 0, "version 2 : lien fermé, aucun welcome");
    }

    // ---- dialogue (vert au prompt 03) ----

    public static void Dialogue()
    {
        using LauncherLink link = LauncherLink.Create(PipeName(), 0x1111);
        using GameLink? game = GameLink.TryConnect(link.Name, "godot", 0x2222, 2000);
        Require(game is not null, "le client se connecte au tube du serveur");
        Wait(() => { link.Update(); game!.Update(); return link.GamePid != 0 && game.LauncherWindow != 0; }, "hello puis welcome");
        Require(link.IsConnected && game!.IsConnected, "lien connecté des deux côtés");
        Require(link.GamePid == Environment.ProcessId, $"GamePid = pid courant (obtenu {link.GamePid})");
        Require(link.GameWindow == 0x2222, $"GameWindow = poignée du jeu (obtenu {link.GameWindow})");
        Require(game!.LauncherWindow == 0x1111, $"LauncherWindow = poignée du launcher (obtenu {game.LauncherWindow})");

        link.Send(new ResumeMessage());
        ILinkMessage? received = null;
        Wait(() => { game.Update(); return game.TryRead(out received); }, "resume reçu par le jeu");
        Require(received is ResumeMessage, "resume : bon type");

        // Aucune vraie fenêtre : poignée nulle, jamais d'exception.
        Require(!WindowFocus.BringToFront(0) && !WindowFocus.IsForeground(0), "WindowFocus : poignée nulle rend false");
    }

    // ---- options à distance (vert au prompt 03) ----

    public static void OptionsADistance()
    {
        using LauncherLink link = LauncherLink.Create(PipeName(), 0);
        using Bench bench = new(link, withRemote: true);
        GameHost host = bench.Rig.Host;
        RemoteOptionCatalog remote = bench.Remote!;
        bench.Wait(() => remote.Revision > 0, "premier state reçu");
        Require(remote.Descriptors.Select(d => d.Id).SequenceEqual(host.Options.Descriptors.Select(d => d.Id)), "descripteurs du catalogue à distance = ceux du jeu");
        foreach (OptionDescriptor d in host.Options.Descriptors) SameState(remote.GetState(d.Id), host.Options.GetState(d.Id), d.Id);
        Require(!remote.IsReadOnly, "catalogue à distance modifiable tant que le lien est connecté");

        long revision = remote.Revision;
        OptionSetResult pending = remote.Set("ffb.gain", OptionValue.Of(40));
        Require(pending.Status == OptionSetStatus.Pending && pending.Value.Number == 40, $"Set distant : Pending à 40 (obtenu {pending.Status} {pending.Value.Number})");
        bench.Wait(() => host.Options.GetState("ffb.gain").Value.Number == 40 && remote.Revision > revision && remote.GetState("ffb.gain").Value.Number == 40,
            "gain du profil à 40 puis nouvel instantané");
        Require(bench.Inbox.OfType<SetResultMessage>().Any(r => r.Status is OptionSetStatus.Applied or OptionSetStatus.Clamped), "setResult reçu pour le gain");

        remote.Set("n'existe.pas", OptionValue.Of(1));
        bench.Wait(() => bench.Inbox.OfType<SetResultMessage>().Any(r => r.Status == OptionSetStatus.Rejected), "id inconnu : setResult Rejected");

        revision = remote.Revision;
        host.OnSideAction(ControlActionKind.FfbTuneNext);
        host.OnSideAction(ControlActionKind.FfbTuneIncrease);
        bench.Wait(() => remote.Revision > revision, "réglage au volant : nouvel instantané");
        SameState(remote.GetState("ffb.nominalGain"), host.Options.GetState("ffb.nominalGain"), "ffb.nominalGain après réglage au volant");
    }

    // ---- pause (vert au prompt 04) ----

    public static void Pause()
    {
        using LauncherLink link = LauncherLink.Create(PipeName(), 0);
        using Bench bench = new(link, withRemote: false);
        GameHost host = bench.Rig.Host;
        bench.Wait(() => link.IsConnected && bench.Inbox.OfType<StateMessage>().Any(), "lien établi, premier state");
        bench.Rig.Frames(3);
        Require(host.PauseState == HostPauseState.Running, "au départ : Running");

        bench.Rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.PausedInLauncher, $"Échap lié : PausedInLauncher (obtenu {host.PauseState})");
        bench.Wait(() => bench.Inbox.OfType<PausedMessage>().Any(p => p.Page == "session"), "paused (session) reçu");
        bench.Rig.Frames(5);
        Require(host.Loop!.IsPaused && !host.Loop.TryReadSteeringTorque(out _), "PausedInLauncher : boucle en pause, couple nul");

        // Aucune allocation par Tick sans message (lien connecté et silencieux).
        bench.Rig.Frames(30);
        FrameView view = default;
        for (int i = 0; i < 100; i++) host.Tick(Dt, ref view);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) host.Tick(Dt, ref view);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"PausedInLauncher : 0 octet par Tick sans message (obtenu {allocated} sur 1000)");

        bench.Inbox.Clear();
        link.Send(new ResumeMessage());
        bench.Wait(() => bench.Inbox.OfType<ResumedMessage>().Any() && host.PauseState == HostPauseState.Resuming, "resume : resumed envoyé, Resuming");
        FinishResume(bench.Rig);
        Require(host.PauseState == HostPauseState.Running, "décompte terminé : Running");

        bench.Inbox.Clear();
        host.OnSideAction(ControlActionKind.FfbSettings);
        Require(host.PauseState == HostPauseState.PausedInLauncher, "FfbSettings lié : PausedInLauncher");
        bench.Wait(() => bench.Inbox.OfType<PausedMessage>().Any(p => p.Page == "ffb"), "paused (ffb) reçu");

        // Échap dans la fenêtre du jeu reprend aussi.
        bench.Inbox.Clear();
        bench.Rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.Resuming, "Échap en PausedInLauncher : Resuming");
        bench.Wait(() => bench.Inbox.OfType<ResumedMessage>().Any(), "resumed après Échap dans le jeu");
        FinishResume(bench.Rig);
        Require(host.PauseState == HostPauseState.Running, "reprise terminée : Running");
    }

    // ---- recommencer et quitter (vert au prompt 04) ----

    public static void RecommencerEtQuitter()
    {
        using LauncherLink link = LauncherLink.Create(PipeName(), 0);
        Bench bench = new(link, withRemote: false);
        try
        {
            GameHost host = bench.Rig.Host;
            bench.Wait(() => link.IsConnected && bench.Inbox.OfType<StateMessage>().Any(), "lien établi");
            bench.Rig.Frames(3);
            bench.Rig.Press(HostKeys.Escape);
            Require(host.PauseState == HostPauseState.PausedInLauncher, "Échap lié : PausedInLauncher");
            long attempt = host.RequestedAttempt;
            bench.Inbox.Clear();
            link.Send(new RestartMessage());
            bench.Wait(() => host.RequestedAttempt > attempt && bench.Inbox.OfType<ResumedMessage>().Any(), "restart : essai suivant puis resumed");
            Require(host.PauseState == HostPauseState.Resuming, $"restart : reprise par le décompte (obtenu {host.PauseState})");
            FinishResume(bench.Rig);
            Require(host.PauseState == HostPauseState.Running, "restart : Running après le décompte");

            link.Send(new QuitMessage());
            bool quit = false;
            bench.Wait(() =>
            {
                while (host.Events.TryDequeueEvent(out HostEvent e)) quit |= e.Kind == (int)HostEventKind.QuitRequested;
                return quit;
            }, "quit : QuitRequested");
        }
        finally { bench.Dispose(); }

        // ended part dans Dispose de l'hôte.
        Wait(() => { link.Update(); while (link.TryRead(out ILinkMessage m)) bench.Inbox.Add(m); return bench.Inbox.OfType<EndedMessage>().Any(); }, "ended reçu après Dispose");
        Require(bench.Inbox.OfType<EndedMessage>().First().Reason == "quit", "ended : raison quit");
    }

    // ---- rupture (vert au prompt 04) ----

    public static void Rupture()
    {
        LauncherLink link = LauncherLink.Create(PipeName(), 0);
        using Bench bench = new(link, withRemote: false);
        GameHost host = bench.Rig.Host;
        bench.Wait(() => link.IsConnected && bench.Inbox.OfType<StateMessage>().Any(), "lien établi");
        bench.Rig.Frames(3);
        bench.Rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.PausedInLauncher, "Échap lié : PausedInLauncher");
        bench.Wait(() => bench.Inbox.OfType<PausedMessage>().Any(), "paused reçu");

        link.Dispose();   // le launcher disparaît
        Wait(() => { bench.Rig.Frames(1); return host.PauseState == HostPauseState.Paused; }, "tube rompu : Paused autonome");
        bench.Rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.Resuming, "Échap après rupture : Resuming");
        FinishResume(bench.Rig);
        Require(host.PauseState == HostPauseState.Running, "reprise terminée : Running");
    }

    // ---- autonome (vert au prompt 04) ----

    public static void Autonome()
    {
        using PauseScenarios.Rig rig = new(replay: false);
        GameHost host = rig.Host;
        rig.Frames(3);
        rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.Paused, $"sans lien : Échap → Paused (obtenu {host.PauseState})");
        rig.Press(HostKeys.Escape);
        Require(host.PauseState == HostPauseState.Resuming, "sans lien : Échap → Resuming");
        FinishResume(rig);
        Require(host.PauseState == HostPauseState.Running, "sans lien : Running après le décompte");

        string? notice = null;
        host.OnSideAction(ControlActionKind.FfbSettings);
        while (host.Events.TryDequeueEvent(out HostEvent e))
            if (e.Kind == (int)HostEventKind.Notice) notice = e.Text.Text();
        Require(host.PauseState == HostPauseState.Running, "sans lien : FfbSettings ne met pas en pause");
        Require(notice is not null && notice.StartsWith("FFB · ", StringComparison.Ordinal), $"sans lien : FfbSettings → notice « {notice} »");
    }

    // ---- session liée (vert au prompt 05) ----

    public static void SessionLiee()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        using HostUserData data = HostUserData.Open(content, 0);
        string exe = Path.Combine(scope.Sub("bin"), "moteur.exe");
        File.WriteAllText(exe, "");
        GameLink? game = null;
        FakeProcess process = new();
        using EngineSession session = new(data, new EngineLaunchSettings(HostEngine.Godot, exe, "--session {session} -- --link {link}", scope.Root),
            (_, args) =>
            {
                const string marker = "--link ";
                string name = args[(args.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..].Trim().Trim((char)34);
                game = GameLink.TryConnect(name, "godot", 0x2222, 2000) ?? throw new InvalidOperationException("tube injoignable");
                return process;
            });
        try
        {
            session.WindowHandle = 0x1111;
            Require(session.Launch() && game is not null, "Launch ouvre le tube et démarre le jeu simulé");
            Wait(() => { session.Update(); game!.Update(); return session.IsLinked && game.LauncherWindow == 0x1111; }, "lien établi, welcome reçu");
            Require(session.State == EngineSessionState.Running, "lié et en jeu : Running");

            game!.Send(new StateMessage(1, [new WireOption("ffb.gain", 40, null, true, true, null)]));
            Wait(() => { session.Update(); return session.Options.GetState("ffb.gain").Value.Number == 40; }, "Options à distance : state reçu");
            Require(!session.Options.IsReadOnly, "options à distance modifiables");

            game.Send(new PausedMessage("ffb"));
            Wait(() => { session.Update(); return session.State == EngineSessionState.Paused; }, "paused → Paused");
            Require(session.PausedPage == "ffb", $"PausedPage = ffb (obtenu {session.PausedPage})");

            Require(session.Options.Set("ffb.gain", OptionValue.Of(50)).Status == OptionSetStatus.Pending, "Set en pause : Pending");
            ILinkMessage? received = null;
            Wait(() => { session.Update(); game.Update(); return game.TryRead(out received) && received is SetMessage; }, "set reçu par le jeu");
            Require(received is SetMessage { Id: "ffb.gain", N: 50 }, "set : id et valeur");

            session.Resume();
            Wait(() => { session.Update(); game.Update(); return game.TryRead(out received) && received is ResumeMessage; }, "resume reçu par le jeu");
            game.Send(new ResumedMessage());
            Wait(() => { session.Update(); return session.State == EngineSessionState.Running; }, "resumed → Running");

            game.Dispose();   // lien rompu, processus vivant
            Wait(() => { session.Update(); return !session.IsLinked; }, "lien rompu détecté");
            Require(session.Options.IsReadOnly && session.State == EngineSessionState.Running, "lien rompu : options locales en lecture seule, partie toujours Running");

            process.HasExited = true;
            session.Update();
            Require(session.State == EngineSessionState.Ready, "sortie du processus → Ready");
        }
        finally { game?.Dispose(); }
    }

    // ---- outils ----

    private const double Dt = 1d / 60d;

    /// <summary>Décompte de reprise de 3 s puis quelques images pour que le gain retombe sur Running.</summary>
    private static void FinishResume(PauseScenarios.Rig rig)
    {
        rig.Frames(6, 0.5);
        rig.Frames(10);
    }

    private static void SameState(OptionState actual, OptionState expected, string label)
    {
        Require(actual.Value.Number == expected.Value.Number && actual.Value.Choice == expected.Value.Choice
            && actual.Visible == expected.Visible && actual.Enabled == expected.Enabled
            && actual.Choices.Select(c => c.Id).SequenceEqual(expected.Choices.Select(c => c.Id)), $"{label} : état distant = état du jeu");
    }

    /// <summary>Boucle bornée (2 s) : <paramref name="step"/> appelle Tick ou Update à chaque tour, jamais de Sleep seul.</summary>
    private static void Wait(Func<bool> step, string what)
    {
        Stopwatch clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < WaitSeconds)
        {
            if (step()) return;
            Thread.Sleep(1);
        }
        throw new InvalidOperationException($"délai de {WaitSeconds} s dépassé : {what}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Hôte headless lié au tube du serveur de test ; chaque tour fait un Tick de l'hôte et un Update du serveur.</summary>
    private sealed class Bench : IDisposable
    {
        private readonly LauncherLink _link;

        public Bench(LauncherLink link, bool withRemote)
        {
            _link = link;
            Remote = withRemote ? new RemoteOptionCatalog(link) : null;
            Rig = new PauseScenarios.Rig(replay: false, link.Name);
        }

        public PauseScenarios.Rig Rig { get; }
        public RemoteOptionCatalog? Remote { get; }
        public List<ILinkMessage> Inbox { get; } = [];

        public void Wait(Func<bool> done, string what) => LinkScenarios.Wait(() =>
        {
            Rig.Frames(1);
            _link.Update();
            while (_link.TryRead(out ILinkMessage message))
            {
                Remote?.Accept(message);
                Inbox.Add(message);
            }
            return done();
        }, what);

        public void Dispose() => Rig.Dispose();
    }

    private sealed class FakeProcess : IEngineProcess
    {
        public bool HasExited { get; set; }
        public void Dispose() { }
    }

    /// <summary>Dossier temporaire ; RACINGGAME_USERDATA y pointe jusqu'à la fin du scénario.</summary>
    private sealed class Scope : IDisposable
    {
        private readonly string? _previous = Environment.GetEnvironmentVariable(HostPaths.UserDataVariable);

        public Scope()
        {
            Root = Path.Combine(Path.GetTempPath(), "rg-link-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, Root);
        }

        public string Root { get; }

        public string Sub(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

        public DirectoryHostContent Content() => new(GameHostScenarios.FindClientRoot(), Sub("godot"));

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, _previous);
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
