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

/// <summary>
/// Scénarios « natif : » de l'API C versions 2 à 4 : exports, <c>session_path</c>, <c>owns_user_data</c>, <c>link_name</c>, état de route, visuel du véhicule et en-têtes.
/// </summary>
public static unsafe partial class NativeHostScenarios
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

    /// <summary>Contrat : 61 exports (dont la table de liaison de bord de piste, API 25, et le réglage de rendu effectif, plan 128), dont ceux de la version 2, le repère de route, les trois de la version 3, un par version de 4 à 6 et les deux de la 7.</summary>
    private static void RequireExports()
    {
        string[] names =
        [
            .. typeof(Exports).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Select(m => m.GetCustomAttribute<UnmanagedCallersOnlyAttribute>()?.EntryPoint).OfType<string>(),
        ];
        Require(names.Length == 61, $"{names.Length} exports (attendu 61)");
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
            "rg_host_render_setting_effective", "rg_host_particle_spawns", "rg_host_particle_looks", "rg_host_birds", "rg_content_describe_stage", "rg_content_describe_vehicle", "rg_content_free",
        })
            Require(names.Contains(added), $"export {added} absent");
        string header = File.ReadAllText(Path.Combine(Path.GetDirectoryName(NativeHeaderWriter.HeaderPath())!, "rg_host.h"));
        int declared = Regex.Matches(header, @"^RG_API\s", RegexOptions.Multiline).Count;
        Require(declared == 61, $"rg_host.h déclare {declared} fonctions (attendu 61)");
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
}
