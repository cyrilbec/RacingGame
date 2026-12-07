using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Controls;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

/// <summary>Racine de composition native : composition sans Godot et table des touches.</summary>
internal static unsafe partial class NativeHostScenarios
{
    private const string VehicleId = "porsche_992_gt3_cup";
    private const string StageId = "imola_2024";

    /// <summary>Porsche 992 Cup sur Imola : 240 images, double <c>Dispose</c>, échec de création sans thread résiduel.</summary>
    public static void VerifyComposition()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-native-"));
        Directory.CreateDirectory(userData);
        try
        {
            using NativePace pace = new();
            NativeHost host;
            using (pace.Inject()) host = NativeHost.Create(Options(clientRoot, userData, VehicleId));
            FrameView view = default;
            try
            {
                host.Start();
                pace.Attach(host);
                for (int i = 0; i < 240; i++)
                {
                    host.Tick(1d / 120d, ref view);
                    pace.Advance(1d / 120d);
                }
                Require(view.Tick > 0, $"FrameView.Tick = {view.Tick} après 240 images (attendu > 0)");
            }
            finally
            {
                pace.Dispose();
                host.Dispose();
                host.Dispose();
            }

            int before = ThreadCount();
            bool thrown = false;
            try { NativeHost.Create(Options(clientRoot, userData, "inconnu")).Dispose(); }
            catch (Exception) { thrown = true; }
            Require(thrown, "VehicleId inconnu : exception attendue");
            int after = SettledThreadCount(before);
            Require(Math.Abs(after - before) <= 1, $"threads du processus : {before} avant, {after} après l'échec de création et le délai de garde");
            Console.WriteLine($"    composition native : Tick {view.Tick}");
            Console.WriteLine($"    ~ threads {before} -> {after} après échec");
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
        InputElement[] elements = [.. HostKeyboard.Elements];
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
        Require(HostKeyboard.Default == expected, $"DefaultKeyboard {HostKeyboard.Default} différent de {expected}");
        Console.WriteLine("    touches natives : 62 éléments, profil clavier par défaut identique à DefaultKeyboardKeys");
    }


    /// <summary>Informations de session à plat : lecture par pointeurs du bloc rendu par l'export, égalités au bit près.</summary>
    public static void VerifySessionInfo()
    {
        var create = (delegate* unmanaged[Cdecl]<RgHostOptions*, nint*, int>)&Exports.Create;
        var sessionInfo = (delegate* unmanaged[Cdecl]<nint, RgSessionInfo**, int>)&Exports.SessionInfoExport;
        var destroy = (delegate* unmanaged[Cdecl]<nint, void>)&Exports.Destroy;
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-native-info-"));
        Directory.CreateDirectory(userData);
        nint contentRoot = Marshal.StringToCoTaskMemUTF8(clientRoot), userDir = Marshal.StringToCoTaskMemUTF8(userData);
        nint vehicle = Marshal.StringToCoTaskMemUTF8(VehicleId), stage = Marshal.StringToCoTaskMemUTF8(StageId);
        nint handle = 0;
        try
        {
            RgHostOptions o = new()
            {
                StructSize = (uint)sizeof(RgHostOptions), ContentRoot = (byte*)contentRoot, UserDataDir = (byte*)userDir,
                VehicleId = (byte*)vehicle, StageId = (byte*)stage, Engine = 1, Focused = 1,
            };
            int code = create(&o, &handle);
            Require(code == 0 && handle != 0, $"rg_host_create : {code}");
            RgSessionInfo* info = null;
            Require(sessionInfo(0, &info) == -1, "rg_host_session_info : poignée nulle attendue en erreur -1");
            Require(sessionInfo(handle, null) == -1, "rg_host_session_info : sortie nulle attendue en erreur -1");
            Require(sessionInfo(handle, &info) == 0 && info != null, "rg_host_session_info");
            RgSessionInfo* again = null;
            Require(sessionInfo(handle, &again) == 0 && again == info, "second appel : même pointeur attendu");

            SessionInfo expected;
            NativeHost second = NativeHost.Create(o.ToManaged());
            try { expected = second.Host.Info; }
            finally { second.Dispose(); }
            Require(info->StructSize == (uint)sizeof(RgSessionInfo), $"struct_size {info->StructSize} (attendu {sizeof(RgSessionInfo)})");
            CheckVehicle(&info->Vehicle, expected.Vehicle);
            Require(info->OpponentCount == expected.Opponents.Count, $"opponent_count {info->OpponentCount}");
            for (int i = 0; i < info->OpponentCount; i++) CheckVehicle(info->Opponents + i, expected.Opponents[i]);
            StageInfo st = expected.Stage;
            Require(Str(info->Stage.Id) == st.Id, "stage.id");
            RequireBits(info->Stage.RoadLengthM, st.RoadLengthMeters, "road_length_m");
            RequireBits(info->Stage.StartStationM, st.StartStation, "start_station_m");
            RequireBits(info->Stage.FinishStationM, st.FinishStation, "finish_station_m");
            Require(info->Stage.CheckpointCount == st.CheckpointStations.Count, $"checkpoint_count {info->Stage.CheckpointCount} (attendu {st.CheckpointStations.Count})");
            for (int i = 0; i < info->Stage.CheckpointCount; i++) RequireBits(info->Stage.CheckpointStationsM[i], st.CheckpointStations[i], $"checkpoint[{i}]");
            Console.WriteLine($"    informations de session : sizeof(rg_vehicle_info) {sizeof(RgVehicleInfo)}, sizeof(rg_session_info) {sizeof(RgSessionInfo)}, " +
                $"{info->Stage.CheckpointCount} points de contrôle, {info->OpponentCount} adversaires, roues '{Str(info->Vehicle.Wheels.Name0)}'..., volant '{Str(info->Vehicle.SteeringWheel)}', étriers NULL");
        }
        finally
        {
            if (handle != 0) destroy(handle);
            Marshal.FreeCoTaskMem(contentRoot); Marshal.FreeCoTaskMem(userDir); Marshal.FreeCoTaskMem(vehicle); Marshal.FreeCoTaskMem(stage);
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string? Str(byte* p) => p == null ? null : Marshal.PtrToStringUTF8((nint)p);

    private static void RequireBits(float actual, float expected, string name) =>
        Require(BitConverter.SingleToInt32Bits(actual) == BitConverter.SingleToInt32Bits(expected), $"{name} : {actual} (attendu {expected})");

    private static void CheckVehicle(RgVehicleInfo* v, VehicleInfo e)
    {
        Require(Str(v->Id) == e.Id, "vehicle.id");
        Require(Str(v->DisplayName) == e.DisplayName, "vehicle.display_name");
        Require(Str(v->Model) == e.Visual.Model, "vehicle.model");
        byte** wheels = &v->Wheels.Name0;
        for (int i = 0; i < 4; i++) Require(Str(wheels[i]) == SessionInfoBlock.WheelNodeNames[i], $"wheels.name[{i}] : {Str(wheels[i])}");
        byte** brakes = &v->Brakes.Name0;
        for (int i = 0; i < 4; i++) Require(brakes[i] == null, $"brakes.name[{i}] : NULL attendu");
        Require(Str(v->SteeringWheel) == SessionInfoBlock.SteeringWheelNodeName, "steering_wheel");
        Vector3 p = e.Spawn.Position;
        Quaternion q = e.Spawn.Rotation;
        RequireBits(v->SpawnPosition.X, p.X, "spawn.x"); RequireBits(v->SpawnPosition.Y, p.Y, "spawn.y"); RequireBits(v->SpawnPosition.Z, p.Z, "spawn.z");
        RequireBits(v->SpawnRotation.X, q.X, "rot.x"); RequireBits(v->SpawnRotation.Y, q.Y, "rot.y");
        RequireBits(v->SpawnRotation.Z, q.Z, "rot.z"); RequireBits(v->SpawnRotation.W, q.W, "rot.w");
        RequireBits(v->WheelRadiusM, e.Dynamics.WheelRadiusMeters, "wheel_radius_m");
        RequireBits(v->FrontTrackM, e.Dynamics.FrontTrackMeters, "front_track_m");
        RequireBits(v->RearTrackM, e.Dynamics.RearTrackMeters, "rear_track_m");
        RequireBits(v->FrontAxleOffsetM, e.Dynamics.FrontAxleOffsetMeters, "front_axle_offset_m");
        RequireBits(v->RearAxleOffsetM, e.Dynamics.RearAxleOffsetMeters, "rear_axle_offset_m");
    }

    /// <summary>L'en-tête versionné est celui que produit le générateur.</summary>
    public static void VerifyHeader()
    {
        string path = NativeHeaderWriter.HeaderPath();
        Require(File.Exists(path), $"{path} absent : lancer RacingGame.HeaderGenerator -- --write");
        string actual = File.ReadAllText(path).Replace("\r\n", "\n");
        string expected = NativeHeaderWriter.Generate();
        Require(actual == expected, "rg_frame_view.h différent du texte généré : relancer RacingGame.HeaderGenerator -- --write");
        Console.WriteLine($"    en-tête natif : {expected.Length} caractères, à jour");
    }

    /// <summary>Empreinte du solveur à 20 000 pas : appel direct, appel par l'export et répétition rendent la même valeur.</summary>
    public static void VerifySolverHash()
    {
        const int Steps = 20000;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using ScenarioDirectory userData = new("rg-native-hash-");
        DirectoryHostContent content = new(clientRoot, userData.Root, HostEngine.Godot);
        ulong direct = HostDiagnostics.SolverHash(content, VehicleId, StageId, Steps);
        ulong again = HostDiagnostics.SolverHash(content, VehicleId, StageId, Steps);
        Require(direct == again, $"deux appels successifs : {direct:x16} puis {again:x16}");

        var hash = (delegate* unmanaged[Cdecl]<byte*, byte*, byte*, int, ulong*, int>)&Exports.DiagSolverHash;
        byte[] root = System.Text.Encoding.UTF8.GetBytes(clientRoot + "\0");
        byte[] vehicle = System.Text.Encoding.UTF8.GetBytes(VehicleId + "\0");
        byte[] stage = System.Text.Encoding.UTF8.GetBytes(StageId + "\0");
        ulong viaExport = 0;
        int code;
        fixed (byte* r = root) fixed (byte* v = vehicle) fixed (byte* s = stage)
            code = hash(r, v, s, Steps, &viaExport);
        Require(code == 0, $"rg_diag_solver_hash : code {code}");
        Require(viaExport == direct, $"export {viaExport:x16} différent de l'appel direct {direct:x16}");
        Require(hash(null, null, null, Steps, &viaExport) == -1, "rg_diag_solver_hash : arguments nuls attendus en erreur -1");
        string formatted = direct.ToString("x16");
        if (Environment.GetEnvironmentVariable("RG_NATIVE_HASH_OUT") is { Length: > 0 } outPath) File.WriteAllText(outPath, formatted);
        Console.WriteLine($"    empreinte du solveur : {formatted} ({Steps} pas)");
    }

    private static int _logLines, _keyQueries;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int IsKeyDownCallback(int keyCode, nint user)
    {
        _keyQueries++;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void LogCallback(int level, byte* message, nint user) => Interlocked.Increment(ref _logLines);

    /// <summary>API C (version 15) appelée par pointeurs de fonctions, comme le ferait du C : cycle complet et codes d'erreur.</summary>
    public static void VerifyApi()
    {
        var apiVersion = (delegate* unmanaged[Cdecl]<int>)&Exports.ApiVersion;
        var frameViewSize = (delegate* unmanaged[Cdecl]<int>)&Exports.FrameViewSize;
        var create = (delegate* unmanaged[Cdecl]<RgHostOptions*, nint*, int>)&Exports.Create;
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        var notifyKey = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.NotifyKey;
        var sendAction = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.SendAction;
        var nextEvent = (delegate* unmanaged[Cdecl]<nint, HostEvent*, int>)&Exports.NextEvent;
        var destroy = (delegate* unmanaged[Cdecl]<nint, void>)&Exports.Destroy;
        var lastError = (delegate* unmanaged[Cdecl]<byte*, int, int>)&Exports.LastError;

        Require(apiVersion() == 18, $"rg_api_version {apiVersion()} (attendu 18)");
        Require(sizeof(RgHostOptions) == 112, $"rg_host_options : {sizeof(RgHostOptions)} octets (attendu 112)");
        RequireExports();
        Require(frameViewSize() == Unsafe.SizeOf<FrameView>(), "rg_frame_view_size != Unsafe.SizeOf<FrameView>()");

        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-native-api-"));
        Directory.CreateDirectory(userData);
        nint contentRoot = Marshal.StringToCoTaskMemUTF8(clientRoot), userDir = Marshal.StringToCoTaskMemUTF8(userData);
        nint vehicle = Marshal.StringToCoTaskMemUTF8(VehicleId), unknown = Marshal.StringToCoTaskMemUTF8("inconnu"), stage = Marshal.StringToCoTaskMemUTF8(StageId);
        try
        {
            RgHostOptions Make(nint vehicleId) => new()
            {
                StructSize = (uint)sizeof(RgHostOptions),
                ContentRoot = (byte*)contentRoot,
                UserDataDir = (byte*)userDir,
                VehicleId = (byte*)vehicleId,
                StageId = (byte*)stage,
                Engine = 1,
                Audio = 0,
                Focused = 1,
                IsKeyDown = &IsKeyDownCallback,
                Log = &LogCallback,
            };

            _logLines = 0;
            nint handle = 0;
            RgHostOptions o = Make(vehicle);
            using NativePace pace = new();
            int code;
            using (pace.Inject()) code = create(&o, &handle);
            Require(code == 0 && handle != 0, $"rg_host_create : {code}");
            try
            {
                Require(start(handle) == 0, "rg_host_start");
                pace.Attach(HostOf(handle));
                int second = start(handle);
                Require(second == -2, $"second rg_host_start : {second} (attendu -2)");
                FrameView view = default;
                for (int i = 0; i < 240; i++)
                {
                    Require(tick(handle, 0.008, &view) == 0, $"rg_host_tick {i}");
                    pace.Advance(0.008);
                }
                Require(view.Tick > 0, $"FrameView.Tick = {view.Tick} (attendu > 0)");
                // ToggleTelemetryPanel : sans effet dans GameHost.SendAction (le panneau est côté client).
                Require(sendAction(handle, (int)HostAction.ToggleTelemetryPanel) == 0, "rg_host_send_action");
                Require(sendAction(handle, 9999) == -1, "action hors énumération : -1 attendu");
                Require(notifyKey(handle, 'C') == 0, "rg_host_notify_key");
                HostEvent e = default;
                int drained = 0;
                while (nextEvent(handle, &e) == 1) Require(++drained <= HostEvents.Capacity, "file d'événements jamais vide");
                Require(nextEvent(handle, &e) == 0, "file non vidée");
                Require(tick(handle, 0.008, null) == -1, "view nul : -1 attendu");
                Require(tick(0, 0.008, &view) == -1, "tick sur poignée nulle : -1 attendu");
                Console.WriteLine($"    API C : Tick {view.Tick}, {drained} événement(s), {_logLines} ligne(s) de journal, {_keyQueries} lecture(s) de touches");
            }
            finally
            {
                pace.Dispose();
                destroy(handle);
                destroy(0);
            }
            Require(tick(handle, 0.008, null) == -1, "tick sur poignée libérée : -1 attendu");
            Require(_logLines > 0, "aucune ligne de journal reçue pendant le cycle");

            RgHostOptions bad = Make(vehicle);
            bad.StructSize = 12;
            nint none = 0;
            Require(create(&bad, &none) == -1, "struct_size faux : -1 attendu");
            bad.StructSize = 88;
            Require(create(&bad, &none) == -1, "struct_size 88 (version 1) : -1 attendu");
            bad.StructSize = 104;
            Require(create(&bad, &none) == -1, "struct_size 104 (versions 2 à 11) : -1 attendu");
            RgHostOptions offline = Make(vehicle);
            offline.OfflineStep = 1;
            code = create(&offline, &none);
            Require(code == -1 && none == 0, $"offline_step sans rejeu : {code} (attendu -1)");
            offline.OfflineStep = 2;
            Require(create(&offline, &none) == -1, "offline_step 2 : -1 attendu");
            RgHostOptions missing = Make(unknown);
            code = create(&missing, &none);
            Require(code == -3 && none == 0, $"vehicle_id inconnu : {code} (attendu -3)");
            byte* buffer = stackalloc byte[256];
            int length = lastError(buffer, 256);
            Require(length > 0 && buffer[0] != 0, "rg_last_error vide après une erreur");
        }
        finally
        {
            Marshal.FreeCoTaskMem(contentRoot);
            Marshal.FreeCoTaskMem(userDir);
            Marshal.FreeCoTaskMem(vehicle);
            Marshal.FreeCoTaskMem(unknown);
            Marshal.FreeCoTaskMem(stage);
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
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
