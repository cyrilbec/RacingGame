using RacingGame.HeaderGenerator;
using RacingGame.Physics;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using RacingGame.Controls;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

public static unsafe partial class NativeHostScenarios
{
    /// <summary>link_name : hello d'Unreal, Échap lié → pause_state 3, resume → 2 puis 0.</summary>
    public static void VerifyLink()
    {
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        var notifyKey = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.NotifyKey;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        string userData = scope.Sub("user");

        // hello : le moteur annoncé est « unreal » (serveur brut, pour lire la ligne).
        string rawName = $"RacingGame.Link.Test.{Environment.ProcessId}.native-raw";
        using (NamedPipeServerStream raw = new(rawName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096))
        {
            Task connected = raw.WaitForConnectionAsync();
            RgHostOptions o = Make(s, clientRoot, userData, VehicleId, StageId);
            o.LinkName = s.Of(rawName);
            using NativePace rawPace = new();
            int code;
            nint handle;
            using (rawPace.Inject()) code = CreateHost(&o, out handle);
            try
            {
                Require(code == 0 && handle != 0, $"link_name : {code} (attendu 0) {LastError()}");
                Require(start(handle) == 0, "rg_host_start avec lien");
                rawPace.Attach(HostOf(handle));
                Require(connected.Wait(HeadlessEnvironment.Guard), "le jeu ne s'est pas connecté au tube");
                byte[] buffer = new byte[512];
                Task<int> read = raw.ReadAsync(buffer, 0, buffer.Length);
                Require(read.Wait(HeadlessEnvironment.Guard), "aucune ligne hello reçue");
                string line = Encoding.UTF8.GetString(buffer, 0, read.Result).Split('\n')[0];
                Require(LinkProtocol.Parse(line) is HelloMessage { Engine: "unreal" } hello && hello.Pid == Environment.ProcessId,
                    $"hello attendu avec le moteur « unreal » : {line}");
            }
            finally
            {
                rawPace.Dispose();
                DestroyHost(handle);
            }
        }

        using LauncherLink link = LauncherLink.Create($"RacingGame.Link.Test.{Environment.ProcessId}.native", 0);
        RgHostOptions linked = Make(s, clientRoot, userData, VehicleId, StageId);
        linked.LinkName = s.Of(link.Name);
        using NativePace pace = new();
        int created;
        nint host;
        using (pace.Inject()) created = CreateHost(&linked, out host);
        FrameView* viewBlock = null;
        try
        {
            Require(created == 0 && host != 0, $"création liée : {created} (attendu 0) {LastError()}");
            Require(start(host) == 0, "rg_host_start");
            pace.Attach(HostOf(host));
            FrameView* view = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
            viewBlock = view;
            bool stateSeen = false;
            void Step(double dt)
            {
                Require(tick(host, dt, view) == 0, "rg_host_tick");
                pace.Advance(dt);
            }
            // Attente d'un état : le nombre d'images dépend du tube, jamais le verdict.
            void Pump(Func<bool> done, string what) => HeadlessEnvironment.Until(() =>
            {
                Step(0.008);
                link.Update();
                while (link.TryRead(out ILinkMessage message)) stateSeen |= message is StateMessage;
                return done();
            }, what);
            Pump(() => link.IsConnected && link.GamePid == Environment.ProcessId && stateSeen, "hello reçu par le launcher, premier state");
            Require(notifyKey(host, HostKeys.Escape) == 0, "rg_host_notify_key Échap");
            Pump(() => view->PauseState == (byte)HostPauseState.PausedInLauncher, "pause_state 3 après Échap lié");
            link.Send(new ResumeMessage());
            Pump(() => view->PauseState == (byte)HostPauseState.Resuming, "pause_state 2 après resume");
            for (int i = 0; i < 8; i++) Step(0.5);   // décompte
            for (int i = 0; i < 10; i++) Step(0.008);   // reprise
            Require(view->PauseState == (byte)HostPauseState.Running, $"pause_state {view->PauseState} après le décompte (attendu 0)");
        }
        finally
        {
            pace.Dispose();
            DestroyHost(host);
            NativeMemory.Free(viewBlock);
        }
        Console.WriteLine("    lien natif : hello unreal, pause_state 3 puis 2 puis 0");
    }

    /// <summary>Souris : kind hors plage refusé, même caméra libre que GameHost.NotifyPointer, qualité et mode lus dans les réglages.</summary>
    public static void VerifyPointerAndDisplay()
    {
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        var sendAction = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.SendAction;
        var notifyPointer = (delegate* unmanaged[Cdecl]<nint, int, float, float, int>)&Exports.NotifyPointer;
        var renderQuality = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.RenderQuality;
        var displayMode = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.DisplayMode;
        var renderEffects = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.RenderEffects;
        var renderSetting = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.RenderSetting;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        string userData = scope.Sub("user");
        Require((RenderSettingsFile.Load(userData) with { DisabledEffects = 1 << (int)HostRenderEffect.Ssr })
            .With(quality: HostRenderQuality.Medium, display: HostDisplayMode.Windowed).Save(userData),
            "réglages de rendu non écrits");
        RgHostOptions o = Make(s, clientRoot, userData, VehicleId, StageId);
        using NativePace pace = new(), referencePace = new();
        int code;
        nint handle;
        using (pace.Inject()) code = CreateHost(&o, out handle);
        NativeHost reference;
        using (referencePace.Inject()) reference = NativeHost.Create(o.ToManaged());
        FrameView* viewA = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
        FrameView viewB = default;
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            Require(start(handle) == 0, "rg_host_start");
            pace.Attach(HostOf(handle));
            reference.Start();
            referencePace.Attach(reference);
            Require(notifyPointer(handle, 6, 0f, 0f) == -1, "kind 6 : -1 attendu");
            Require(notifyPointer(handle, -1, 0f, 0f) == -1, "kind -1 : -1 attendu");
            Require(renderQuality(0) < 0 && displayMode(0) < 0, "poignée nulle : valeur négative attendue");
            Require(renderQuality(handle) == (int)HostRenderQuality.Medium, $"rg_host_render_quality : {renderQuality(handle)} (attendu 1)");
            Require(displayMode(handle) == (int)HostDisplayMode.Windowed, $"rg_host_display_mode : {displayMode(handle)} (attendu 0)");
            Require(renderEffects(0) < 0, "rg_host_render_effects : poignée nulle, valeur négative attendue");
            int expectedEffects = ((1 << 23) - 1) & ~(1 << (int)HostRenderEffect.Ssr);
            Require(renderEffects(handle) == expectedEffects, $"rg_host_render_effects : {renderEffects(handle)} (attendu {expectedEffects})");

            const int Scale = (int)HostRenderSetting.ResolutionScale;
            Require(renderSetting(0, Scale) == -2, "rg_host_render_setting : poignée nulle, -2 attendu");
            Require(renderSetting(handle, 999) == -2, "rg_host_render_setting : rang 999, -2 attendu");
            Require(renderSetting(handle, Scale) == -1, $"rg_host_render_setting sans choix : {renderSetting(handle, Scale)} (attendu -1)");
            Require(HostSettings.Open(userData).SetRenderSetting(HostRenderSetting.ResolutionScale, 85), "SetRenderSetting");
            Require(renderSetting(handle, Scale) == 85, $"rg_host_render_setting : {renderSetting(handle, Scale)} (attendu 85)");

            void Frames(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    Require(tick(handle, 1d / 60d, viewA) == 0, "rg_host_tick");
                    reference.Tick(1d / 60d, ref viewB);
                    pace.Advance(1d / 60d);
                    referencePace.Advance(1d / 60d);
                }
            }
            Frames(60);   // la caméra n'a une pose qu'après les premiers échantillons de la physique
            Require(sendAction(handle, (int)HostAction.ToggleFreeCamera) == 0, "ToggleFreeCamera natif");
            reference.Host.Commands.Send(HostAction.ToggleFreeCamera);
            Frames(5);
            System.Numerics.Quaternion before = viewA->Camera.Pose.Rotation;
            (int Kind, float X, float Y)[] gestures =
            [
                ((int)HostPointerEvent.SecondaryDown, 0f, 0f), ((int)HostPointerEvent.Move, 60f, 10f),
                ((int)HostPointerEvent.Wheel, 0f, 2f), ((int)HostPointerEvent.Move, -15f, 5f),
            ];
            foreach ((int kind, float x, float y) in gestures)
            {
                Require(notifyPointer(handle, kind, x, y) == 0, $"rg_host_notify_pointer {kind}");
                reference.Host.NotifyPointer((HostPointerEvent)kind, x, y);
            }
            Frames(3);
            Require(notifyPointer(handle, (int)HostPointerEvent.SecondaryUp, 0f, 0f) == 0, "rg_host_notify_pointer SecondaryUp");
            reference.Host.NotifyPointer(HostPointerEvent.SecondaryUp, 0f, 0f);
            Frames(2);
            System.Numerics.Quaternion a = viewA->Camera.Pose.Rotation, b = viewB.Camera.Pose.Rotation;
            Require(viewA->Camera.FreeActive == 1 && viewB.Camera.FreeActive == 1, $"caméra libre active des deux côtés (natif {viewA->Camera.FreeActive}, référence {viewB.Camera.FreeActive})");
            Require(a != before, "les gestes natifs n'ont pas orienté la caméra");
            Require(MathF.Abs(a.X - b.X) < 1e-3f && MathF.Abs(a.Y - b.Y) < 1e-3f && MathF.Abs(a.Z - b.Z) < 1e-3f && MathF.Abs(a.W - b.W) < 1e-3f,
                $"orientation native {a} différente de celle de GameHost.NotifyPointer {b}");
        }
        finally
        {
            pace.Dispose();
            referencePace.Dispose();
            reference.Dispose();
            DestroyHost(handle);
            NativeMemory.Free(viewA);
        }
        Console.WriteLine("    souris et affichage : kind 6 refusé, caméra libre identique, qualité 1 et fenêtre lues");
    }

    /// <summary>Plan 128 : rg_host_render_setting_effective rend la valeur décidée par l'hôte, le choix enregistré prime, erreurs -2.</summary>
    public static void VerifyRenderSettingEffective()
    {
        var effective = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.RenderSettingEffective;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        string userData = scope.Sub("user");
        Require(RenderSettingsFile.Load(userData).With(quality: HostRenderQuality.High, display: HostDisplayMode.Windowed).Save(userData),
            "réglages de rendu non écrits");
        RgHostOptions o = Make(s, clientRoot, userData, VehicleId, StageId, engine: (byte)HostEngine.Godot);
        using NativePace pace = new();
        int code;
        nint handle;
        using (pace.Inject()) code = CreateHost(&o, out handle);
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            const int Scale = (int)HostRenderSetting.ResolutionScale;
            Require(effective(0, Scale) == -2, "rg_host_render_setting_effective : poignée nulle, -2 attendu");
            Require(effective(handle, 999) == -2, "rg_host_render_setting_effective : rang 999, -2 attendu");
            Require(effective(handle, Scale) == 67, $"rg_host_render_setting_effective sans choix (Haut, Godot) : {effective(handle, Scale)} (attendu 67)");
            Require(effective(handle, (int)HostRenderSetting.GodotUpscaler) == 2, "GodotUpscaler Haut : 2 attendu");
            Require(effective(handle, (int)HostRenderSetting.PerfOverlay) == -1, "réglage non décidé par l'hôte : -1 attendu");
            Require(effective(handle, (int)HostRenderSetting.UnrealMirrorResolution) == -1, "réglage d'un autre moteur : -1 attendu");
            Require(HostSettings.Open(userData).SetRenderSetting(HostRenderSetting.ResolutionScale, 85), "SetRenderSetting");
            Require(effective(handle, Scale) == 85, $"rg_host_render_setting_effective avec le choix 85 : {effective(handle, Scale)} (attendu 85)");
        }
        finally
        {
            DestroyHost(handle);
        }
        Console.WriteLine("    rg_host_render_setting_effective : 67 décidé, 85 choisi, erreurs -2");
    }

    private static readonly (string Name, int Value)[] HeaderConstants =
    [
        ("RG_API_VERSION", 29), ("RG_BIRD_CAPACITY", HostBufferLimits.BirdCapacity), ("RG_RENDER_AUTO", HostRenderSettingValues.Auto), ("RG_PARTICLE_KIND_COUNT", ParticleKinds.Count), ("RG_PARTICLE_SPAWN_CAPACITY", HostBufferLimits.ParticleSpawnCapacity),("RG_MAX_WIPER_BLADES", RgWiperGeometry.MaxBlades), ("RG_MAX_WINDSCREEN_DROPS", 4096),
        ("RG_ANCHOR_INTERIOR", (int)RgCameraAnchors.Interior), ("RG_ANCHOR_SIDE_MIRRORS", (int)RgCameraAnchors.SideMirrors),
        ("RG_ROAD_TEXTURE_RUBBER", 0), ("RG_ROAD_TEXTURE_WATER", 1),
        ("RG_RIBBON_CELL_METERS", (int)SceneConstants.RibbonCellMeters), ("RG_SMALL_SCENERY_METERS", (int)SceneConstants.SmallSceneryMeters), ("RG_GROUND_FIELD_TEXELS", HostBufferLimits.GroundFieldTexels),
        ("RG_GRASS_TEXEL_MILLIMETERS", (int)MathF.Round(SceneConstants.GrassTexelMeters * 1000f)), ("RG_SOIL_RUT_TEXELS", HostBufferLimits.SoilRutTexels),
        ("RG_RUT_TEXEL_MILLIMETERS", (int)MathF.Round(SceneConstants.RutTexelMeters * 1000f)), ("RG_VERGE_TEXELS", SceneConstants.VergeTexels),
        ("RG_VERGE_WINDOW_METERS", (int)SceneConstants.VergeWindowMeters), ("RG_VERGE_MAX_METERS", (int)SceneConstants.VergeMaxMeters),
        ("RG_TEXTURE_R8", (int)HostTextureFormat.R8), ("RG_TEXTURE_RGB8", (int)HostTextureFormat.Rgb8),
        ("RG_EVENT_ACTION", (int)HostEventKind.Action), ("RG_EVENT_NOTICE", (int)HostEventKind.Notice), ("RG_EVENT_COCKPIT", (int)HostEventKind.Cockpit),
        ("RG_EVENT_SIMULATION_FAULT", (int)HostEventKind.SimulationFault), ("RG_EVENT_QUIT_REQUESTED", (int)HostEventKind.QuitRequested),
        ("RG_ACTION_DASHBOARD_PAGE_NEXT", (int)HostAction.DashboardPageNext), ("RG_ACTION_DASHBOARD_PAGE_PREVIOUS", (int)HostAction.DashboardPagePrevious),
        ("RG_PAUSE_RUNNING", (int)HostPauseState.Running), ("RG_PAUSE_PAUSED", (int)HostPauseState.Paused),
        ("RG_PAUSE_RESUMING", (int)HostPauseState.Resuming), ("RG_PAUSE_IN_LAUNCHER", (int)HostPauseState.PausedInLauncher),
        ("RG_POINTER_MOVE", (int)HostPointerEvent.Move), ("RG_POINTER_WHEEL", (int)HostPointerEvent.Wheel),
        ("RG_POINTER_SECONDARY_DOWN", (int)HostPointerEvent.SecondaryDown), ("RG_POINTER_SECONDARY_UP", (int)HostPointerEvent.SecondaryUp),
        ("RG_POINTER_MIDDLE_DOWN", (int)HostPointerEvent.MiddleDown), ("RG_POINTER_MIDDLE_UP", (int)HostPointerEvent.MiddleUp),
        ("RG_QUALITY_LOW", (int)HostRenderQuality.Low), ("RG_QUALITY_MEDIUM", (int)HostRenderQuality.Medium),
        ("RG_QUALITY_HIGH", (int)HostRenderQuality.High), ("RG_QUALITY_ULTRA", (int)HostRenderQuality.Ultra),
        ("RG_DISPLAY_WINDOWED", (int)HostDisplayMode.Windowed), ("RG_DISPLAY_FULLSCREEN", (int)HostDisplayMode.Fullscreen),
    ];

    /// <summary>Chaque constante de rg_host.h (lu comme un texte) vaut l'énumération de Host.</summary>
    public static void VerifyConstants()
    {
        string header = File.ReadAllText(Path.Combine(Path.GetDirectoryName(NativeHeaderWriter.HeaderPath())!, "rg_host.h"));
        foreach ((string name, int expected) in HeaderConstants)
        {
            Match m = Regex.Match(header, @"^#define\s+" + name + @"\s+\(?(-?\d+)\)?", RegexOptions.Multiline);
            Require(m.Success, $"{name} absent de rg_host.h");
            Require(int.Parse(m.Groups[1].Value) == expected, $"{name} = {m.Groups[1].Value} (attendu {expected})");
        }
        Require(HostBufferLimits.FfbTelemetryCapacity == 1200, "HostBufferLimits.FfbTelemetryCapacity attendu 1200");
        Match capacity = Regex.Match(header, @"^#define\s+RG_FFB_TELEMETRY_CAPACITY\s+(\d+)", RegexOptions.Multiline);
        Require(capacity.Success && int.Parse(capacity.Groups[1].Value) == HostBufferLimits.FfbTelemetryCapacity, "RG_FFB_TELEMETRY_CAPACITY absent ou différent de HostBufferLimits.FfbTelemetryCapacity");
        foreach (FieldInfo field in typeof(PresentationConstants).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral))
        {
            string macro = "RG_" + Regex.Replace(field.Name, "(?<=[a-z0-9])(?=[A-Z])", "_").ToUpperInvariant();
            Match m = Regex.Match(header, @"^#define\s+" + macro + @"\s+(-?\d+(?:\.\d+)?)", RegexOptions.Multiline);
            Require(m.Success, $"{macro} (PresentationConstants.{field.Name}) absent de rg_host.h");
            Require(double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) == Convert.ToDouble(field.GetRawConstantValue(), System.Globalization.CultureInfo.InvariantCulture),
                $"{macro} = {m.Groups[1].Value} (attendu {field.GetRawConstantValue()})");
        }
        Require(Regex.IsMatch(header, @"rg_host_options\s*\{[^}]*uint8_t\s+owns_user_data;[^}]*const char\*\s+session_path;[^}]*const char\*\s+link_name;[^}]*uint8_t\s+offline_step;[^}]*uint8_t\s+replay_cameras;"),
            "rg_host_options : owns_user_data, session_path, link_name, offline_step et replay_cameras absents");
        Console.WriteLine($"    constantes : {HeaderConstants.Length} valeurs égales aux énumérations de Host");
    }

    private static string KeyMacro(string name) =>
        "RG_KEY_" + (name.StartsWith("Digit", StringComparison.Ordinal) ? name[5..] : Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", "_").ToUpperInvariant());

    /// <summary>rg_keys.h = HostKeys ; rg_win_keys.h : une entrée {0xCODE, RG_KEY_*} par touche, codes de balayage uniques.</summary>
    public static void VerifyPhysicalPositions()
    {
        string include = Path.GetDirectoryName(NativeHeaderWriter.HeaderPath())!;
        string keys = File.ReadAllText(Path.Combine(include, "rg_keys.h"));
        (string Macro, int Value)[] constants =
        [
            .. typeof(HostKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(int)).Select(f => (KeyMacro(f.Name), (int)f.GetRawConstantValue()!)),
        ];
        Require(constants.Length == 66, $"{constants.Length} constantes de HostKeys (attendu 66)");
        MatchCollection defined = Regex.Matches(keys, @"^#define\s+(RG_KEY_\w+)\s+(\d+)", RegexOptions.Multiline);
        Require(defined.Count == 66, $"rg_keys.h : {defined.Count} lignes RG_KEY_ (attendu 66)");
        Dictionary<string, int> inHeader = defined.ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value));
        foreach ((string macro, int value) in constants)
            Require(inHeader.TryGetValue(macro, out int actual) && actual == value, $"{macro} : {(inHeader.TryGetValue(macro, out int a) ? a : -1)} (attendu {value})");

        string table = File.ReadAllText(Path.GetFullPath(Path.Combine(include, "..", "..", "..", "tools", "native", "bench", "rg_win_keys.h")));
        MatchCollection entries = Regex.Matches(table, @"\{\s*(0x[0-9A-Fa-f]+)\s*,\s*(RG_KEY_\w+)\s*\}");
        Require(entries.Count == 66, $"rg_win_keys.h : {entries.Count} entrées {{code de balayage, RG_KEY_*}} (attendu 66)");
        Dictionary<string, int> scan = [];
        foreach (Match m in entries)
            Require(scan.TryAdd(m.Groups[2].Value, Convert.ToInt32(m.Groups[1].Value, 16)), $"{m.Groups[2].Value} en double");
        Require(scan.Values.Distinct().Count() == 66, "code de balayage en double dans rg_win_keys.h");
        foreach ((string macro, _) in constants) Require(scan.ContainsKey(macro), $"{macro} absent de rg_win_keys.h");
        (string Macro, int Scan)[] references =
        [
            ("RG_KEY_A", 0x1E), ("RG_KEY_Q", 0x10), ("RG_KEY_W", 0x11), ("RG_KEY_Z", 0x2C), ("RG_KEY_M", 0x32), ("RG_KEY_SPACE", 0x39),
            ("RG_KEY_ESCAPE", 0x01), ("RG_KEY_F1", 0x3B), ("RG_KEY_UP", 0xE048), ("RG_KEY_HOME", 0xE047), ("RG_KEY_PAGE_UP", 0xE049),
            ("RG_KEY_END", 0xE04F), ("RG_KEY_PAGE_DOWN", 0xE051),
        ];
        foreach ((string macro, int code) in references)
            Require(scan.TryGetValue(macro, out int actual) && actual == code, $"{macro} : 0x{(scan.TryGetValue(macro, out int a) ? a : 0):X} (attendu 0x{code:X})");
        Console.WriteLine("    positions physiques : 66 touches, codes de balayage uniques, 13 références");
    }
}
