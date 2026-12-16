using RacingGame.Physics;
using System.Runtime.InteropServices;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

public static unsafe partial class NativeHostScenarios
{
    /// <summary>Visuel du véhicule : chaque champ du bloc égal à <c>Info.Vehicle.Visual</c> (chaînes, NULL, flottants au bit près, listes).</summary>
    public static void VerifyVehicleVisual()
    {
        var vehicleVisual = (delegate* unmanaged[Cdecl]<nint, int, RgVehicleVisualInfo**, int>)&Exports.VehicleVisual;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        RgHostOptions o = Make(s, clientRoot, scope.Sub("user"), VehicleId, StageId);
        int code = CreateHost(&o, out nint handle);
        NativeHost reference = NativeHost.Create(o.ToManaged());
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            Require(sizeof(RgWiperBladeInfo) == 32 && sizeof(RgDisplayInfo) == 72 && sizeof(RgVehicleVisualInfo) == 464,
                $"tailles : rg_wiper_blade_info {sizeof(RgWiperBladeInfo)} (32), rg_display_info {sizeof(RgDisplayInfo)} (72), " +
                $"rg_vehicle_visual_info {sizeof(RgVehicleVisualInfo)} (464)");
            SessionInfo session = reference.Host.Info;
            RgVehicleVisualInfo* info = null;
            Require(vehicleVisual(handle, 0, &info) == 0 && info != null, $"rg_host_vehicle_visual : {LastError()}");
            RgVehicleVisualInfo* again = null;
            Require(vehicleVisual(handle, 0, &again) == 0 && again == info, "second appel : même pointeur attendu");
            CheckVisual(info, session.Vehicle.Visual, session.Vehicle.Dynamics);
            for (int i = 0; i < session.Opponents.Count; i++)
            {
                RgVehicleVisualInfo* opponent = null;
                Require(vehicleVisual(handle, i + 1, &opponent) == 0 && opponent != null, $"adversaire {i + 1} : {LastError()}");
                CheckVisual(opponent, session.Opponents[i].Visual, session.Opponents[i].Dynamics);
            }
            RgVehicleVisualInfo* none = null;
            Require(session.Opponents.Count == 0, "session sans adversaire attendue");
            Require(vehicleVisual(handle, 1, &none) == -1, "vehicle = 1 sans adversaire : -1 attendu");
            Require(vehicleVisual(handle, -1, &none) == -1, "vehicle = -1 : -1 attendu");
            Require(vehicleVisual(handle, 0, null) == -1, "sortie nulle : -1 attendu");
            Require(vehicleVisual(0, 0, &none) == -1, "poignée nulle : -1 attendu");
            // Champs absents de la Porsche (second écran, feu de pluie, harnais...) : bloc construit sur un visuel entièrement rempli.
            VehicleVisualInfo full = session.Vehicle.Visual with
            {
                Nodes = new VisualNodesInfo("harnais", "filet", "rétro", "pare-brise", ["g", "d"], "écran", ["habitacle"]),
                CenterMirror = new CenterMirrorInfo(true, 1.5f, -2.5f),
                Wipers = new WipersInfo([new WiperBladeInfo("a", "pa", 90f, 1f, 0f, 0.5f), new WiperBladeInfo("b", "pb", 80f, 2f, 3f, 0.4f)], "moteur"),
                LapTimerDisplay = new DashboardDisplayInfo("chrono", 320, 160, [0.1f, 0.2f], [0.3f, 0.4f], true, ["p1", "p2"], "p2", default, null,
                    [new DashboardPageInfo("p1", []), new DashboardPageInfo("p2", [])], [], null),
                RainLight = new RainLightInfo("feu", true, 4f),
                LiveryId = "livree_test",
            };
            VehicleDynamicsInfo dynamics = session.Vehicle.Dynamics with { EngineMapNames = ["pluie", "course"] };
            using (VehicleVisualBlock block = VehicleVisualBlock.Build(full, dynamics)) CheckVisual(block.Info, full, dynamics);
            Console.WriteLine($"    visuel du véhicule : sizeof {sizeof(RgVehicleVisualInfo)}, {info->SideMirrorCount} rétroviseurs latéraux, " +
                $"{info->CabinCount} pièces d'habitacle, {info->DamageZoneCount} zones, {info->WiperCount} balais, " +
                $"écrans '{Str(info->Dashboard.Node)}' ({info->Dashboard.PageCount} pages) et '{Str(info->LapTimer.Node)}', feu '{Str(info->RainLightNode)}'");
        }
        finally
        {
            DestroyHost(handle);
            reference.Dispose();
        }
    }

    private static void CheckVisual(RgVehicleVisualInfo* v, VehicleVisualInfo e, VehicleDynamicsInfo d)
    {
        RequireBits(v->IdleRpm, d.EngineIdleRpm, "idle_rpm");
        RequireBits(v->RedlineRpm, d.EngineRedlineRpm, "redline_rpm");
        RequireBits(v->WaterAlarmC, d.WaterAlarmC, "water_alarm_c");
        RequireBits(v->OilAlarmC, d.OilAlarmC, "oil_alarm_c");
        RequireBits(v->FuelCapacityKg, d.FuelCapacityKg, "fuel_capacity_kg");
        RequireBits(v->FuelDensityKgPerL, d.FuelDensityKgPerLiter, "fuel_density_kg_per_l");
        RequireBits(v->PitLimitKph, d.PitLimitKph, "pit_limit_kph");
        RequireStrings(v->EngineMapNames, v->EngineMapCount, d.EngineMapNames, "engine_map_names");
        RequireBits(v->FrontWheelRadiusM, d.FrontWheelRadiusMeters, "front_wheel_radius_m");
        RequireBits(v->CgHeightM, d.CenterOfMassHeightMeters, "cg_height_m");
        RequireBits(v->CgLateralOffsetM, d.CenterOfMassLateralOffsetMeters, "cg_lateral_offset_m");
        RequireBits(v->StaticSagM, d.StaticSagMeters, "static_sag_m");
        RequireBits(v->SuspensionTravelFrontM, d.SuspensionTravelFrontMeters, "suspension_travel_front_m");
        RequireBits(v->SuspensionTravelRearM, d.SuspensionTravelRearMeters, "suspension_travel_rear_m");
        RequireString(v->LiveryId, e.LiveryId, "livery_id");
        Require(v->StructSize == (uint)sizeof(RgVehicleVisualInfo), $"struct_size {v->StructSize}");
        RequireBits(v->ImportedWheelRadiusM, e.ImportedWheelRadiusMeters, "imported_wheel_radius_m");
        RequireBits(v->ImportedFrontWheelRadiusM, e.ImportedFrontWheelRadiusMeters, "imported_front_wheel_radius_m");
        RequireString(v->Harness, e.Nodes?.Harness, "harness");
        RequireString(v->WindowNet, e.Nodes?.WindowNet, "window_net");
        RequireString(v->CenterMirror, e.Nodes?.CenterMirror, "center_mirror");
        RequireString(v->Windshield, e.Nodes?.Windshield, "windshield");
        RequireString(v->RearCameraScreen, e.Nodes?.RearCameraScreen, "rear_camera_screen");
        RequireStrings(v->SideMirrors, v->SideMirrorCount, e.Nodes?.SideMirrors, "side_mirrors");
        RequireStrings(v->Cabin, v->CabinCount, e.Nodes?.Cabin, "cabin");
        Require(v->CenterMirrorIsCamera == (e.CenterMirror.IsCamera ? 1 : 0), "center_mirror_is_camera");
        RequireBits(v->CenterMirrorYawDeg, e.CenterMirror.YawDegrees, "center_mirror_yaw_deg");
        RequireBits(v->CenterMirrorPitchDeg, e.CenterMirror.PitchDegrees, "center_mirror_pitch_deg");
        Require(e.DamageZoneNames.Count == 10, $"{e.DamageZoneNames.Count} zones de dégâts (attendu 10)");
        RequireStrings(v->DamageZoneNames, v->DamageZoneCount, e.DamageZoneNames, "damage_zone_names");

        int blades = e.Wipers?.Blades.Count ?? 0;
        Require(v->WiperCount == blades && (v->Wipers == null) == (blades == 0), $"wiper_count {v->WiperCount} (attendu {blades})");
        for (int i = 0; i < blades; i++)
        {
            RgWiperBladeInfo* b = v->Wipers + i;
            WiperBladeInfo x = e.Wipers!.Blades[i];
            RequireString(b->Node, x.Node, $"wipers[{i}].node");
            RequireString(b->PivotMarker, x.PivotMarker, $"wipers[{i}].pivot_marker");
            RequireBits(b->SweepAngleDeg, x.SweepAngleDeg, $"wipers[{i}].sweep_angle_deg");
            RequireBits(b->RestAngleDeg, x.RestAngleDeg, $"wipers[{i}].rest_angle_deg");
            RequireBits(b->PhaseDeg, x.PhaseDeg, $"wipers[{i}].phase_deg");
            RequireBits(b->RadiusM, x.RadiusMeters, $"wipers[{i}].radius_m");
        }
        RequireString(v->WiperMotorMarker, e.Wipers?.MotorMarker, "wiper_motor_marker");
        CheckDisplay(&v->Dashboard, e.DashboardDisplay, "dashboard");
        CheckDisplay(&v->LapTimer, e.LapTimerDisplay, "lap_timer");
        RequireString(v->RainLightNode, e.RainLight?.Node, "rain_light_node");
        Require(v->RainLightBlink == (e.RainLight?.Blink == true ? 1 : 0), "rain_light_blink");
        RequireBits(v->RainLightHz, e.RainLight?.FrequencyHz ?? 0f, "rain_light_hz");
        CabinLightingInfo? c = e.CabinLighting;
        Require(v->CabinLighting == (c is null ? 0 : 1), $"cabin_lighting {v->CabinLighting}");
        for (int i = 0; i < 3; i++)
        {
            RequireBits(v->CabinCenterFromEyeM[i], c?.Center[i] ?? 0f, $"cabin_center_from_eye_m[{i}]");
            RequireBits(v->CabinSizeM[i], c?.Size[i] ?? 0f, $"cabin_size_m[{i}]");
        }
        RequireBits(v->CabinAmbientRgb[0], c?.AmbientR ?? 0f, "cabin_ambient_rgb[0]");
        RequireBits(v->CabinAmbientRgb[1], c?.AmbientG ?? 0f, "cabin_ambient_rgb[1]");
        RequireBits(v->CabinAmbientRgb[2], c?.AmbientB ?? 0f, "cabin_ambient_rgb[2]");
        RequireBits(v->CabinAmbientEnergy, c?.AmbientEnergy ?? 0f, "cabin_ambient_energy");
        RequireBits(v->CabinReflectionIntensity, c?.ReflectionIntensity ?? 0f, "cabin_reflection_intensity");
    }

    private static void CheckDisplay(RgDisplayInfo* d, DashboardDisplayInfo? e, string name)
    {
        RequireString(d->Node, e?.Node, $"{name}.node");
        if (e is null)
        {
            Require(new ReadOnlySpan<byte>(d, sizeof(RgDisplayInfo)).IndexOfAnyExcept((byte)0) < 0, $"{name} absent : structure nulle attendue");
            return;
        }
        Require(d->WidthPx == e.WidthPixels && d->HeightPx == e.HeightPixels, $"{name} : {d->WidthPx}x{d->HeightPx}");
        Require(e.UvOrigin.Count == 2 && e.UvSize.Count == 2, $"{name} : uv à deux composantes attendus");
        for (int i = 0; i < 2; i++)
        {
            RequireBits(d->UvOrigin[i], e.UvOrigin[i], $"{name}.uv_origin[{i}]");
            RequireBits(d->UvSize[i], e.UvSize[i], $"{name}.uv_size[{i}]");
        }
        Require(d->UvTransposed == (e.UvTransposed ? 1 : 0), $"{name}.uv_transposed");
        Require(d->Screen != null && d->Screen->PageLayoutCount == e.PageLayouts.Count && d->Screen->LayerCount == e.Layers.Count,
            $"{name}.screen : {(d->Screen == null ? "NULL" : $"{d->Screen->PageLayoutCount} pages, {d->Screen->LayerCount} éléments de calque")} " +
            $"(attendu {e.PageLayouts.Count}, {e.Layers.Count})");
        for (int p = 0; p < e.PageLayouts.Count; p++)
        {
            RgDashPageInfo* page = d->Screen->PageLayouts + p;
            Require(page->ElementCount == e.PageLayouts[p].Elements.Count && Str(page->Id) == e.PageLayouts[p].Id, $"{name}.screen.pages[{p}]");
            for (int i = 0; i < page->ElementCount; i++)
            {
                DashboardElementInfo el = e.PageLayouts[p].Elements[i];
                Require(page->Elements[i].Kind == (int)el.Kind && page->Elements[i].Slot == el.Slot && page->Elements[i].ImageCount == el.ImagePaths.Count,
                    $"{name}.screen.pages[{p}].elements[{i}]");
            }
        }
        RequireStrings(d->Pages, d->PageCount, e.Pages, $"{name}.pages");
        RequireString(d->FirstPage, e.FirstPage, $"{name}.first_page");
    }

    private static void RequireString(byte* actual, string? expected, string name) =>
        Require((actual == null) == (expected is null) && Str(actual) == expected, $"{name} : {Str(actual) ?? "NULL"} (attendu {expected ?? "NULL"})");

    private static void RequireStrings(byte** actual, int count, IReadOnlyList<string>? expected, string name)
    {
        int length = expected?.Count ?? 0;
        Require(count == length && (actual == null) == (length == 0), $"{name} : {count} éléments (attendu {length})");
        for (int i = 0; i < length; i++) RequireString(actual[i], expected![i], $"{name}[{i}]");
    }
}
