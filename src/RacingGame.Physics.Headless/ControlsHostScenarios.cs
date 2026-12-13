using RacingGame.Controls;
using RacingGame.Host;
using ShiftRefusal = RacingGame.Session.Driving.ShiftRefusal;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « contrôles : ». Périphériques simulés (aucun matériel), dossiers temporaires
/// (<c>RACINGGAME_USERDATA</c>), fenêtre nulle.
/// </summary>
internal static class ControlsHostScenarios
{
    private const string Pedals = "simulated:pedals", Base = "simulated:base", Rim = "simulated:rim";

    public static void Verify()
    {
        Profils(); Capture(); Conflit(); Calibration(); EquivalenceEcran(); Suspension(); TestEffet(); FfbParCatalogue(); TelemetrieFfb(); Presentation();
    }

    private sealed class Scope : IDisposable
    {
        private readonly string? _previous = Environment.GetEnvironmentVariable(HostPaths.UserDataVariable);

        public Scope()
        {
            Root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-controles-"));
            Directory.CreateDirectory(Root);
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, Root);
            Backend = NewBackend();
        }

        private bool _opened;

        /// <summary>Fermer un <see cref="HostUserData"/> libère son backend (liste des périphériques vidée) : une réouverture reçoit des périphériques neufs.</summary>
        private SimulatedControlBackend NewBackend()
        {
            SimulatedControlBackend backend = new();
            Add(backend, "base", "Base de direction simulée", [Axis(0, "Direction", -32768, 32767)], [new FfbActuator(0, "Direction")]);
            Add(backend, "rim", "Palettes et boutons simulés", [Button(0, "Palette +"), Button(1, "Palette −"), Button(2, "Bouton"), Button(3, "Démarreur")], []);
            Add(backend, "pedals", "Pédalier simulé", [Axis(0, "Accélérateur"), Axis(1, "Frein"), Axis(2, "Embrayage")], []);
            backend.SetInput("base", InputKind.Axis, 0, 0f);
            return backend;
        }

        public string Root { get; }
        public SimulatedControlBackend Backend { get; private set; }
        public DirectoryHostContent Content() => new(GameHostScenarios.FindClientRoot(), Directory.CreateDirectory(Path.Combine(Root, "godot")).FullName);
        public string ControlsFile => Path.Combine(HostPaths.UserDataDirectory(HostEngine.Godot), "controls", ProfileStore.FileName);
        public HostUserData Open(TimeProvider? clock = null)
        {
            if (_opened) Backend = NewBackend();
            _opened = true;
            return HostUserData.Open(Content(), 0, null, [Backend], clock);
        }

        private static void Add(SimulatedControlBackend backend, string id, string name, InputElement[] inputs, FfbActuator[] actuators) =>
            backend.Connect(new ControlDevice(new DeviceIdentity(SimulatedControlBackend.BackendId, id, id, name), inputs, actuators));

        private static InputElement Axis(int code, string name, float min = 0, float max = 65535) => new(InputKind.Axis, code, name, min, max);
        private static InputElement Button(int code, string name) => new(InputKind.Button, code, name, 0, 1);

        public void Dispose()
        {
            Backend.Dispose();
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, _previous);
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Settle(HostUserData data, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.05) data.Update(0.05);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Profils()
    {
        using Scope scope = new();
        using (HostUserData data = scope.Open())
        {
            HostControls controls = data.Controls;
            Settle(data, 0.2);
            Require(controls.DuplicateProfile("Essai") == HostControlsResult.Applied, "DuplicateProfile(\"Essai\") → Applied");
            Require(controls.DuplicateProfile("essai") == HostControlsResult.Rejected && controls.Messages.Count > 0, "nom déjà pris (sans casse) → Rejected et Messages");
            Require(controls.SelectProfile("00000000-0000-0000-0000-000000000001") == HostControlsResult.Rejected, "SelectProfile inconnu → Rejected");
            data.Flush();
        }
        using (HostUserData reopened = scope.Open())
            Require(reopened.Controls.Profiles.Any(p => p.Name == "Essai"), "« Essai » présent après réouverture");
        using UserDataLock? other = UserDataLock.TryAcquire(HostPaths.UserDataDirectory(HostEngine.Godot));
        using HostUserData readOnly = scope.Open();
        readOnly.Update(1d);
        Require(readOnly.IsReadOnly && readOnly.Controls.DuplicateProfile("Autre") == HostControlsResult.ReadOnly, "lecture seule → ReadOnly");
    }

    public static void Capture()
    {
        using Scope scope = new();
        using (HostUserData data = scope.Open())
        {
            HostControls controls = data.Controls;
            Settle(data, 0.2);
            controls.BeginCapture("Throttle", HostBindingSlot.Axis);
            Require(controls.Capture.Phase == HostCapturePhase.Baseline, "BeginCapture : Baseline");
            Settle(data, 0.6);
            Require(controls.Capture.Phase == HostCapturePhase.Listen, "après 0,55 s : Listen");
            scope.Backend.SetInput("pedals", InputKind.Axis, 0, 60000f);
            Settle(data, 0.4);
            Require(controls.Capture.Phase == HostCapturePhase.Measure && controls.Capture.MeasureSteps == 2, "axe bougé : Measure en 2 points");
            scope.Backend.SetInput("pedals", InputKind.Axis, 0, 0f);
            Settle(data, 0.3);
            controls.ConfirmMeasure();
            scope.Backend.SetInput("pedals", InputKind.Axis, 0, 65535f);
            Settle(data, 0.3);
            controls.ConfirmMeasure();
            Require(controls.Capture.Phase == HostCapturePhase.Idle && controls.GetBindings("Throttle").Axis is not null, "mesure finie : liaison écrite");
            data.Flush();
        }
        using (HostUserData reopened = scope.Open())
            Require(reopened.Controls.GetBindings("Throttle").Axis?.DeviceId == Pedals, "liaison relue après réouverture");

        // Échap n'est jamais un candidat : il annule la capture.
        using (HostUserData data = scope.Open())
        {
            HostControls controls = data.Controls;
            Settle(data, 0.2);
            controls.BeginCapture("Camera", HostBindingSlot.Primary);
            Settle(data, 0.6);
            controls.NotifyKeyPress(HostKeys.Escape);
            Settle(data, 0.1);
            Require(controls.Capture.Phase == HostCapturePhase.Idle, "Échap : capture annulée, jamais candidate");
            // Périphérique débranché : capture annulée.
            controls.BeginCapture("Brake", HostBindingSlot.Axis);
            Settle(data, 0.6);
            scope.Backend.Disconnect("pedals");
            Settle(data, 0.2);
            Require(controls.Capture.Phase == HostCapturePhase.Idle, "périphérique débranché : Idle");
        }
    }

    public static void Conflit()
    {
        using Scope scope = new();
        using HostUserData data = scope.Open();
        HostControls controls = data.Controls;
        Settle(data, 0.2);
        Bind(scope, data, "Reset");
        Require(controls.GetBindings("Reset").Primary?.DeviceId == Rim, "Reset lié au bouton du rim");
        data.Flush();
        string before = File.ReadAllText(scope.ControlsFile);
        controls.BeginCapture("Camera", HostBindingSlot.Primary);
        Settle(data, 0.6);
        scope.Backend.SetInput("rim", InputKind.Button, 2, 1f);
        Settle(data, 0.4);
        Require(controls.Capture.Phase == HostCapturePhase.Conflict && controls.Capture.ConflictActionId == "Reset", "bouton déjà lié : Conflict sur Reset");
        data.Flush();
        Require(File.ReadAllText(scope.ControlsFile) == before, "Conflict : rien n'est écrit");
        Require(controls.ResolveConflict(true) == HostControlsResult.Applied, "ResolveConflict(true) → Applied");
        data.Flush();
        Require(controls.GetBindings("Reset").Primary is null && controls.GetBindings("Camera").Primary?.DeviceId == Rim, "l'autre action perd sa liaison, les deux changements écrits");
        scope.Backend.SetInput("rim", InputKind.Button, 2, 0f);
        Settle(data, 0.1);
        string written = File.ReadAllText(scope.ControlsFile);
        controls.BeginCapture("Reset", HostBindingSlot.Primary);
        Settle(data, 0.6);
        scope.Backend.SetInput("rim", InputKind.Button, 2, 1f);
        Settle(data, 0.4);
        Require(controls.Capture.Phase == HostCapturePhase.Conflict, "second conflit");
        controls.ResolveConflict(false);
        data.Flush();
        Require(controls.Capture.Phase == HostCapturePhase.Idle && File.ReadAllText(scope.ControlsFile) == written, "ResolveConflict(false) : rien n'est écrit");
    }

    private static void Bind(Scope scope, HostUserData data, string actionId)
    {
        data.Controls.BeginCapture(actionId, HostBindingSlot.Primary);
        Settle(data, 0.6);
        scope.Backend.SetInput("rim", InputKind.Button, 2, 1f);
        Settle(data, 0.4);
        scope.Backend.SetInput("rim", InputKind.Button, 2, 0f);
        Settle(data, 0.1);
    }

    public static void Calibration()
    {
        using Scope scope = new();
        using (HostUserData data = scope.Open())
        {
            HostControls controls = data.Controls;
            Settle(data, 0.2);
            controls.BeginCapture("Steering", HostBindingSlot.Axis);
            Settle(data, 0.6);
            scope.Backend.SetInput("base", InputKind.Axis, 0, 20000f);
            Settle(data, 0.4);
            Require(controls.Capture.Phase == HostCapturePhase.Measure && controls.Capture.MeasureSteps == 3, "volant : Measure en 3 points");
            Measure(scope, data, -32768f, 0f, 32767f);
            Require(controls.GetBindings("Steering").IsSteering && controls.GetBindings("Steering").Axis is not null, "volant calibré");
            controls.BeginCalibration("Steering");
            Measure(scope, data, -20000f, 500f, 20000f);
            data.Flush();
            Require(controls.SetAxisTuning("Steering", 5f, 5f, false) == HostControlsResult.Rejected && controls.Messages.Count > 0, "SetAxisTuning hors plage → Rejected");
            Require(controls.SetAxisTuning("Steering", 0.05f, 0.05f, true) == HostControlsResult.Applied, "SetAxisTuning valide → Applied");
            data.Flush();
        }
        using HostUserData reopened = scope.Open();
        HostActionBindings steering = reopened.Controls.GetBindings("Steering");
        Require(steering.Axis is not null && steering.Inverted && Math.Abs(steering.StartDeadzone - 0.05f) < 1e-6f, "calibration et réglage relus après réouverture");
    }

    private static void Measure(Scope scope, HostUserData data, float left, float center, float right)
    {
        foreach (float value in new[] { left, center, right })
        {
            scope.Backend.SetInput("base", InputKind.Axis, 0, value);
            Settle(data, 0.3);
            data.Controls.ConfirmMeasure();
        }
        Require(data.Controls.Capture.Phase == HostCapturePhase.Idle, "trois points confirmés : Idle");
    }

    public static void EquivalenceEcran()
    {
        using Scope scope = new();
        string reference = Path.Combine(scope.Root, "reference");
        string initial;
        using (HostUserData data = scope.Open()) { data.Flush(); initial = File.ReadAllText(scope.ControlsFile); }
        Directory.CreateDirectory(Path.Combine(reference, "controls"));
        File.WriteAllText(Path.Combine(reference, "controls", ProfileStore.FileName), initial);

        // Une action de chaque groupe : axe (Throttle), commande de conduite (Reset), vue (Camera).
        using (HostUserData data = scope.Open())
        {
            Settle(data, 0.2);
            foreach (string action in new[] { "Throttle", "Reset", "Camera" })
                Require(data.Controls.ClearBinding(action, action == "Throttle" ? HostBindingSlot.Axis : HostBindingSlot.Primary) == HostControlsResult.Applied, $"ClearBinding({action})");
            data.Flush();
        }
        using ControlsService service = new(new ControlsServiceOptions { UserDataDirectory = reference, KeyboardElements = [], Backends = [scope.Backend] });
        ControlProfile draft = service.ActiveProfile.Clone();
        // Comme l'écran d'origine : une liaison vidée est retirée du profil (ControlProfile.SetBindings), pas conservée vide.
        foreach (ControlActionKind kind in new[] { ControlActionKind.Throttle, ControlActionKind.Reset, ControlActionKind.Camera })
        {
            ActionBindings bindings = draft.Bindings.First(b => b.Action.Kind == kind);
            draft.SetBindings(kind == ControlActionKind.Throttle ? bindings with { Axis = null } : bindings with { Primary = null });
        }
        Require(service.Apply(draft) is null, "ControlsService.Apply refuse le profil de référence");
        service.Flush();
        Require(File.ReadAllText(scope.ControlsFile) == File.ReadAllText(Path.Combine(reference, "controls", ProfileStore.FileName)),
            "controls-profiles.json écrit par HostControls égal à celui de ControlsService.Apply");
    }

    public static void Suspension()
    {
        using Scope scope = new();
        using HostUserData data = scope.Open();
        HostControls controls = data.Controls;
        Settle(data, 0.2);
        Require(!controls.IsSuspended && controls.Devices.Count > 0, "sans verrou tiers : périphériques ouverts");
        controls.BeginCapture("Throttle", HostBindingSlot.Axis);
        using UserDataLock? other = UserDataLock.TryAcquire(HostPaths.UserDataDirectory(HostEngine.Unreal));
        data.Update(0.1);
        Require(controls.IsSuspended && controls.Devices.Count == 0 && controls.Capture.Phase == HostCapturePhase.Idle, "verrou d'un autre moteur : suspendu, sans périphérique, capture annulée");
        other?.Dispose();
        data.Update(0.1);
        Require(!controls.IsSuspended && controls.Devices.Count > 0, "verrou rendu : périphériques revenus");
    }

    public static void TestEffet()
    {
        using Scope scope = new();
        VirtualClock clock = new();
        using HostUserData data = scope.Open(clock);
        HostControls controls = data.Controls;
        Settle(data, 0.2);
        data.Options.Set("ffb.mode", OptionValue.Of(nameof(FfbMode.Simulated)));
        Require(controls.SelectFeedbackOutput(Base, 0) == HostControlsResult.Applied, "sortie simulée sélectionnée");
        Require(controls.StartFeedbackTest() && controls.IsFeedbackTestRunning, "StartFeedbackTest vrai");
        Settle(data, 0.9);
        Require(controls.IsFeedbackTestRunning, "essai en cours tant que 0,8 s ne sont pas écoulées");
        clock.Consume(clock.Ticks(0.9));
        HeadlessEnvironment.Until(() => !controls.IsFeedbackTestRunning, "arrêt après 0,8 s");
        data.Update(0.05);
        Require(!controls.IsFeedbackTestRunning, "arrêt après 0,8 s");
        Require(controls.StartFeedbackTest(), "second test");
        controls.SetFocused(false);
        data.Update(0.05);
        Require(!controls.IsFeedbackTestRunning, "SetFocused(false) arrête le test");
        controls.SetFocused(true);
        data.Options.Set("ffb.mode", OptionValue.Of(nameof(FfbMode.Disabled)));
        Require(!controls.StartFeedbackTest(), "ffb.mode désactivé : StartFeedbackTest faux");
    }

    public static void FfbParCatalogue()
    {
        using Scope scope = new();
        using HostUserData data = scope.Open();
        HostControls controls = data.Controls;
        Settle(data, 0.2);
        string first = controls.ActiveProfileId;
        Require(data.Options.Set("ffb.gain", OptionValue.Of(55)).Status == OptionSetStatus.Applied, "ffb.gain écrit dans le profil actif");
        Require(controls.NewProfile("Autre") == HostControlsResult.Applied, "NewProfile");
        string second = controls.ActiveProfileId;
        data.Options.Set("ffb.gain", OptionValue.Of(30));
        long revision = controls.Revision;
        Require(controls.SelectProfile(first) == HostControlsResult.Applied && controls.Revision != revision, "SelectProfile change Revision");
        Require(data.Options.GetState("ffb.gain").Value.Number == 55, "après SelectProfile, ffb.gain suit le profil (55)");
        controls.SelectProfile(second);
        Require(data.Options.GetState("ffb.gain").Value.Number == 30, "ffb.gain du second profil (30)");
    }

    /// <summary>HUD de télémétrie actif : <c>FfbTelemetryCount</c> croît ; inactif : 0 ; aucun octet alloué par <c>Tick</c>.</summary>
    public static void TelemetrieFfb()
    {
        SimulatedControlBackend simulated = new();
        simulated.Connect(new ControlDevice(new DeviceIdentity(SimulatedControlBackend.BackendId, "base", "base", "Base simulée"),
            [new InputElement(InputKind.Axis, 0, "Direction", -32768, 32767)], [new FfbActuator(0, "Direction")]));
        simulated.Connect(new ControlDevice(new DeviceIdentity(SimulatedControlBackend.BackendId, "rim", "rim", "Boutons simulés"),
            [new InputElement(InputKind.Button, 0, "Bouton", 0, 1), new InputElement(InputKind.Button, 1, "Bouton 2", 0, 1)], []));
        using PauseScenarios.Rig rig = new(replay: false, backend: simulated);
        GameHost host = rig.Host;
        FrameView view = default;
        rig.Frames(10);
        for (int i = 0; i < 10; i++) host.UpdateControls(1d / 60d);
        Require(host.Controls.Devices.Count >= 3, "périphériques simulés présents (clavier compris)");
        // RefreshSamples (par ControlsService.Update) : aucune allocation tant que la liste des périphériques ne change pas.
        // Le reste de Update (mappeur de commandes, réglages de cockpit) alloue encore : la mesure vise RefreshSamples seule, par délégué sur la méthode privée.
        Action refresh = (Action)Delegate.CreateDelegate(typeof(Action), host.Controls,
            typeof(ControlsService).GetMethod("RefreshSamples", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!);
        for (int i = 0; i < 10; i++) refresh();
        long samplesBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 30; i++) refresh();
        long samplesAllocated = GC.GetAllocatedBytesForCurrentThread() - samplesBefore;
        Require(samplesAllocated == 0, $"0 octet par ControlsService.Update (RefreshSamples) avec périphériques simulés (obtenu {samplesAllocated})");
        Require(host.Buffers.FfbTelemetryCount == 0, "HUD inactif : aucun point publié");
        host.OnSideAction(ControlActionKind.Telemetry);
        int previous = 0;
        for (int i = 0; i < 40; i++) rig.Frame(ref view);
        // Les points viennent du travailleur FFB (cadence réelle) : on attend l'état, sans compter ses passages.
        HeadlessEnvironment.Until(() =>
        {
            rig.Frame(ref view);
            return host.Buffers.FfbTelemetryCount > previous;
        }, "HUD actif : FfbTelemetryCount croît");
        int count = host.Buffers.FfbTelemetryCount;
        Require(count > previous, $"HUD actif : FfbTelemetryCount croît (obtenu {count})");
        Require(host.Buffers.FfbTelemetry.Length == count, "FfbTelemetry et FfbTelemetryCount concordent");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 30; i++) host.Tick(1d / 60d, ref view);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"0 octet par Tick avec le HUD actif (obtenu {allocated})");
        Require(view.TelemetryPanelVisible == 1, "HUD actif : TelemetryPanelVisible publié à 1");
        host.OnSideAction(ControlActionKind.Telemetry);
        host.Tick(1d / 60d, ref view);
        Require(host.Buffers.FfbTelemetryCount == 0 && view.TelemetryPanelVisible == 0, "HUD masqué par la même touche : plus de point publié, TelemetryPanelVisible à 0");
    }

    /// <summary>La transmission de l'image suit le profil actif ; le diagnostic de boîte est celui du service.</summary>
    public static void Presentation()
    {
        using PauseScenarios.Rig rig = new(replay: false);
        GameHost host = rig.Host;
        FrameView view = default;
        for (int i = 0; i < 10; i++) rig.Frame(ref view);
        Require(view.Version != 0, "image remplie");
        Require(view.Transmission == (byte)host.Controls.ActiveProfile.Transmission, "FrameView.Transmission = profil actif");
        Require(ReferenceEquals(host.Buffers.GearDiagnostic, host.Controls.GearDiagnostic) || host.Buffers.GearDiagnostic == host.Controls.GearDiagnostic,
            "HostBuffers.GearDiagnostic = valeur de ControlsService");
        Require(view.Ffb.SimulationHz == host.Controls.SimulationRate.FrequencyHz && view.Ffb.EffectiveFeedbackHz > 0, "FrameView.Ffb : cadences");
    }

    /// <summary>Marche arrière demandée accélérateur enfoncé : le motif du refus arrive au client, dans l'image (client natif) et dans les tampons (Godot).</summary>
    public static void GearRefusal()
    {
        using PauseScenarios.Rig rig = new(replay: false);
        GameHost host = rig.Host;
        ControlProfile draft = host.Controls.ActiveProfile.Clone();
        draft.Transmission = TransmissionMode.Sequential;
        draft.Bindings.Add(new ActionBindings(ControlActionKind.ShiftDown, Primary: new DigitalBinding(ControlDefaults.KeyboardDevice, HostKeys.Z)));
        string? error = host.Controls.Apply(draft);
        Require(error is null, $"profil séquentiel refusé : {error}");

        FrameView view = default;
        void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                host.UpdateControls(1d / 60d); // lecture des périphériques, comme le client à chaque image
                rig.Frame(ref view);
            }
        }

        Frames(5); // le profil appliqué n'écoute les touches qu'après les avoir vues relâchées
        rig.Held.Add(HostKeys.Up);
        Frames(20);
        Require(view.GearDiagnostic.Text().Length == 0, $"sans demande de rapport : motif vide, obtenu « {view.GearDiagnostic.Text()} »");
        // Boîte au point mort au départ : le rétrogradage demande la marche arrière.
        rig.Held.Add(HostKeys.Z);
        host.NotifyKeyPress(HostKeys.Z, host.Loop!.Clock.GetTimestamp()); // l'hôte écarte les appuis antérieurs au profil
        for (int i = 0; i < 100 && view.GearDiagnostic.Text().Length == 0; i++) Frames(1);
        string? reason = host.Controls.GearDiagnostic;
        Require(reason is not null && reason.Contains("accélérateur", StringComparison.Ordinal), $"refus attendu (accélérateur enfoncé), obtenu « {reason} »");
        Require(System.Text.Encoding.UTF8.GetByteCount(reason!) > 63, $"motif provoqué trop court pour prouver l'absence de troncature : « {reason} »");
        Require(view.GearDiagnostic.Text() == reason, $"FrameView.GearDiagnostic « {view.GearDiagnostic.Text()} » au lieu de « {reason} »");
        Require(host.Buffers.GearDiagnostic == reason, $"HostBuffers.GearDiagnostic « {host.Buffers.GearDiagnostic} » au lieu de « {reason} »");
        // Aucun motif possible n'est tronqué par le champ de l'image.
        foreach (ShiftRefusal refusal in Enum.GetValues<ShiftRefusal>())
        {
            string? text = ControlsService.RefusalText(refusal);
            Require(Utf8Text128.From(text).Text() == (text ?? ""), $"motif de {refusal} tronqué dans FrameView.GearDiagnostic : « {text} »");
        }
    }
}
