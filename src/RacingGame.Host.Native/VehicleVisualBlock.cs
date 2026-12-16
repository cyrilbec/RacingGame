using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_wiper_blade_info</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgWiperBladeInfo
{
    public byte* Node, PivotMarker;
    public float SweepAngleDeg, RestAngleDeg, PhaseDeg, RadiusM;
}

/// <summary>Miroir de <c>rg_dash_element_info</c> (rg_host.h) : énumérations en <c>int</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgDashElementInfo
{
    public int Kind, Slot;
    public float X, Y, Width, Height;
    public byte* FixedText;
    public float FontSize;
    public int Align, Font, MaxLines;
    public float StrokeWidth;
    public int Direction;
    public float StartDegrees, EndDegrees, Thickness;
    public int ImageCount;
    public byte** ImagePaths;
    public float PivotX, PivotY;
}

/// <summary>Miroir de <c>rg_dash_page_info</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgDashPageInfo
{
    public byte* Id;
    public int ElementCount;
    public RgDashElementInfo* Elements;
}

/// <summary>Miroir de <c>rg_dash_notice_info</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgDashNoticeInfo
{
    public float X, Y, Width, Height;
    public HudColor Fill, Stroke;
    public float StrokeWidth;
    public HudColor TextColor;
    public float FontSize, TextBaseline, Padding;
    public int Align, MaxLines, Fade;
}

/// <summary>Miroir de <c>rg_display_screen</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgDisplayScreen
{
    public HudColor Background;
    public byte* FontFile;
    public int PageLayoutCount;
    public RgDashPageInfo* PageLayouts;
    public int LayerCount;
    public RgDashElementInfo* Layers;
    public int HasNotice;
    public RgDashNoticeInfo Notice;
}

/// <summary>Miroir de <c>rg_display_info</c> (rg_host.h) ; <see cref="Node"/> nul = écran absent.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgDisplayInfo
{
    public byte* Node;
    public int WidthPx, HeightPx;
    public fixed float UvOrigin[2];
    public fixed float UvSize[2];
    public int UvTransposed;
    public RgDisplayScreen* Screen;
    public int PageCount;
    public byte** Pages;
    public byte* FirstPage;
}

/// <summary>Miroir de <c>rg_vehicle_visual_info</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgVehicleVisualInfo
{
    public uint StructSize;
    public float ImportedWheelRadiusM, ImportedFrontWheelRadiusM;
    public byte* Harness, WindowNet, CenterMirror, Windshield, RearCameraScreen;
    public int SideMirrorCount;
    public byte** SideMirrors;
    public int CabinCount;
    public byte** Cabin;
    public int CenterMirrorIsCamera;
    public float CenterMirrorYawDeg, CenterMirrorPitchDeg;
    public int DamageZoneCount;
    public byte** DamageZoneNames;
    public int WiperCount;
    public RgWiperBladeInfo* Wipers;
    public byte* WiperMotorMarker;
    public RgDisplayInfo Dashboard, LapTimer;
    public byte* RainLightNode;
    public int RainLightBlink;
    public float RainLightHz;
    public int CabinLighting;
    public fixed float CabinCenterFromEyeM[3];
    public fixed float CabinSizeM[3];
    public fixed float CabinAmbientRgb[3];
    public float CabinAmbientEnergy, CabinReflectionIntensity;
    public float IdleRpm, RedlineRpm, WaterAlarmC, OilAlarmC, FuelCapacityKg, FuelDensityKgPerL, PitLimitKph;
    public int EngineMapCount;
    public byte** EngineMapNames;
    public float FrontWheelRadiusM, CgHeightM, CgLateralOffsetM, StaticSagM, SuspensionTravelFrontM, SuspensionTravelRearM;
    // API v15 : description de scène du véhicule, mètres, repère du moteur (axes seuls) ; zéro si la description est absente.
    public fixed float DriverEyeM[3];
    public fixed float SteeringPivotM[3];
    // API v19 : voyants et signaux du tableau de bord.
    public int DashboardLightCount, DashboardSignalCount;
    public byte** DashboardLightNodes, DashboardSignalNames;
    // API v28 : livrée choisie.
    public byte* LiveryId;
}

/// <summary>
/// Bloc natif unique du <c>rg_vehicle_visual_info</c> d'un véhicule : structure, puis tableaux et chaînes UTF-8 terminées par 0
/// à la suite. Libéré par <see cref="Dispose"/>.
/// </summary>
internal sealed unsafe class VehicleVisualBlock : IDisposable
{
    private byte* _block;

    private VehicleVisualBlock() { }

    /// <summary>Pointeur de la structure ; valable jusqu'à <see cref="Dispose"/>.</summary>
    public RgVehicleVisualInfo* Info => (RgVehicleVisualInfo*)_block;

    /// <param name="driverEye">Œil du conducteur dans le repère du moteur (<see cref="VehicleInfo.DriverEyeEngine"/>).</param>
    public static VehicleVisualBlock Build(VehicleVisualInfo visual, VehicleDynamicsInfo dynamics, Vector3 driverEye = default,
        Vector3 steeringPivot = default)
    {
        ArgumentNullException.ThrowIfNull(visual);
        ArgumentNullException.ThrowIfNull(dynamics);
        nuint size = Write(visual, dynamics, driverEye, steeringPivot, null);
        byte* block = (byte*)NativeMemory.AlignedAlloc(size, 16);
        try
        {
            NativeMemory.Clear(block, size);
            Write(visual, dynamics, driverEye, steeringPivot, block);
        }
        catch
        {
            NativeMemory.AlignedFree(block);
            throw;
        }
        return new VehicleVisualBlock { _block = block };
    }

    /// <summary>Écrit dans <paramref name="block"/> (ou compte seulement s'il est nul) et rend la taille totale.</summary>
    private static nuint Write(VehicleVisualInfo v, VehicleDynamicsInfo d, Vector3 eye, Vector3 pivot, byte* block)
    {
        nuint pos = 0;
        byte* Alloc(nuint size, nuint align)
        {
            pos = (pos + align - 1) & ~(align - 1);
            byte* p = block == null ? null : block + pos;
            pos += size;
            return p;
        }
        byte* Str(string? s)
        {
            if (s is null) return null;
            int n = Encoding.UTF8.GetByteCount(s);
            byte* p = Alloc((nuint)n + 1, 1);
            if (p != null)
            {
                fixed (char* c = s) Encoding.UTF8.GetBytes(c, s.Length, p, n);
                p[n] = 0;
            }
            return p;
        }
        byte** Strings(IReadOnlyList<string>? list)
        {
            if (list is null || list.Count == 0) return null;
            byte** array = (byte**)Alloc((nuint)(sizeof(byte*) * list.Count), (nuint)sizeof(byte*));
            for (int i = 0; i < list.Count; i++)
            {
                byte* s = Str(list[i]);
                if (array != null) array[i] = s;
            }
            return array;
        }
        RgDashElementInfo* Elements(IReadOnlyList<DashboardElementInfo> list)
        {
            if (list.Count == 0) return null;
            RgDashElementInfo* array = (RgDashElementInfo*)Alloc((nuint)(sizeof(RgDashElementInfo) * list.Count), 8);
            for (int i = 0; i < list.Count; i++)
            {
                DashboardElementInfo e = list[i];
                RgDashElementInfo o = new()
                {
                    Kind = (int)e.Kind, Slot = e.Slot, X = e.X, Y = e.Y, Width = e.Width, Height = e.Height, FixedText = Str(e.FixedText),
                    FontSize = e.FontSize, Align = (int)e.Align, Font = (int)e.Font, MaxLines = e.MaxLines, StrokeWidth = e.StrokeWidth,
                    Direction = (int)e.Direction, StartDegrees = e.StartDegrees, EndDegrees = e.EndDegrees, Thickness = e.Thickness,
                    ImageCount = e.ImagePaths.Count, ImagePaths = Strings(e.ImagePaths), PivotX = e.PivotX, PivotY = e.PivotY,
                };
                if (array != null) array[i] = o;
            }
            return array;
        }
        RgDisplayScreen* Screen(DashboardDisplayInfo d)
        {
            RgDisplayScreen* s = (RgDisplayScreen*)Alloc((nuint)sizeof(RgDisplayScreen), 8);
            RgDashPageInfo* pages = d.PageLayouts.Count == 0 ? null : (RgDashPageInfo*)Alloc((nuint)(sizeof(RgDashPageInfo) * d.PageLayouts.Count), 8);
            for (int i = 0; i < d.PageLayouts.Count; i++)
            {
                DashboardPageInfo page = d.PageLayouts[i];
                RgDashPageInfo o = new() { Id = Str(page.Id), ElementCount = page.Elements.Count, Elements = Elements(page.Elements) };
                if (pages != null) pages[i] = o;
            }
            RgDisplayScreen screen = new()
            {
                Background = d.Background, FontFile = Str(d.FontFile), PageLayoutCount = d.PageLayouts.Count, PageLayouts = pages,
                LayerCount = d.Layers.Count, Layers = Elements(d.Layers),
            };
            if (d.Notice is { } n)
            {
                screen.HasNotice = 1;
                screen.Notice = new RgDashNoticeInfo
                {
                    X = n.X, Y = n.Y, Width = n.Width, Height = n.Height, Fill = n.Fill, Stroke = n.Stroke, StrokeWidth = n.StrokeWidth,
                    TextColor = n.TextColor, FontSize = n.FontSize, TextBaseline = n.TextBaseline, Padding = n.Padding, Align = (int)n.Align,
                    MaxLines = n.MaxLines, Fade = n.Fade ? 1 : 0,
                };
            }
            if (s != null) *s = screen;
            return s;
        }
        RgDisplayInfo Display(DashboardDisplayInfo? d)
        {
            RgDisplayInfo o = default;
            if (d is null) return o;
            o.Node = Str(d.Node);
            o.WidthPx = d.WidthPixels;
            o.HeightPx = d.HeightPixels;
            o.UvOrigin[0] = d.UvOrigin[0]; o.UvOrigin[1] = d.UvOrigin[1];
            o.UvSize[0] = d.UvSize[0]; o.UvSize[1] = d.UvSize[1];
            o.UvTransposed = d.UvTransposed ? 1 : 0;
            o.Screen = Screen(d);
            o.PageCount = d.Pages.Count;
            o.Pages = Strings(d.Pages);
            o.FirstPage = Str(d.FirstPage);
            return o;
        }

        byte* head = Alloc((nuint)sizeof(RgVehicleVisualInfo), 16);
        VisualNodesInfo? nodes = v.Nodes;
        IReadOnlyList<WiperBladeInfo> blades = v.Wipers?.Blades ?? [];
        RgWiperBladeInfo* wipers = (RgWiperBladeInfo*)Alloc((nuint)(sizeof(RgWiperBladeInfo) * blades.Count), 8);
        for (int i = 0; i < blades.Count; i++)
        {
            WiperBladeInfo b = blades[i];
            RgWiperBladeInfo blade = new()
            {
                Node = Str(b.Node), PivotMarker = Str(b.PivotMarker), SweepAngleDeg = b.SweepAngleDeg,
                RestAngleDeg = b.RestAngleDeg, PhaseDeg = b.PhaseDeg, RadiusM = b.RadiusMeters,
            };
            if (wipers != null) wipers[i] = blade;
        }
        RgVehicleVisualInfo info = new()
        {
            StructSize = (uint)sizeof(RgVehicleVisualInfo),
            ImportedWheelRadiusM = v.ImportedWheelRadiusMeters,
            ImportedFrontWheelRadiusM = v.ImportedFrontWheelRadiusMeters,
            Harness = Str(nodes?.Harness),
            WindowNet = Str(nodes?.WindowNet),
            CenterMirror = Str(nodes?.CenterMirror),
            Windshield = Str(nodes?.Windshield),
            RearCameraScreen = Str(nodes?.RearCameraScreen),
            SideMirrorCount = nodes?.SideMirrors?.Count ?? 0,
            SideMirrors = Strings(nodes?.SideMirrors),
            CabinCount = nodes?.Cabin?.Count ?? 0,
            Cabin = Strings(nodes?.Cabin),
            CenterMirrorIsCamera = v.CenterMirror.IsCamera ? 1 : 0,
            CenterMirrorYawDeg = v.CenterMirror.YawDegrees,
            CenterMirrorPitchDeg = v.CenterMirror.PitchDegrees,
            DamageZoneCount = v.DamageZoneNames.Count,
            DamageZoneNames = Strings(v.DamageZoneNames),
            WiperCount = blades.Count,
            Wipers = blades.Count == 0 ? null : wipers,
            WiperMotorMarker = Str(v.Wipers?.MotorMarker),
            Dashboard = Display(v.DashboardDisplay),
            LapTimer = Display(v.LapTimerDisplay),
            RainLightNode = Str(v.RainLight?.Node),
            RainLightBlink = v.RainLight?.Blink == true ? 1 : 0,
            RainLightHz = v.RainLight?.FrequencyHz ?? 0f,
            IdleRpm = d.EngineIdleRpm,
            RedlineRpm = d.EngineRedlineRpm,
            WaterAlarmC = d.WaterAlarmC,
            OilAlarmC = d.OilAlarmC,
            FuelCapacityKg = d.FuelCapacityKg,
            FuelDensityKgPerL = d.FuelDensityKgPerLiter,
            PitLimitKph = d.PitLimitKph,
            EngineMapCount = d.EngineMapNames.Count,
            EngineMapNames = Strings(d.EngineMapNames),
            FrontWheelRadiusM = d.FrontWheelRadiusMeters,
            CgHeightM = d.CenterOfMassHeightMeters,
            CgLateralOffsetM = d.CenterOfMassLateralOffsetMeters,
            StaticSagM = d.StaticSagMeters,
            SuspensionTravelFrontM = d.SuspensionTravelFrontMeters,
            SuspensionTravelRearM = d.SuspensionTravelRearMeters,
            DashboardLightCount = v.DashboardLightNodes.Count,
            DashboardLightNodes = Strings(v.DashboardLightNodes),
            DashboardSignalCount = v.DashboardSignals.Count,
            DashboardSignalNames = Strings(v.DashboardSignals),
            LiveryId = Str(v.LiveryId),
        };
        if (v.CabinLighting is { } cabin)
        {
            info.CabinLighting = 1;
            for (int i = 0; i < 3; i++)
            {
                info.CabinCenterFromEyeM[i] = cabin.Center[i];
                info.CabinSizeM[i] = cabin.Size[i];
            }
            info.CabinAmbientRgb[0] = cabin.AmbientR;
            info.CabinAmbientRgb[1] = cabin.AmbientG;
            info.CabinAmbientRgb[2] = cabin.AmbientB;
            info.CabinAmbientEnergy = cabin.AmbientEnergy;
            info.CabinReflectionIntensity = cabin.ReflectionIntensity;
        }
        info.DriverEyeM[0] = eye.X; info.DriverEyeM[1] = eye.Y; info.DriverEyeM[2] = eye.Z;
        info.SteeringPivotM[0] = pivot.X; info.SteeringPivotM[1] = pivot.Y; info.SteeringPivotM[2] = pivot.Z;
        if (head != null) *(RgVehicleVisualInfo*)head = info;
        return pos;
    }

    public void Dispose()
    {
        byte* b = _block;
        _block = null;
        if (b != null) NativeMemory.AlignedFree(b);
    }
}
