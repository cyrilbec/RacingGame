using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using RacingGame.Controls;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « natif : » de l'API C versions 2 à 4 : exports, <c>session_path</c>, <c>owns_user_data</c>, <c>link_name</c>, état de route, visuel du véhicule et en-têtes.
/// </summary>
internal static unsafe partial class NativeHostScenarios
{
    private sealed class Utf8 : IDisposable
    {
        private readonly List<nint> _blocks = [];

        public byte* Of(string? text)
        {
            if (text is null) return null;
            nint block = Marshal.StringToCoTaskMemUTF8(text);
            _blocks.Add(block);
            return (byte*)block;
        }

        public void Dispose()
        {
            foreach (nint block in _blocks) Marshal.FreeCoTaskMem(block);
        }
    }

    /// <summary>RACINGGAME_USERDATA pointe sur un dossier temporaire jusqu'à la fin du scénario.</summary>
    private sealed class UserScope : IDisposable
    {
        private readonly string? _previous = Environment.GetEnvironmentVariable(HostPaths.UserDataVariable);

        public UserScope()
        {
            Root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-native2-"));
            Directory.CreateDirectory(Root);
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, Root);
        }

        public string Root { get; }

        public string Sub(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, _previous);
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static RgHostOptions Make(Utf8 s, string clientRoot, string? userData, string? vehicle, string? stage, byte engine = 1) => new()
    {
        StructSize = (uint)sizeof(RgHostOptions),
        ContentRoot = s.Of(clientRoot),
        UserDataDir = s.Of(userData),
        VehicleId = s.Of(vehicle),
        StageId = s.Of(stage),
        Engine = engine,
        Focused = 1,
    };

    private static int CreateHost(RgHostOptions* o, out nint handle)
    {
        var create = (delegate* unmanaged[Cdecl]<RgHostOptions*, nint*, int>)&Exports.Create;
        nint h = 0;
        int code = create(o, &h);
        handle = h;
        return code;
    }

    private static void DestroyHost(nint handle)
    {
        var destroy = (delegate* unmanaged[Cdecl]<nint, void>)&Exports.Destroy;
        if (handle != 0) destroy(handle);
    }

    private static string LastError()
    {
        var lastError = (delegate* unmanaged[Cdecl]<byte*, int, int>)&Exports.LastError;
        byte* buffer = stackalloc byte[512];
        return lastError(buffer, 512) > 0 ? Str(buffer) ?? "" : "";
    }

    /// <summary>Véhicule et circuit du catalogue autres que les défauts de « options : requête de session ».</summary>
    private static (string Vehicle, string Stage) NonDefaultPair(string clientRoot)
    {
        using ScenarioDirectory catalog = new("rg-native2-catalog-");
        DirectoryHostContent content = new(clientRoot, catalog.Root);
        VehicleOption[] vehicles = HostSettings.Vehicles(content);
        StageOption[] stages = HostSettings.Stages(content);
        Require(vehicles.Length > 1 && stages.Length > 1, "le contenu du client offre au moins deux véhicules et deux circuits");
        return (Path.GetFileName(Path.GetDirectoryName(vehicles[1].ManifestPath))!, stages[1].Id);
    }

    private static SessionRequest RequestOf(string vehicle, string stage) => new()
    {
        VehicleId = vehicle, StageId = stage, Conditions = HostConditions.Dry,
    };

    private static (string? Vehicle, string? Stage) SessionOf(nint handle)
    {
        var sessionInfo = (delegate* unmanaged[Cdecl]<nint, RgSessionInfo**, int>)&Exports.SessionInfoExport;
        RgSessionInfo* info = null;
        Require(sessionInfo(handle, &info) == 0 && info != null, "rg_host_session_info");
        return (Str(info->Vehicle.Id), Str(info->Stage.Id));
    }

    /// <summary>Repère de route : égal à Info.Stage.RoadFrameAt (centre 1e-3, direction 1e-6), direction unitaire, arguments invalides refusés.</summary>
    public static void VerifyRoadFrame()
    {
        var roadFrame = (delegate* unmanaged[Cdecl]<nint, float, System.Numerics.Vector3*, System.Numerics.Vector3*, int>)&Exports.RoadFrame;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        RgHostOptions o = Make(s, clientRoot, scope.Sub("user"), VehicleId, "sebring");
        int code = CreateHost(&o, out nint handle);
        NativeHost reference = NativeHost.Create(o.ToManaged());
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            StageInfo stage = reference.Host.Info.Stage;
            float length = stage.RoadLengthMeters;
            foreach (float station in new[] { 0f, 0.25f * length, 0.5f * length, length + 100f })
            {
                System.Numerics.Vector3 center = default, forward = default;
                Require(roadFrame(handle, station, &center, &forward) == 0, $"rg_host_road_frame({station}) : {LastError()}");
                RoadFrameInfo expected = stage.RoadFrameAt(station);
                Require(MathF.Abs(center.X - expected.Center.X) <= 1e-3f && MathF.Abs(center.Y - expected.Center.Y) <= 1e-3f
                    && MathF.Abs(center.Z - expected.Center.Z) <= 1e-3f, $"centre à {station} : {center} (attendu {expected.Center})");
                Require(MathF.Abs(forward.X - expected.Forward.X) <= 1e-6f && MathF.Abs(forward.Y - expected.Forward.Y) <= 1e-6f
                    && MathF.Abs(forward.Z - expected.Forward.Z) <= 1e-6f, $"direction à {station} : {forward} (attendu {expected.Forward})");
                Require(MathF.Abs(forward.Length() - 1f) <= 1e-5f, $"|forward| = {forward.Length()} à {station}");
            }
            System.Numerics.Vector3 c = default, f = default;
            Require(roadFrame(handle, 0f, null, &f) == -1, "center NULL : -1 attendu");
            Require(roadFrame(handle, 0f, &c, null) == -1, "forward NULL : -1 attendu");
            Require(roadFrame(handle, float.NaN, &c, &f) == -1, "station NaN : -1 attendu");
            Require(roadFrame(0, 0f, &c, &f) == -1, "poignée nulle : -1 attendu");
        }
        finally
        {
            DestroyHost(handle);
            reference.Dispose();
        }
        Console.WriteLine("    repère de route natif : 4 stations égales à RoadFrameAt, arguments invalides refusés");
    }

    /// <summary>État de route : maillage, grilles, textures et traces égaux au bit près à l'hôte ; arguments invalides refusés.</summary>
    public static void VerifyRoadState()
    {
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        var roadOverlay = (delegate* unmanaged[Cdecl]<nint, RgRoadOverlayInfo*, int>)&Exports.RoadOverlay;
        var copyTexture = (delegate* unmanaged[Cdecl]<nint, int, byte*, int, int>)&Exports.CopyRoadTexture;
        var skidPoints = (delegate* unmanaged[Cdecl]<nint, SkidPointView*, int, int>)&Exports.SkidPoints;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        string requestPath = Path.Combine(scope.Sub("req"), "demande.json");
        new SessionRequest
        {
            VehicleId = VehicleId, StageId = StageId, RubberLevel = 1f,
            Conditions = new HostConditions(HostWeatherPreset.Constant, 30f, 0, 1d, HostInitialWater.Soaked, null),
        }.Save(requestPath);
        RgHostOptions o = Make(s, clientRoot, scope.Sub("user"), null, null);
        o.SessionPath = s.Of(requestPath);
        using NativePace pace = new();
        int code;
        nint handle;
        using (pace.Inject()) code = CreateHost(&o, out handle);
        FrameView* view = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            Require(sizeof(RgRoadOverlayInfo) == 104 && sizeof(SkidPointView) == 36,
                $"tailles : rg_road_overlay_info {sizeof(RgRoadOverlayInfo)} (104), rg_skid_point {sizeof(SkidPointView)} (36)");
            Require(start(handle) == 0, "rg_host_start");
            NativeHost host = Exports.Resolve(handle);
            pace.Attach(host);
            StageInfo stage = host.Host.Info.Stage;

            RgRoadOverlayInfo info = new() { StructSize = 104 };
            Require(roadOverlay(handle, &info) == 0 && info.Ready is 0 or 1, $"rg_host_road_overlay avant le premier tick : ready {info.Ready} {LastError()}");
            stage.OverlayMesh.Wait();
            OverlayMeshInfo mesh = stage.OverlayMesh.Result;
            Require(roadOverlay(handle, &info) == 0 && info.Ready == 1, $"maillage construit : ready {info.Ready} {LastError()}");
            Require(info.VertexCount == mesh.Positions.Length && info.IndexCount == mesh.Indices.Length && info.IndexCount % 3 == 0 && info.VertexCount > 0,
                $"comptes {info.VertexCount} / {info.IndexCount} (attendu {mesh.Positions.Length} / {mesh.Indices.Length})");
            void SameBytes<T>(void* native, T[] expected, string name) where T : unmanaged =>
                Require(native != null && new ReadOnlySpan<byte>(native, expected.Length * sizeof(T)).SequenceEqual(MemoryMarshal.AsBytes<T>(expected)),
                    $"{name} différent de l'hôte");
            SameBytes(info.Positions, mesh.Positions, "positions");
            SameBytes(info.Normals, mesh.Normals, "normales");
            SameBytes(info.Uvs, mesh.Uvs, "uvs");
            SameBytes(info.Indices, mesh.Indices, "indices");
            RgRoadOverlayInfo again = new() { StructSize = 104 };
            Require(roadOverlay(handle, &again) == 0 && again.Positions == info.Positions && again.Normals == info.Normals
                && again.Uvs == info.Uvs && again.Indices == info.Indices, "second appel : mêmes pointeurs attendus");

            Require(stage.Rubber is not null && stage.Water is not null && stage.RubberTexture is not null && stage.WaterTexture is not null,
                "la session annonce gomme et eau");
            RubberGridInfo rubber = stage.Rubber!.Value;
            WaterGridInfo water = stage.Water!.Value;
            RubberTextureInfo rubberTexture = stage.RubberTexture!.Value, waterTexture = stage.WaterTexture!.Value;
            RequireBits(info.RoadLengthM, stage.RoadLengthMeters, "road_length_m");
            Require(info.RubberStationCells == rubber.StationCells && info.RubberLateralCells == rubber.LateralCells, "grille de gomme");
            RequireBits(info.RubberHalfWidthM, rubber.HalfWidthMeters, "rubber_half_width_m");
            Require(info.RubberWidth == rubberTexture.Width && info.RubberHeight == rubberTexture.Height && info.RubberFormat == 1,
                $"texture de gomme {info.RubberWidth}x{info.RubberHeight} format {info.RubberFormat}");
            Require(info.WaterStationCells == water.StationCells && info.WaterLateralCells == water.LateralCells, "grille d'eau");
            RequireBits(info.WaterHalfWidthM, water.HalfWidthMeters, "water_half_width_m");
            RequireBits(info.WaterWetnessReferenceM, water.WetnessReferenceMeters, "water_wetness_reference_m");
            Require(info.WaterWidth == waterTexture.Width && info.WaterHeight == waterTexture.Height && info.WaterFormat == 0,
                $"texture d'eau {info.WaterWidth}x{info.WaterHeight} format {info.WaterFormat}");

            byte[] rubberBytes = new byte[info.RubberWidth * info.RubberHeight * 3], waterBytes = new byte[info.WaterWidth * info.WaterHeight];
            void CheckTexture(int kind, byte[] copy, ReadOnlySpan<byte> expected)
            {
                Require(copyTexture(handle, kind, null, 0) == copy.Length, $"texture {kind} : taille demandée (attendu {copy.Length})");
                fixed (byte* p = copy) Require(copyTexture(handle, kind, p, copy.Length) == copy.Length, $"texture {kind} : copie {LastError()}");
                Require(copy.AsSpan().SequenceEqual(expected[..copy.Length]), $"texture {kind} : octets différents de l'hôte");
            }
            SkidPointView[] points = new SkidPointView[((GameHost)host.Host).Buffers.SkidCapacity];
            void CheckSkid(int expected)
            {
                Require(skidPoints(handle, null, 0) == expected, $"traces disponibles : {skidPoints(handle, null, 0)} (attendu {expected})");
                fixed (SkidPointView* p = points) Require(skidPoints(handle, p, points.Length) == expected, "traces : nombre copié");
                Require(MemoryMarshal.AsBytes(points.AsSpan(0, expected)).SequenceEqual(MemoryMarshal.AsBytes(host.Host.Buffers.SkidPoints)),
                    "traces : octets différents de l'hôte");
            }
            for (int i = 0; i < 120; i++)
            {
                Require(tick(handle, 1d / 60d, view) == 0, "rg_host_tick");
                CheckSkid((int)view->Ground.SkidPointCount);
                pace.Advance(1d / 60d);
            }
            CheckTexture(0, rubberBytes, host.Host.Buffers.RubberTexture);
            CheckTexture(1, waterBytes, host.Host.Buffers.WaterTexture);
            Require(rubberBytes.Any(b => b > 0), "texture de gomme vide");
            Require(waterBytes.Any(b => b > 0), "texture d'eau vide");

            // La voiture à l'arrêt ne laisse pas de trace : points écrits dans les tampons de l'hôte pour comparer des octets non vides.
            Span<SkidPointView> area = ((GameHost)host.Host).Buffers.SkidWriteArea;
            for (int i = 0; i < 3; i++)
                area[i] = new SkidPointView
                {
                    Position = new(i + 1, i + 2, i + 3), Normal = System.Numerics.Vector3.UnitZ, Width = 30f + i, Intensity01 = .25f * i, RibbonId = 4u + (uint)i,
                };
            ((GameHost)host.Host).Buffers.CommitSkidPoints(3);
            CheckSkid(3);
            points.AsSpan().Clear();
            fixed (SkidPointView* p = points) Require(skidPoints(handle, p, 2) == 2 && p[1].RibbonId == 5u && p[2].RibbonId == 0u, "traces : copie limitée à la capacité");

            RgRoadOverlayInfo wrong = new() { StructSize = 100 };
            Require(roadOverlay(handle, &wrong) == -1, "struct_size 100 : -1 attendu");
            Require(roadOverlay(handle, null) == -1, "out NULL : -1 attendu");
            Require(copyTexture(handle, 7, null, 0) == -1, "kind 7 : -1 attendu");
            fixed (byte* p = waterBytes)
            {
                Require(copyTexture(handle, 1, p, waterBytes.Length - 1) == -1, "capacité trop petite : -1 attendu");
                Require(copyTexture(handle, 1, null, waterBytes.Length) == -1, "dst NULL avec capacité : -1 attendu");
                Require(copyTexture(0, 1, p, waterBytes.Length) == -1, "rg_host_copy_road_texture, poignée nulle : -1 attendu");
            }
            fixed (SkidPointView* p = points)
            {
                Require(skidPoints(handle, p, -1) == -1, "capacité négative : -1 attendu");
                Require(skidPoints(handle, null, 1) == -1, "traces, dst NULL avec capacité : -1 attendu");
            }
            Require(roadOverlay(0, &info) == -1, "rg_host_road_overlay, poignée nulle : -1 attendu");
            Require(skidPoints(0, null, 0) == -1, "rg_host_skid_points, poignée nulle : -1 attendu");
            Console.WriteLine($"    état de route natif : {info.VertexCount} sommets, {info.IndexCount} indices, gomme {info.RubberWidth}x{info.RubberHeight}, " +
                $"eau {info.WaterWidth}x{info.WaterHeight}, refus -1 vérifiés");
        }
        finally
        {
            pace.Dispose();
            DestroyHost(handle);
            NativeMemory.Free(view);
        }
    }

    /// <summary>Contrat : 60 exports (dont la table de liaison de bord de piste, API 25), dont ceux de la version 2, le repère de route, les trois de la version 3, un par version de 4 à 6 et les deux de la 7.</summary>
    private static void RequireExports()
    {
        string[] names =
        [
            .. typeof(Exports).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Select(m => m.GetCustomAttribute<UnmanagedCallersOnlyAttribute>()?.EntryPoint).OfType<string>(),
        ];
        Require(names.Length == 60, $"{names.Length} exports (attendu 60)");
        foreach (string added in new[]
        {
            "rg_session_resolve", "rg_host_notify_pointer", "rg_host_render_quality", "rg_host_display_mode", "rg_host_road_frame",
            "rg_host_road_overlay", "rg_host_copy_road_texture", "rg_host_skid_points", "rg_host_trackside_objects", "rg_host_trackside_bindings", "rg_host_copy_ffb_telemetry", "rg_host_vehicle_visual", "rg_host_set_anchors",
            "rg_host_set_keychain_contacts", "rg_host_set_wiper_geometry", "rg_host_set_windscreen", "rg_host_windscreen_water", "rg_host_set_body_bounds",
            "rg_host_settle_soft_parts", "rg_host_rehearse_dashboard", "rg_host_rehearse_wipers", "rg_host_set_tire_points", "rg_host_grass_chunk",
            "rg_host_free_camera_dragging", "rg_host_set_free_camera", "rg_host_set_viewer", "rg_host_replay_command",
            "rg_host_set_rain_override", "rg_host_force_tire_shape", "rg_host_paint_rubber_fixture", "rg_host_publish_water_fixture",
            "rg_host_present_free", "rg_host_ground_height", "rg_host_adjust_cockpit", "rg_host_adjust_seat", "rg_host_duplicate_profile",
            "rg_host_set_simulated_connected", "rg_host_set_simulated_axis", "rg_host_set_simulated_button",
            "rg_host_particle_spawns", "rg_host_particle_looks", "rg_host_birds", "rg_content_describe_stage", "rg_content_describe_vehicle", "rg_content_free",
        })
            Require(names.Contains(added), $"export {added} absent");
        string header = File.ReadAllText(Path.Combine(Path.GetDirectoryName(NativeHeaderWriter.HeaderPath())!, "rg_host.h"));
        int declared = Regex.Matches(header, @"^RG_API\s", RegexOptions.Multiline).Count;
        Require(declared == 60, $"rg_host.h déclare {declared} fonctions (attendu 60)");
    }

    /// <summary>Choix de la partie : session_path, dernière partie, identifiants seuls ; rg_session_resolve sans hôte ni verrou.</summary>
    public static void VerifySessionRequest()
    {
        var sessionResolve = (delegate* unmanaged[Cdecl]<RgHostOptions*, byte*, int, byte*, int, int>)&Exports.SessionResolve;
        string clientRoot = GameHostScenarios.FindClientRoot();
        (string vehicle, string stage) = NonDefaultPair(clientRoot);
        using UserScope scope = new();
        using Utf8 s = new();
        string userData = scope.Sub("user"), requestPath = Path.Combine(scope.Sub("req"), "demande.json");
        RequestOf(vehicle, stage).Save(requestPath);
        byte* pathBytes = s.Of(requestPath);

        RgHostOptions byPath = Make(s, clientRoot, userData, null, null);
        byPath.SessionPath = pathBytes;
        int code = CreateHost(&byPath, out nint handle);
        try
        {
            Require(code == 0 && handle != 0, $"session_path : {code} (attendu 0) {LastError()}");
            (string? v, string? st) = SessionOf(handle);
            Require(v == vehicle && st == stage, $"session_path : {v} / {st} (attendu {vehicle} / {stage})");
        }
        finally { DestroyHost(handle); }

        // Sans chemin ni identifiants : dernière partie (session-request.json du dossier utilisateur).
        RequestOf(vehicle, stage).Save(Path.Combine(userData, SessionRequest.FileName));
        RgHostOptions last = Make(s, clientRoot, userData, null, null);
        code = CreateHost(&last, out handle);
        try
        {
            Require(code == 0 && handle != 0, $"dernière partie : {code} (attendu 0) {LastError()}");
            (string? v, string? st) = SessionOf(handle);
            Require(v == vehicle && st == stage, $"dernière partie : {v} / {st} (attendu {vehicle} / {stage})");
        }
        finally { DestroyHost(handle); }

        RgHostOptions onlyVehicle = Make(s, clientRoot, userData, vehicle, null);
        Require(CreateHost(&onlyVehicle, out handle) == -1 && handle == 0, "véhicule sans circuit : -1 attendu");
        RgHostOptions onlyStage = Make(s, clientRoot, userData, null, stage);
        Require(CreateHost(&onlyStage, out handle) == -1 && handle == 0, "circuit sans véhicule : -1 attendu");
        RgHostOptions missing = Make(s, clientRoot, userData, null, null);
        missing.SessionPath = s.Of(Path.Combine(scope.Root, "absent.json"));
        code = CreateHost(&missing, out handle);
        DestroyHost(handle);
        Require(code == -3, $"fichier de requête absent : {code} (attendu -3)");

        // rg_session_resolve : mêmes identifiants, sans verrou ni thread résiduel.
        byte* vehicleOut = stackalloc byte[128];
        byte* stageOut = stackalloc byte[128];
        int threadsBefore = ThreadCount();
        byPath.OwnsUserData = 1;
        code = sessionResolve(&byPath, vehicleOut, 128, stageOut, 128);
        Require(code == 0, $"rg_session_resolve : {code} (attendu 0) {LastError()}");
        Require(Str(vehicleOut) == vehicle && Str(stageOut) == stage, $"rg_session_resolve : {Str(vehicleOut)} / {Str(stageOut)}");
        Require(!UserDataLock.IsHeld(userData), "rg_session_resolve ne prend aucun verrou");
        RgHostOptions viaLast = Make(s, clientRoot, userData, null, null);
        Require(sessionResolve(&viaLast, vehicleOut, 128, stageOut, 128) == 0 && Str(vehicleOut) == vehicle && Str(stageOut) == stage,
            "rg_session_resolve sans chemin : dernière partie");
        Require(sessionResolve(&byPath, vehicleOut, 1, stageOut, 128) == -1, "capacité de 1 octet : -1 attendu");
        int threadsAfter = SettledThreadCount(threadsBefore);
        Require(Math.Abs(threadsAfter - threadsBefore) <= 1, $"rg_session_resolve : threads {threadsBefore} -> {threadsAfter}");
        Console.WriteLine($"    requête de session : {vehicle} / {stage} par chemin et par dernière partie, 3 erreurs, résolution sans hôte");
    }

    /// <summary>Dossier du moteur sous RACINGGAME_USERDATA, commandes de Godot copiées, verrou pris par l'hôte.</summary>
    public static void VerifyUserDataLock()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        string godotControls = Path.Combine(HostPaths.EngineDirectory(HostEngine.Godot), "controls", "controls-profiles.json");
        Directory.CreateDirectory(Path.GetDirectoryName(godotControls)!);
        File.WriteAllText(godotControls, "{\"p\":1}");
        RgHostOptions o = Make(s, clientRoot, null, VehicleId, StageId);
        o.OwnsUserData = 1;
        int code = CreateHost(&o, out nint first);
        nint second = 0, third = 0;
        try
        {
            Require(code == 0 && first != 0, $"création avec user_data_dir NULL : {code} (attendu 0) {LastError()}");
            string unrealDir = Path.Combine(scope.Root, "unreal");
            Require(Directory.Exists(unrealDir), $"dossier Unreal {unrealDir} absent");
            Require(File.Exists(Path.Combine(unrealDir, "controls", "controls-profiles.json")), "commandes de Godot non copiées dans le dossier Unreal");
            code = CreateHost(&o, out second);
            Require(code == -2 && second == 0, $"seconde création avec verrou : {code} (attendu -2)");
            Require(LastError().Length > 0, "rg_last_error vide après le refus du verrou");
            DestroyHost(first);
            first = 0;
            code = CreateHost(&o, out third);
            Require(code == 0 && third != 0, $"création après rg_host_destroy : {code} (attendu 0) {LastError()}");
        }
        finally
        {
            DestroyHost(first); DestroyHost(second); DestroyHost(third);
        }
        Console.WriteLine("    dossier et verrou : dossier Unreal, commandes copiées, -2 puis 0 après destruction");
    }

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

    private static readonly (string Name, int Value)[] HeaderConstants =
    [
        ("RG_API_VERSION", 25), ("RG_BIRD_CAPACITY", HostBufferLimits.BirdCapacity), ("RG_RENDER_AUTO", HostRenderSettingValues.Auto), ("RG_PARTICLE_KIND_COUNT", ParticleKinds.Count), ("RG_PARTICLE_SPAWN_CAPACITY", HostBufferLimits.ParticleSpawnCapacity),("RG_MAX_WIPER_BLADES", RgWiperGeometry.MaxBlades), ("RG_MAX_WINDSCREEN_DROPS", 4096),
        ("RG_ANCHOR_INTERIOR", (int)RgCameraAnchors.Interior), ("RG_ANCHOR_SIDE_MIRRORS", (int)RgCameraAnchors.SideMirrors),
        ("RG_ROAD_TEXTURE_RUBBER", 0), ("RG_ROAD_TEXTURE_WATER", 1),
        ("RG_RIBBON_CELL_METERS", (int)SceneConstants.RibbonCellMeters), ("RG_GROUND_FIELD_TEXELS", HostBufferLimits.GroundFieldTexels),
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
