using System.Numerics;
using System.Reflection;
using RacingGame.Audio;
using RacingGame.Controls;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;
using ReplayCommand = RacingGame.Host.ReplayCommand;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence des entrées : <see cref="HostCommands"/> donne le même état d'hôte que les appels directs sur
/// <see cref="CameraRig"/> et que <c>SendAction</c> ; <see cref="HostEvents"/> restitue dans l'ordre actions, avis et messages de cockpit ;
/// les DTO jumeaux égalent les originaux par réflexion ; aucune allocation par appel.
/// </summary>
internal static class FrontiereEntreesScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "imola_2024";
    private const float Dt = 1f / 60f;

    // Valeurs de HostAction relevées avant migration puis figées.
    private static readonly (string Name, int Value)[] ActionReferences =
    [
        ("ResetAttempt", 0), ("NextCameraView", 1), ("ToggleFreeCamera", 2), ("ToggleTelemetryPanel", 3), ("ToggleFfbPanel", 4),
        ("ToggleSuspensionHub", 5), ("ToggleInputHud", 6), ("DashboardPageNext", 7), ("DashboardPagePrevious", 8), ("BeginEditing", 9),
        ("EndEditing", 10), ("ReplayTogglePause", 11), ("ReplaySpeedUp", 12), ("ReplaySpeedDown", 13),
    ];

    public static void Verify()
    {
        VerifyTwins();
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-frontiere-entrees-"));
        Directory.CreateDirectory(root);
        try
        {
            VerifyCamera(root);
            VerifyEvents(root);
            VerifyReplay(root);
            VerifyPausedAudio(root);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void VerifyTwins()
    {
        Twin(typeof(FreeCameraInput), typeof(FreeCameraCommand), "Op", "A", "B");
        Twin(typeof(ViewerPose), typeof(ViewerCommand));
        // KeychainContacts (plan 73) est une commande de trousseau, pas une ancre de caméra.
        Twin(typeof(CameraAnchors), typeof(AnchorsCommand), "SideMirrorLeft", "SideMirrorRight", "HeadOffset", "HeadPitchDownRad", "HeadRollLeftRad", "KeychainContacts");
        string[] names = Enum.GetNames<HostAction>();
        Require(names.Length == ActionReferences.Length, $"HostAction : {names.Length} valeurs au lieu de {ActionReferences.Length}");
        foreach ((string name, int value) in ActionReferences)
            Require(Enum.IsDefined(typeof(HostAction), name) && (int)Enum.Parse<HostAction>(name) == value, $"HostAction.{name} doit valoir {value}");
    }

    private static void Twin(Type original, Type twin, params string[] extras)
    {
        static Dictionary<string, Type> Members(Type type) => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && p.Name != "EqualityContract").ToDictionary(p => p.Name, p => p.PropertyType);
        Dictionary<string, Type> o = Members(original), t = Members(twin);
        foreach ((string name, Type type) in o)
            Require(t.TryGetValue(name, out Type? found) && found == type, $"{twin.Name} : membre {name} ({type.Name}) absent ou de type différent");
        string[] added = t.Keys.Where(name => !o.ContainsKey(name)).Order(StringComparer.Ordinal).ToArray();
        Require(added.SequenceEqual(extras.Order(StringComparer.Ordinal)), $"{twin.Name} : membres en plus [{string.Join(", ", added)}], attendu [{string.Join(", ", extras)}]");
    }

    private static GameHost NewHost(string root, string? replayPath = null) => GameHost.Create(new HostOptions
    {
        Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), Path.Combine(root, HeadlessEnvironment.UniqueName()), HostEngine.Godot),
        VehicleId = VehicleId,
        StageId = StageId,
        ReplayPath = replayPath,
    });

    private static void VerifyCamera(string root)
    {
        using GameHost a = NewHost(root), b = NewHost(root);
        a.Compose();
        b.Compose();
        HostCommands commands = a.Commands;
        CameraRig direct = b.Camera;
        Vector3 hood = new(.6f, 0f, 1f), interior = new(.1f, .35f, 1.1f), rear = new(-2.2f, 0f, 1.1f);
        CameraFrame frame = new(new Vector3(10f, 2f, .3f), Quaternion.Identity, new Vector3(25f, 0f, 0f), hood, interior, rear);
        int compared = 0;

        void Step(string label)
        {
            CameraPose pa = a.Camera.Update(in frame, a.FreeInput, Dt), pb = direct.Update(in frame, b.FreeInput, Dt);
            Require(pa == pb, $"{label} : pose {pa} au lieu de {pb}");
            CameraView va = commands.CameraState, vb = default;
            FrameViewBuilder.FillCamera(direct, new EngineCoordinates(EngineAxes.Godot), ref vb);
            Require(va.ViewIndex == vb.ViewIndex && va.SeatForwardMeters == vb.SeatForwardMeters && va.SeatUpMeters == vb.SeatUpMeters
                && va.FreeActive == vb.FreeActive && va.FreeFlying == vb.FreeFlying && va.LookingBack == vb.LookingBack
                && va.FreeDistanceMeters == vb.FreeDistanceMeters && va.FreeElevationDegrees == vb.FreeElevationDegrees
                && va.FreePivot == vb.FreePivot, $"{label} : état de la caméra");
            compared++;
        }

        void Both(string label, FreeCameraCommand command, Action<CameraRig> apply)
        {
            commands.SetFreeCamera(in command);
            apply(direct);
            for (int i = 0; i < 4; i++) Step($"{label} {i}");
        }

        // Ancrages : les deux voies, puis comparaison des réglages de la caisse lus par la caméra.
        AnchorsCommand anchors = new(hood, interior, rear, new Vector3(.2f, .8f, .9f), new Vector3(.2f, -.8f, .9f), new Vector3(.01f, .02f, .03f), .04f, .05f);
        commands.SetAnchors(in anchors);
        b.Anchors = new CameraAnchors(hood, interior, rear);
        direct.SideMirrorsIso = (anchors.SideMirrorLeft!.Value, anchors.SideMirrorRight!.Value);
        direct.HeadOffsetIso = anchors.HeadOffset;
        direct.HeadPitchDownRadians = anchors.HeadPitchDownRad;
        direct.HeadRollLeftRadians = anchors.HeadRollLeftRad;
        Require(a.Anchors == b.Anchors && a.Camera.SideMirrorsIso == direct.SideMirrorsIso && a.Camera.HeadOffsetIso == direct.HeadOffsetIso
            && a.Camera.HeadPitchDownRadians == direct.HeadPitchDownRadians && a.Camera.HeadRollLeftRadians == direct.HeadRollLeftRadians, "ancrages");
        commands.SetAnchors(anchors with { SideMirrorRight = null, Interior = null });
        Require(a.Anchors.Interior is null && a.Camera.SideMirrorsIso is null, "ancrages : présence du siège et des rétroviseurs");
        commands.SetAnchors(in anchors);

        // Entrées continues : mémorisées telles quelles, une opération ponctuelle n'y touche pas.
        FreeCameraCommand input = new(true, new Vector3(1f, 0f, -1f), true, false);
        commands.SetFreeCamera(in input);
        Require(a.FreeInput == new FreeCameraInput(true, new Vector3(1f, 0f, -1f), true, false), "entrées continues");
        commands.SetFreeCamera(new FreeCameraCommand(Op: FreeCameraOp.Zoom, A: 1f));
        Require(a.FreeInput == new FreeCameraInput(true, new Vector3(1f, 0f, -1f), true, false), "une opération ponctuelle laisse les entrées continues");
        commands.SetFreeCamera(default);
        Require(a.FreeInput == default, "entrées continues remises à zéro");

        // Séquence : actions et opérations ponctuelles, dans le même ordre sur les deux hôtes.
        for (int i = 0; i < 3; i++) Step("poursuite");
        commands.Send(HostAction.NextCameraView);
        direct.ToggleView();
        for (int i = 0; i < 6; i++) Step("vue suivante");
        commands.Send(HostAction.ToggleFreeCamera);
        direct.ToggleFreeCamera();
        for (int i = 0; i < 6; i++) Step("caméra libre");
        Require(commands.CameraState.FreeActive != 0, "la caméra libre doit être active");
        Both("zoom", new(Op: FreeCameraOp.Zoom, A: 2f), r => r.FreeZoom(2f));
        Both("angles", new(Op: FreeCameraOp.AddAngles, A: .3f, B: -.2f), r => r.FreeAddAngles(.3f, -.2f));
        Both("regard", new(Op: FreeCameraOp.Look, A: 12f, B: -5f), r => r.FreeLook(12f, -5f));
        Both("panoramique", new(Op: FreeCameraOp.Pan, A: -7f, B: 3f), r => r.FreePan(-7f, 3f));
        Both("FOV", new(Op: FreeCameraOp.AdjustFov, A: -1f), r => r.FreeAdjustFov(-1f));
        Both("vol", new(Op: FreeCameraOp.SetMode, A: 1f), r => r.FreeSetMode(true));
        Require(commands.CameraState.FreeFlying != 0, "le vol libre doit être publié");
        Both("vitesse de vol", new(Op: FreeCameraOp.AdjustFlySpeed, A: 2f), r => r.FreeAdjustFlySpeed(2f));
        Both("déplacement", new(FlyAxes: new Vector3(0f, -1f, .2f), Op: FreeCameraOp.Fly, A: .1f), r => r.FreeFly(new Vector3(0f, -1f, .2f), false, false, .1f));
        Both("calage", new(Op: FreeCameraOp.Snap), r => r.FreeSnap());
        Both("repère voiture", new(Op: FreeCameraOp.ToggleCarFrame), r => r.FreeToggleCarFrame());
        Both("bascule du mode", new(Op: FreeCameraOp.ToggleMode), r => r.FreeToggleMode());
        Both("remise à zéro", new(Op: FreeCameraOp.Reset), r => r.ResetFreeCamera());
        Both("FOV intérieur", new(Op: FreeCameraOp.InteriorFov, A: 55f), r => r.InteriorFovDegrees = 55f);
        Both("FOV capot", new(Op: FreeCameraOp.HoodFov, A: 60f), r => r.HoodFovDegrees = 60f);
        Both("retour", new(Op: FreeCameraOp.ToggleFree), r => r.ToggleFreeCamera());
        Require(commands.CameraState.FreeActive == 0, "la sortie de la caméra libre doit être publiée");
        Both("vue", new(Op: FreeCameraOp.ToggleView), r => r.ToggleView());

        // Fenêtre : pose affichée et vitesse de la boucle.
        Require(a.Viewer is null, "pose affichée absente avant le premier appel");
        ViewerCommand viewer = new(new Vector3(1f, 2f, 3f), new Vector3(0f, 0f, -1f), new Vector3(0f, 1f, 0f));
        commands.SetViewer(in viewer);
        b.SetViewerPose(new ViewerPose(viewer.Position, viewer.Forward, viewer.Up));
        Require(a.Viewer == b.Viewer && a.Viewer == new ViewerPose(viewer.Position, viewer.Forward, viewer.Up), "pose affichée");
        commands.SetTimeScale(2.5f);
        Require(a.LoopTimeScale == 2.5d && b.LoopTimeScale == 1d, "vitesse de la boucle");
        commands.SetTimeScale(100f);
        Require(a.LoopTimeScale == RacingGame.Session.RealtimePhysicsLoop.MaxTimeScale, "vitesse bornée par la boucle");
        bool refused = false;
        try { commands.SetTimeScale(float.NaN); }
        catch (ArgumentOutOfRangeException) { refused = true; }
        Require(refused, "vitesse non finie refusée comme en appel direct");

        // Aucune allocation par appel (hôte non démarré, chemin courant).
        FreeCameraCommand none = new(true, Vector3.UnitX, false, true);
        for (int i = 0; i < 50; i++) Cycle();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Cycle();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"les appels ont alloué {allocated} octets sur 1000 séquences (attendu 0)");
        Console.WriteLine($"  entrées : {compared} états de caméra comparés, 0 octet par séquence d'appels");

        void Cycle()
        {
            commands.SetFreeCamera(in none);
            commands.SetViewer(in viewer);
            commands.SetAnchors(in anchors);
            commands.SetTimeScale(1f);
            commands.Send(HostAction.NextCameraView);
            commands.SetFocused(true);
            a.RaiseNotice("Pause");
            a.OnSideAction(ControlActionKind.Telemetry);
            while (a.Events.TryDequeueEvent(out HostEvent _)) { }
        }
    }

    private static void VerifyEvents(string root)
    {
        using GameHost host = NewHost(root);
        host.Compose();
        HostEvents events = host.Events;
        Require(!events.TryDequeueEvent(out _), "file vide au départ");
        const string Mirror = "Rétroviseur Gauche  +1.0° / -2.0°";
        host.RaiseNotice("Caméra libre · Orbite");
        host.RaiseCockpitMessage("ABS 3");
        host.OnSideAction(ControlActionKind.Telemetry);
        host.RaiseNotice(Mirror);
        host.OnSideAction(ControlActionKind.DashboardPageNext);
        host.OnSideAction(ControlActionKind.DashboardPagePrevious);
        host.OnSideAction(ControlActionKind.Camera);
        host.RaiseNotice("Réglage — " + new string('é', 80));
        (HostEventKind Kind, HostAction Action, string Text)[] expected =
        [
            (HostEventKind.Notice, 0, "Caméra libre · Orbite"), (HostEventKind.Cockpit, 0, "ABS 3"),
            (HostEventKind.Action, HostAction.ToggleTelemetryPanel, ""),
            (HostEventKind.Notice, 0, Mirror), (HostEventKind.Action, HostAction.DashboardPageNext, ""),
            (HostEventKind.Action, HostAction.DashboardPagePrevious, ""),
        ];
        foreach ((HostEventKind kind, HostAction action, string text) in expected)
        {
            Require(events.TryDequeueEvent(out HostEvent e), $"événement attendu : {kind} {text}");
            Require(e.Kind == (int)kind, $"ordre : {e.Kind} au lieu de {(int)kind} ({text})");
            if (kind == HostEventKind.Action) Require(e.Action == (int)action, $"action {e.Action} au lieu de {(int)action}");
            else Require(e.Text.Text() == text, $"texte « {e.Text.Text()} » au lieu de « {text} »");
        }
        Require(events.TryDequeueEvent(out HostEvent last) && last.Kind == (int)HostEventKind.Notice, "dernier avis");
        string cut = last.Text.Text();
        Require(cut.Length is > 20 and < 64 && cut.StartsWith("Réglage — é", StringComparison.Ordinal) && !cut.Contains('�'),
            $"avis long : tronqué sur une frontière de caractère ({cut.Length} caractères)");
        Require(!events.TryDequeueEvent(out _), "file vidée");

        // Débordement : le plus ancien est perdu, l'ordre des autres est conservé.
        for (int i = 0; i < HostEvents.Capacity + 5; i++) host.RaiseNotice($"n{i}");
        Require(events.TryDequeueEvent(out HostEvent first) && first.Text.Text() == "n5", "débordement : les plus anciens sont perdus");
    }

    private static void VerifyReplay(string root)
    {
        string path;
        using (GameHost probe = NewHost(root))
        {
            probe.Compose();
            ReplayFile file = new(new ReplayHeader { VehicleId = VehicleId, StageId = StageId, PhysicsHz = 1000 }, probe.Spawn,
                new DriverInputs[2000]);
            path = Path.Combine(root, "entrees.rgreplay");
            using FileStream stream = File.Create(path);
            file.Write(stream);
        }
        using GameHost a = NewHost(root, path), b = NewHost(root, path);
        a.Start();
        b.Start();
        // (commande de la façade, action directe, vitesse attendue, pause attendue, avis attendu)
        (ReplayCommand Command, HostAction Action, double Scale, bool Paused, string Notice)[] sequence =
        [
            (new(ReplayCommandKind.TogglePause), HostAction.ReplayTogglePause, 1d, true, "Pause"),
            (new(ReplayCommandKind.SpeedUp), HostAction.ReplaySpeedUp, 2d, true, "Vitesse ×2"),
            (new(ReplayCommandKind.SpeedUp), HostAction.ReplaySpeedUp, 4d, true, "Vitesse ×4"),
            (new(ReplayCommandKind.SpeedUp), HostAction.ReplaySpeedUp, 4d, true, "Vitesse ×4"),
            (new(ReplayCommandKind.SpeedDown), HostAction.ReplaySpeedDown, 2d, true, "Vitesse ×2"),
            (new(ReplayCommandKind.SetSpeed, 0f), HostAction.ReplaySpeedDown, 0.25d, true, "Vitesse ×0.25"),
            (new(ReplayCommandKind.TogglePause), HostAction.ReplayTogglePause, 0.25d, false, "Lecture"),
        ];
        foreach ((ReplayCommand command, HostAction action, double scale, bool paused, string notice) in sequence)
        {
            a.Commands.Replay(in command);
            if (command.Kind == ReplayCommandKind.SetSpeed)
            {
                // Direct : trois crans vers le bas depuis ×2 (index 3 vers 0).
                for (int i = 0; i < 3; i++) b.SendAction(action);
            }
            else b.SendAction(action);
            Require(a.Replay is { } sa && b.Replay is { } sb && sa == sb, $"{command.Kind} : état du rejeu {a.Replay} contre {b.Replay}");
            ReplayStatus status = a.Replay!.Value;
            Require(status.TimeScale == scale && status.UserPaused == paused, $"{command.Kind} : vitesse {status.TimeScale}, pause {status.UserPaused}");
            bool dequeued = a.Events.TryDequeueEvent(out HostEvent e);
            Require(dequeued && e.Kind == (int)HostEventKind.Notice && e.Text.Text() == notice, $"{command.Kind} : avis « {e.Text.Text()} » au lieu de « {notice} »");
            while (b.Events.TryDequeueEvent(out _)) { }
        }
        long attempt = a.RequestedAttempt;
        a.Commands.Replay(new ReplayCommand(ReplayCommandKind.Restart));
        HeadlessEnvironment.Until(() => a.RequestedAttempt > attempt, "redémarrage : un nouvel essai est demandé");
        Require(a.RequestedAttempt > attempt, "redémarrage : un nouvel essai est demandé");
        Console.WriteLine($"  entrées : rejeu, {sequence.Length} commandes égales aux actions directes");
    }

    /// <summary>Le son se tait quand la boucle est suspendue (écran des commandes, pause du rejeu) et reprend avec elle.</summary>
    private static void VerifyPausedAudio(string root)
    {
        RecordingAudioBackend audio = new();
        string path = Path.Combine(root, "entrees.rgreplay");
        foreach (string? replay in new[] { null, path })
        {
            SteppedHost pace = new();
            using GameHost host = GameHost.Create(new HostOptions
            {
                LoopOptions = pace.LoopOptions,
                Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), Path.Combine(root, HeadlessEnvironment.UniqueName()), HostEngine.Godot),
                VehicleId = VehicleId,
                StageId = StageId,
                ReplayPath = replay,
                AudioBackendFactory = () => audio,
            });
            using SteppedHost running = pace.Start(host);
            FrameView view = default;
            // Deux images : le pilote du rejeu suspend la boucle après la mise à jour audio de la première.
            void Check(bool paused, string label)
            {
                pace.Image(Dt, ref view);
                pace.Image(Dt, ref view);
                Require(audio.Paused == paused, $"{label} : audio {(audio.Paused ? "en pause" : "actif")}");
            }
            HostAction pause = replay is null ? HostAction.BeginEditing : HostAction.ReplayTogglePause;
            HostAction resume = replay is null ? HostAction.EndEditing : HostAction.ReplayTogglePause;
            string mode = replay is null ? "jeu" : "rejeu";
            Check(false, $"{mode} en cours");
            host.SendAction(pause);
            Check(true, $"{mode} en pause");
            host.SendAction(resume);
            Check(false, $"{mode} repris");
        }
        Console.WriteLine("  entrées : audio suspendu en pause, en jeu et en rejeu");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
