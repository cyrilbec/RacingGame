using System.Reflection;
using RacingGame.Controls;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « frontière : clavier de l'hôte », « frontière : rejeu » et « frontière : caméra libre ».
/// </summary>
internal static class InputFrontierScenarios
{
    private const double Dt = 1d / 60d;

    // Valeurs de « natif : touches » (NativeKeys, Godot 4), figées.
    private static readonly (string Name, int Code)[] OtherKeys =
    [
        ("Space", 32), ("Escape", 4194305), ("Tab", 4194306), ("Backspace", 4194308), ("Enter", 4194309),
        ("Left", 4194319), ("Up", 4194320), ("Right", 4194321), ("Down", 4194322),
        ("Shift", 4194325), ("Ctrl", 4194326), ("Alt", 4194328), ("KpSubtract", 4194435), ("KpAdd", 4194437),
    ];

    public static void Verify() { ClavierHote(); Rejeu(); CameraLibre(); }

    public static void ClavierHote()
    {
        // Constantes de HostKeys.
        Require(HostKeys.A == 65 && HostKeys.Z == 90 && HostKeys.Digit0 == 48 && HostKeys.Digit9 == 57 && HostKeys.F1 == 4194332 && HostKeys.F12 == 4194343,
            "HostKeys : lettres, chiffres et touches de fonction");
        Require(HostKeys.Space == 32 && HostKeys.Escape == 4194305 && HostKeys.Tab == 4194306 && HostKeys.Backspace == 4194308 && HostKeys.Enter == 4194309
            && HostKeys.Left == 4194319 && HostKeys.Up == 4194320 && HostKeys.Right == 4194321 && HostKeys.Down == 4194322
            && HostKeys.Shift == 4194325 && HostKeys.Ctrl == 4194326 && HostKeys.Alt == 4194328 && HostKeys.KpSubtract == 4194435 && HostKeys.KpAdd == 4194437
            && HostKeys.PageUp == 4194323 && HostKeys.PageDown == 4194324 && HostKeys.Home == 4194317 && HostKeys.End == 4194318, "HostKeys : autres touches");

        // Hôte créé sans élément de clavier : mêmes 62 éléments et même profil par défaut qu'avant.
        using PauseScenarios.Rig rig = new(replay: false);
        ControlsService controls = rig.Host.Controls;
        controls.Update(0d);
        ControlDevice keyboard = controls.Samples.Select(s => s.Device).First(d => d.Identity.Backend == DeviceIdentity.KeyboardBackend);
        InputElement[] elements = [.. keyboard.Inputs];
        Require(elements.Length == 62 && elements.All(e => e.Kind == InputKind.Key), $"{elements.Length} éléments clavier (attendu 62)");
        Require(elements.Select(e => e.Code).Distinct().Count() == 62 && elements.Select(e => e.Name).Distinct().Count() == 62, "codes ou noms en double");
        Dictionary<string, int> byName = elements.ToDictionary(e => e.Name, e => e.Code);
        for (int i = 0; i < 26; i++) Expect(byName, ((char)('A' + i)).ToString(), 65 + i);
        for (int i = 0; i < 10; i++) Expect(byName, i.ToString(), 48 + i);
        for (int i = 0; i < 12; i++) Expect(byName, "F" + (i + 1), 4194332 + i);
        foreach ((string name, int code) in OtherKeys) Expect(byName, name, code);
        KeyboardBindings defaults = new(4194319, 4194321, 4194320, 4194322, 32, 82, 67, 4194338, 4194339, 73, 86, 4194437, 4194435, 4194340, 4194341);
        ControlProfile expected = ControlDefaults.Keyboard("Clavier", defaults);
        Require(controls.ActiveProfile.Bindings.Select(b => (b.Action, b.Primary?.Code)).SequenceEqual(expected.Bindings.Select(b => (b.Action, b.Primary?.Code))),
            "profil clavier par défaut différent de celui d'avant");

        // Surface : plus d'élément ni de clavier par défaut ni de touche Échap dans HostOptions.
        BindingFlags all = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        foreach (string name in new[] { "KeyboardElements", "DefaultKeyboard", "EscapeKeyCode" })
            Require(typeof(HostOptions).GetProperty(name, all) is null, $"HostOptions.{name} ne doit plus être exposé");
        Require(typeof(HostOptions).GetField("GodotEscapeKeyCode", all) is null, "HostOptions.GodotEscapeKeyCode ne doit plus être exposé");
    }

    private static void Expect(Dictionary<string, int> byName, string name, int code) =>
        Require(byName.TryGetValue(name, out int actual) && actual == code, $"touche {name} : {(byName.TryGetValue(name, out int a) ? a : -1)} au lieu de {code}");

    public static void Rejeu()
    {
        using (PauseScenarios.Rig rig = new(replay: true))
        {
            GameHost host = rig.Host;
            rig.Frames(5);
            Require(host.Replay is { UserPaused: false, TimeScale: 1d }, "rejeu : lecture à vitesse 1 au départ");
            rig.Press(HostKeys.Space);
            rig.Frames(2);
            Require(host.Replay!.Value.UserPaused, "Espace : pause du rejeu");
            rig.Press(HostKeys.Space);
            rig.Frames(2);
            Require(!host.Replay!.Value.UserPaused, "Espace : lecture reprise");
            rig.Press(HostKeys.PageUp);
            rig.Frames(2);
            Require(host.Replay!.Value.TimeScale == 2d, $"PageUp : vitesse ×2 ({host.Replay!.Value.TimeScale})");
            rig.Press(HostKeys.PageDown);
            rig.Frames(2);
            Require(host.Replay!.Value.TimeScale == 1d, "PageDown : vitesse ×1");
            long attempt = host.RequestedAttempt;
            rig.Press(HostKeys.Backspace);
            HeadlessEnvironment.Until(() =>
            {
                if (host.RequestedAttempt > attempt) return true;
                rig.Frames(1);
                return false;
            }, "Retour arrière : le rejeu recommence");
            Require(host.RequestedAttempt > attempt, "Retour arrière : le rejeu recommence");
        }
        using PauseScenarios.Rig driving = new(replay: false);
        driving.Frames(5);
        driving.Press(HostKeys.Space);
        driving.Press(HostKeys.PageUp);
        driving.Frames(2);
        Require(driving.Host.Replay is null && driving.Host.PauseState == HostPauseState.Running && !driving.Host.Loop!.IsPaused,
            "hors rejeu : Espace reste une touche de liaison (frein à main), sans effet de rejeu");
    }

    public static void CameraLibre()
    {
        using PauseScenarios.Rig rig = new(replay: false);
        GameHost host = rig.Host;
        FrameView view = default;
        void Frames(int n) { for (int i = 0; i < n; i++) rig.Frame(ref view, Dt); }

        // Hors caméra libre : aucun effet.
        Frames(3);
        CameraView chase = view.Camera;
        rig.Held.Add(HostKeys.W);
        rig.Press(HostKeys.Tab);
        host.NotifyPointer(HostPointerEvent.SecondaryDown, 0f, 0f);
        host.NotifyPointer(HostPointerEvent.Move, 40f, 10f);
        host.NotifyPointer(HostPointerEvent.Wheel, 0f, 2f);
        Frames(3);
        Require(view.Camera.FreeActive == 0 && view.Camera.FreeFlying == chase.FreeFlying && host.FreeInput == default,
            "hors caméra libre : touches et souris sans effet");
        host.NotifyPointer(HostPointerEvent.SecondaryUp, 0f, 0f);
        rig.Held.Remove(HostKeys.W);

        // Caméra libre : Tab change de mode, W tenue fait avancer, bouton secondaire + Move oriente.
        host.SendAction(HostAction.ToggleFreeCamera);
        Frames(3);
        Require(view.Camera.FreeActive == 1, "caméra libre active");
        byte mode = view.Camera.FreeFlying;
        rig.Press(HostKeys.Tab);
        Frames(2);
        Require(view.Camera.FreeFlying != mode, "Tab : changement de mode");
        if (view.Camera.FreeFlying == 0) { rig.Press(HostKeys.Tab); Frames(2); }
        Require(view.Camera.FreeFlying == 1, "caméra libre en vol");
        System.Numerics.Vector3 start = view.Camera.Pose.Position;
        rig.Held.Add(HostKeys.W);
        Frames(20);
        rig.Held.Remove(HostKeys.W);
        Require(System.Numerics.Vector3.Distance(start, view.Camera.Pose.Position) > 0.01f, "W tenue : la pose avance");
        System.Numerics.Quaternion rotation = view.Camera.Pose.Rotation;
        host.NotifyPointer(HostPointerEvent.SecondaryDown, 0f, 0f);
        host.NotifyPointer(HostPointerEvent.Move, 60f, 0f);
        Frames(3);
        host.NotifyPointer(HostPointerEvent.SecondaryUp, 0f, 0f);
        Require(view.Camera.Pose.Rotation != rotation, "bouton secondaire + Move : orientation changée");

        // Affectations : une touche réaffectée remplace la touche par défaut.
        ControlProfile profile = host.Controls.ActiveProfile;
        profile.SetBindings(new(ControlActionKind.FreeCameraForward, Primary: new DigitalBinding(ControlDefaults.KeyboardDevice, HostKeys.K)));
        float Moved(int key)
        {
            System.Numerics.Vector3 from = view.Camera.Pose.Position;
            host.NotifyPointer(HostPointerEvent.SecondaryDown, 0f, 0f);
            rig.Held.Add(key);
            Frames(20);
            rig.Held.Remove(key);
            host.NotifyPointer(HostPointerEvent.SecondaryUp, 0f, 0f);
            Frames(2);
            return System.Numerics.Vector3.Distance(from, view.Camera.Pose.Position);
        }
        Frames(60);
        float old = Moved(HostKeys.W), assigned = Moved(HostKeys.K);
        Require(assigned > old + 0.5f, $"avancer réaffecté à K : K {assigned:F2} m, W {old:F2} m");

        // F6 : vue libre détachée depuis la conduite, puis retour.
        host.SendAction(HostAction.ToggleFreeCamera);
        Frames(3);
        rig.Press(HostKeys.F6);
        Frames(3);
        Require(view.Camera.FreeActive == 1 && view.Camera.FreeFlying == 1, "F6 : vol libre direct");
        rig.Press(HostKeys.F6);
        Frames(3);
        Require(view.Camera.FreeActive == 0, "F6 : retour à la vue précédente");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
