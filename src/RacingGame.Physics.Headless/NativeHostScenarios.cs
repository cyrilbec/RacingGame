using RacingGame.Controls;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

/// <summary>Racine de composition native (plan 38, prompt 01) : composition sans Godot et table des touches.</summary>
internal static class NativeHostScenarios
{
    private const string VehicleId = "porsche_992_gt3_cup";
    private const string StageId = "imola_2024";

    /// <summary>Porsche 992 Cup sur Imola : 240 images, double <c>Dispose</c>, échec de création sans thread résiduel.</summary>
    public static void VerifyComposition()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), "rg-native-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(userData);
        try
        {
            NativeHost host = NativeHost.Create(Options(clientRoot, userData, VehicleId));
            FrameView view = default;
            try
            {
                host.Start();
                for (int i = 0; i < 240; i++)
                {
                    host.Tick(1d / 120d, ref view);
                    Thread.Sleep(8);
                }
                Require(view.Tick > 0, $"FrameView.Tick = {view.Tick} après 240 images (attendu > 0)");
            }
            finally
            {
                host.Dispose();
                host.Dispose();
            }

            int before = System.Diagnostics.Process.GetCurrentProcess().Threads.Count;
            bool thrown = false;
            try { NativeHost.Create(Options(clientRoot, userData, "inconnu")).Dispose(); }
            catch (Exception) { thrown = true; }
            Require(thrown, "VehicleId inconnu : exception attendue");
            int after = before;
            for (int i = 0; i < 20; i++)
            {
                Thread.Sleep(100);
                after = System.Diagnostics.Process.GetCurrentProcess().Threads.Count;
                if (Math.Abs(after - before) <= 1) break;
            }
            Require(Math.Abs(after - before) <= 1, $"threads du processus : {before} avant, {after} 2 s après l'échec de création");
            Console.WriteLine($"    composition native : Tick {view.Tick}, threads {before} -> {after} après échec");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>62 éléments clavier aux codes de Godot 4 et profil par défaut identique à celui du client Godot.</summary>
    public static void VerifyKeys()
    {
        InputElement[] elements = NativeKeys.Elements;
        Require(elements.Length == 62, $"{elements.Length} éléments clavier (attendu 62)");
        Require(elements.All(e => e.Kind == InputKind.Key), "tous les éléments doivent être des touches");
        Require(elements.Select(e => e.Code).Distinct().Count() == 62, "codes en double");
        Require(elements.Select(e => e.Name).Distinct().Count() == 62, "noms en double");
        Dictionary<string, int> byName = elements.ToDictionary(e => e.Name, e => e.Code);
        for (int i = 0; i < 26; i++) Expect(byName, ((char)('A' + i)).ToString(), 65 + i);
        for (int i = 0; i < 10; i++) Expect(byName, i.ToString(), 48 + i);
        for (int i = 0; i < 12; i++) Expect(byName, "F" + (i + 1), 4194332 + i);
        (string Name, int Code)[] others =
        [
            ("Space", 32), ("Escape", 4194305), ("Tab", 4194306), ("Backspace", 4194308), ("Enter", 4194309),
            ("Left", 4194319), ("Up", 4194320), ("Right", 4194321), ("Down", 4194322),
            ("Shift", 4194325), ("Ctrl", 4194326), ("Alt", 4194328), ("KpSubtract", 4194435), ("KpAdd", 4194437),
        ];
        foreach ((string name, int code) in others) Expect(byName, name, code);

        // Godot.Key : Left, Right, Up, Down, Space, R, C, F7, F8, I, V, KpAdd, KpSubtract, F9, F10 (DefaultKeyboardKeys.Keys).
        KeyboardBindings expected = new(4194319, 4194321, 4194320, 4194322, 32, 82, 67, 4194338, 4194339, 73, 86,
            4194437, 4194435, 4194340, 4194341);
        Require(NativeKeys.DefaultKeyboard == expected, $"DefaultKeyboard {NativeKeys.DefaultKeyboard} différent de {expected}");
        Console.WriteLine("    touches natives : 62 éléments, profil clavier par défaut identique à DefaultKeyboardKeys");
    }

    private static NativeHostOptions Options(string clientRoot, string userData, string vehicleId) => new()
    {
        ContentRoot = clientRoot,
        UserDataDirectory = userData,
        VehicleId = vehicleId,
        StageId = StageId,
        Audio = false,
        Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
    };

    private static void Expect(Dictionary<string, int> byName, string name, int code) =>
        Require(byName.TryGetValue(name, out int actual) && actual == code, $"touche {name} : {(byName.TryGetValue(name, out int a) ? a : -1)} (attendu {code})");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
