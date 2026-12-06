using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>
/// API C de l'hôte. Chaque export attrape toute exception, mémorise son message (<see cref="ExportErrors"/>) et rend
/// un code ; aucune exception ne traverse la frontière.
/// </summary>
internal static unsafe partial class Exports
{
    internal const int ApiVersionValue = 18;

    [UnmanagedCallersOnly(EntryPoint = "rg_api_version", CallConvs = [typeof(CallConvCdecl)])]
    internal static int ApiVersion() => ApiVersionValue;

    [UnmanagedCallersOnly(EntryPoint = "rg_frame_view_size", CallConvs = [typeof(CallConvCdecl)])]
    internal static int FrameViewSize() => Unsafe.SizeOf<FrameView>();

    [UnmanagedCallersOnly(EntryPoint = "rg_host_create", CallConvs = [typeof(CallConvCdecl)])]
    internal static int Create(RgHostOptions* options, nint* handle)
    {
        try
        {
            if (options == null || handle == null) return ExportErrors.Fail(ExportErrors.Argument, "options ou sortie nulle.");
            *handle = 0;
            NativeHost host = NativeHost.Create(options->ToManaged());
            try
            {
                *handle = GCHandle.ToIntPtr(GCHandle.Alloc(host));
            }
            catch
            {
                host.Dispose();
                throw;
            }
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_start", CallConvs = [typeof(CallConvCdecl)])]
    internal static int Start(nint handle)
    {
        try
        {
            Resolve(handle).Start();
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_tick", CallConvs = [typeof(CallConvCdecl)])]
    internal static int Tick(nint handle, double realDt, FrameView* view)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (view == null) return ExportErrors.Fail(ExportErrors.Argument, "view nul.");
            host.Tick(realDt, ref *view);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_notify_key", CallConvs = [typeof(CallConvCdecl)])]
    internal static int NotifyKey(nint handle, int keyCode)
    {
        try
        {
            Resolve(handle).NotifyKey(keyCode);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_focused", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetFocused(nint handle, int focused)
    {
        try
        {
            Resolve(handle).SetFocused(focused != 0);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_send_action", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SendAction(nint handle, int action)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (!Enum.IsDefined((HostAction)action)) return ExportErrors.Fail(ExportErrors.Argument, $"action {action} inconnue.");
            host.Host.Commands.Send((HostAction)action);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_next_event", CallConvs = [typeof(CallConvCdecl)])]
    internal static int NextEvent(nint handle, HostEvent* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (output == null) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle.");
            return host.Host.Events.TryDequeueEvent(out *output) ? 1 : 0;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_session_info", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SessionInfoExport(nint handle, RgSessionInfo** output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (output == null) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle.");
            *output = host.SessionInfo;
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_destroy", CallConvs = [typeof(CallConvCdecl)])]
    internal static void Destroy(nint handle)
    {
        try
        {
            if (handle == 0) return;
            GCHandle gc = GCHandle.FromIntPtr(handle);
            // Poignée déjà libérée (second destroy) : ne rien libérer, la place peut avoir été reprise par une autre poignée.
            if (gc.Target is not NativeHost host) return;
            try { host.Dispose(); }
            finally { gc.Free(); }
        }
        catch (Exception e)
        {
            ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_last_error", CallConvs = [typeof(CallConvCdecl)])]
    internal static int LastError(byte* buffer, int capacity) => ExportErrors.CopyLast(buffer, capacity);

    [UnmanagedCallersOnly(EntryPoint = "rg_diag_solver_hash", CallConvs = [typeof(CallConvCdecl)])]
    internal static int DiagSolverHash(byte* contentRoot, byte* vehicleId, byte* stageId, int steps, ulong* output)
    {
        try
        {
            if (contentRoot == null || vehicleId == null || stageId == null || output == null || steps <= 0)
                return ExportErrors.Fail(ExportErrors.Argument, "argument nul ou nombre de pas invalide.");
            IHostFactory factory = NativeHostFactory.Current;
            IContentSource content = factory.UserData.OpenDiskContent(Marshal.PtrToStringUTF8((nint)contentRoot)!, Path.GetTempPath(), HostEngine.Godot);
            *output = factory.Descriptions.SolverHash(content, Marshal.PtrToStringUTF8((nint)vehicleId)!, Marshal.PtrToStringUTF8((nint)stageId)!, steps);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_session_resolve", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SessionResolve(RgHostOptions* options, byte* vehicleId, int vehicleCapacity, byte* stageId, int stageCapacity)
    {
        try
        {
            if (options == null || vehicleId == null || stageId == null) return ExportErrors.Fail(ExportErrors.Argument, "argument nul.");
            (string vehicle, string stage) = NativeHost.Resolve(options->ToManaged());
            if (!TryCopy(vehicle, vehicleId, vehicleCapacity) || !TryCopy(stage, stageId, stageCapacity))
                return ExportErrors.Fail(ExportErrors.Argument, "capacité insuffisante.");
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    private static bool TryCopy(string text, byte* buffer, int capacity)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        if (capacity < bytes.Length + 1) return false;
        Marshal.Copy(bytes, 0, (nint)buffer, bytes.Length);
        buffer[bytes.Length] = 0;
        return true;
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_notify_pointer", CallConvs = [typeof(CallConvCdecl)])]
    internal static int NotifyPointer(nint handle, int kind, float x, float y)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (kind is < 0 or > 5) return ExportErrors.Fail(ExportErrors.Argument, $"kind {kind} inconnu.");
            host.Host.NotifyPointer((HostPointerEvent)kind, x, y);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_render_quality", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RenderQuality(nint handle)
    {
        try { return (int)Resolve(handle).Host.Settings.RenderQuality; }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_render_effects", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RenderEffects(nint handle)
    {
        try { return Resolve(handle).Host.Settings.RenderEffects; }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_display_mode", CallConvs = [typeof(CallConvCdecl)])]
    internal static int DisplayMode(nint handle)
    {
        try { return (int)Resolve(handle).Host.Settings.DisplayMode; }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_road_frame", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RoadFrame(nint handle, float stationMeters, System.Numerics.Vector3* center, System.Numerics.Vector3* forward)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (center == null || forward == null) return ExportErrors.Fail(ExportErrors.Argument, "center ou forward nul.");
            if (!float.IsFinite(stationMeters)) return ExportErrors.Fail(ExportErrors.Argument, "station non finie.");
            RoadFrameInfo frame = host.Host.Info.Stage.RoadFrameAt(stationMeters);
            *center = frame.Center;
            *forward = frame.Forward;
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_road_overlay", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RoadOverlay(nint handle, RgRoadOverlayInfo* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (output == null) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle.");
            if (output->StructSize != (uint)sizeof(RgRoadOverlayInfo))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {output->StructSize} (attendu {sizeof(RgRoadOverlayInfo)}).");
            StageInfo stage = host.Host.Info.Stage;
            Task<OverlayMeshInfo> mesh = stage.OverlayMesh;
            if (mesh.IsFaulted || mesh.IsCanceled) return ExportErrors.Fail(ExportErrors.Data, "maillage de la superposition en échec");
            RgRoadOverlayInfo info = new() { StructSize = (uint)sizeof(RgRoadOverlayInfo), RoadLengthM = stage.RoadLengthMeters };
            if (mesh.IsCompletedSuccessfully)
            {
                RoadMeshBlock block = host.RoadMesh(mesh.Result);
                info.Ready = 1;
                info.VertexCount = block.VertexCount;
                info.IndexCount = block.IndexCount;
                info.Positions = block.Positions;
                info.Normals = block.Normals;
                info.Uvs = block.Uvs;
                info.Indices = block.Indices;
            }
            if (stage.Rubber is { } rubber)
            {
                info.RubberStationCells = rubber.StationCells;
                info.RubberLateralCells = rubber.LateralCells;
                info.RubberHalfWidthM = rubber.HalfWidthMeters;
            }
            if (stage.RubberTexture is { } rubberTexture)
            {
                info.RubberWidth = rubberTexture.Width;
                info.RubberHeight = rubberTexture.Height;
                info.RubberFormat = (int)rubberTexture.Format;
            }
            if (stage.Water is { } water)
            {
                info.WaterStationCells = water.StationCells;
                info.WaterLateralCells = water.LateralCells;
                info.WaterHalfWidthM = water.HalfWidthMeters;
                info.WaterWetnessReferenceM = water.WetnessReferenceMeters;
            }
            if (stage.WaterTexture is { } waterTexture)
            {
                info.WaterWidth = waterTexture.Width;
                info.WaterHeight = waterTexture.Height;
                info.WaterFormat = (int)waterTexture.Format;
            }
            *output = info;
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_copy_road_texture", CallConvs = [typeof(CallConvCdecl)])]
    internal static int CopyRoadTexture(nint handle, int kind, byte* destination, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (kind is < 0 or > 6) return ExportErrors.Fail(ExportErrors.Argument, $"kind {kind} inconnu.");
            ReadOnlySpan<byte> source;
            int size;
            if (kind == 6)
            {
                // Billes et débris posés par l'hôte : en-tête, table de pavés, transformations (format de ScatterPublisher) ; vide sans révision.
                source = host.Host.Buffers.ScatterBlob;
                size = source.Length;
                if (size == 0) return 0;
            }
            else if (kind >= 4)
            {
                // Bas-côtés : carte R8 (4) ou son état, 12 octets little endian : origine X, origine Y (float, m), révision (uint32) (5).
                if (kind == 4)
                {
                    source = host.Host.Buffers.VergeMap;
                    size = source.Length;
                    if (size == 0) return 0;
                }
                else
                {
                    Span<byte> state = stackalloc byte[12];
                    System.Numerics.Vector2 origin = host.Host.Buffers.VergeOriginMeters;
                    BitConverter.TryWriteBytes(state[..4], origin.X);
                    BitConverter.TryWriteBytes(state.Slice(4, 4), origin.Y);
                    BitConverter.TryWriteBytes(state.Slice(8, 4), host.Host.Buffers.VergeRevision);
                    if (destination == null && capacity == 0) return 12;
                    if (destination == null || capacity < 12) return ExportErrors.Fail(ExportErrors.Argument, $"destination nulle ou capacité {capacity} inférieure à 12.");
                    state.CopyTo(new Span<byte>(destination, capacity));
                    return 12;
                }
            }
            else if (kind >= 2)
            {
                // Herbe écrasée (2) et ornières (3) : RGBA8 de HostBuffers.GroundFieldTexels².
                source = kind == 2 ? host.Host.Buffers.GrassDamage : host.Host.Buffers.SoilRuts;
                size = source.Length;
            }
            else
            {
                StageInfo stage = host.Host.Info.Stage;
                bool rubber = kind == 0;
                if ((rubber ? stage.RubberTexture : stage.WaterTexture) is not { } texture) return 0;
                size = texture.Width * texture.Height * (texture.Format == HostTextureFormat.Rgb8 ? 3 : 1);
                source = rubber ? host.Host.Buffers.RubberTexture : host.Host.Buffers.WaterTexture;
            }
            if (destination == null && capacity == 0) return size;
            if (destination == null || capacity < size) return ExportErrors.Fail(ExportErrors.Argument, $"destination nulle ou capacité {capacity} inférieure à {size}.");
            source[..size].CopyTo(new Span<byte>(destination, capacity));
            return size;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_skid_points", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SkidPoints(nint handle, SkidPointView* destination, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (capacity < 0 || (destination == null && capacity > 0)) return ExportErrors.Fail(ExportErrors.Argument, $"destination nulle ou capacité {capacity} invalide.");
            ReadOnlySpan<SkidPointView> points = host.Host.Buffers.SkidPoints;
            if (destination == null) return points.Length;
            int count = Math.Min(capacity, points.Length);
            points[..count].CopyTo(new Span<SkidPointView>(destination, capacity));
            return count;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_vehicle_visual", CallConvs = [typeof(CallConvCdecl)])]
    internal static int VehicleVisual(nint handle, int vehicle, RgVehicleVisualInfo** output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (output == null) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle.");
            *output = host.VehicleVisual(vehicle);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_anchors", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetAnchors(nint handle, RgCameraAnchors* anchors)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (anchors == null) return ExportErrors.Fail(ExportErrors.Argument, "ancrages nuls.");
            if (anchors->StructSize != (uint)sizeof(RgCameraAnchors))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {anchors->StructSize} (attendu {sizeof(RgCameraAnchors)}).");
            host.Host.Commands.SetAnchors(anchors->ToCommand());
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_body_bounds", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetBodyBounds(nint handle, float* minMeters, float* maxMeters)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (minMeters == null || maxMeters == null) return ExportErrors.Fail(ExportErrors.Argument, "boîte nulle.");
            host.Host.Commands.SetBodyBounds(new Vector3(minMeters[0], minMeters[1], minMeters[2]), new Vector3(maxMeters[0], maxMeters[1], maxMeters[2]));
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_keychain_contacts", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetKeychainContacts(nint handle, float* boxMin, float* boxMax, float* glassPoint, float* glassNormal)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if ((boxMin == null) != (boxMax == null) || (glassPoint == null) != (glassNormal == null))
                return ExportErrors.Fail(ExportErrors.Argument, "boîte ou plan incomplet (les deux pointeurs, ou aucun).");
            for (int i = 0; i < 3; i++)
                if ((boxMin != null && !(float.IsFinite(boxMin[i]) && float.IsFinite(boxMax[i]))) || (glassPoint != null && !(float.IsFinite(glassPoint[i]) && float.IsFinite(glassNormal[i]))))
                    return ExportErrors.Fail(ExportErrors.Argument, "valeur non finie.");
            host.Host.Commands.SetKeychainContacts(new KeychainContactsCommand(
                boxMin == null ? null : new Vector3(boxMin[0], boxMin[1], boxMin[2]), boxMax == null ? null : new Vector3(boxMax[0], boxMax[1], boxMax[2]),
                glassPoint == null ? null : new Vector3(glassPoint[0], glassPoint[1], glassPoint[2]),
                glassNormal == null ? null : new Vector3(glassNormal[0], glassNormal[1], glassNormal[2])));
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_wiper_geometry", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetWiperGeometry(nint handle, RgWiperGeometry* geometry)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (geometry == null) return ExportErrors.Fail(ExportErrors.Argument, "géométrie nulle.");
            if (geometry->StructSize != (uint)sizeof(RgWiperGeometry))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {geometry->StructSize} (attendu {sizeof(RgWiperGeometry)}).");
            host.SetWiperGeometry(in *geometry);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_windscreen", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetWindscreen(nint handle, RgWindscreenFrame* frame)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (frame == null) return ExportErrors.Fail(ExportErrors.Argument, "pare-brise nul.");
            if (frame->StructSize != (uint)sizeof(RgWindscreenFrame))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {frame->StructSize} (attendu {sizeof(RgWindscreenFrame)}).");
            host.Host.Commands.SetWindscreen(frame->ToFrame());
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_windscreen_water", CallConvs = [typeof(CallConvCdecl)])]
    internal static int WindscreenWater(nint handle, RgWindscreenWater* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (output == null) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle.");
            if (output->StructSize != (uint)sizeof(RgWindscreenWater))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {output->StructSize} (attendu {sizeof(RgWindscreenWater)}).");
            host.WindscreenWater(output);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    /// <summary>Poignée nulle ou libérée :<see cref="ArgumentException"/> (code -1).</summary>
    internal static NativeHost Resolve(nint handle)
    {
        if (handle == 0) throw new ArgumentException("Poignée nulle.");
        try
        {
            return GCHandle.FromIntPtr(handle).Target as NativeHost ?? throw new ArgumentException("Poignée invalide.");
        }
        catch (InvalidOperationException)
        {
            throw new ArgumentException("Poignée libérée.");
        }
    }
}
