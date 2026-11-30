using Godot;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Host;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Vehicle;

/// <summary>Dashboard of the view: LEDs and screens, with their verification API.</summary>
public partial class VehicleView
{
    /// <summary>Dashboard LEDs from the vehicle package. Null leaves the model untouched. Resolved when the view enters the tree.</summary>
    internal void ConfigureDashboard(DashboardLightsConfiguration? configuration) => _dashboardConfiguration = configuration;

    internal VehicleDashboardLights? DashboardLights => _dashboardLights;

    /// <summary>Dashboard screen from the vehicle package. Null leaves the model's screen texture. Resolved when the view enters the tree.</summary>
    internal void ConfigureDisplay(DashboardDisplayConfiguration? configuration, DashboardScreenLimits limits,
        DashboardDisplayConfiguration? timerConfiguration = null)
    {
        _timerConfiguration = timerConfiguration;
        _displayConfiguration = configuration;
        _displayLimits = limits;
    }

    /// <summary>Draws the dashboard screen; it is only rendered while <paramref name="visible"/> (interior view).</summary>
    internal void PresentDisplay(in DashboardScreenData data, double timeSeconds, bool visible)
    {
        if (_dashboardForced) return;
        _display?.Present(in data, timeSeconds, visible);
        _timer?.Present(in data, timeSeconds, visible);
    }

    internal void StepDisplayPage(int delta) => _display?.StepPage(delta);
    internal void NotifyDisplay(string text, double timeSeconds) => _display?.Notify(text, timeSeconds);

    // Verification API for tools/verify_dashboard_display.gd.
    public bool DashboardDisplayResolved() => _display is { SurfaceCount: > 0 };
    public int DashboardDisplaySurfaceCount() => _display?.SurfaceCount ?? 0;
    public Godot.Collections.Array<string> DashboardDisplayPages() => [.. _display?.Pages ?? []];
    public string DashboardDisplayPage() => _display?.CurrentPage ?? "";
    public bool ShowDashboardDisplayPage(string page) => _display?.ShowPage(page) ?? false;
    public void StepDashboardDisplayPage(int delta) => _display?.StepPage(delta);
    public Texture2D? DashboardDisplayTexture() => _display?.Texture;
    public int LapTimerDisplaySurfaceCount() => _timer?.SurfaceCount ?? 0;

    /// <summary>Drives the dashboard LEDs. Does nothing for a vehicle without <c>dashboardLights</c>.</summary>
    internal void PresentDashboard(in DashboardView dashboard, double timeSeconds)
    {
        if (!_dashboardForced) _dashboardLights?.Present(in dashboard, timeSeconds);
    }

    private bool _dashboardForced;

    // Verification API for tools/verify_dashboard_leds.gd: GDScript cannot call internal members or pass structs.
    public int DashboardLedCount() => _dashboardLights?.LedCount ?? 0;

    public Godot.Collections.Array<string> DashboardMissingNodes() => [.. _dashboardLights?.MissingNodes ?? []];

    /// <summary>Freezes the live LEDs and drives them from named signals (an empty dictionary releases them).</summary>
    public void ForceDashboardSignals(Godot.Collections.Dictionary values, double timeSeconds)
    {
        _dashboardForced = values.Count > 0;
        if (!_dashboardForced) return;
        DashboardView signals = default;
        bool running = false, finished = false;
        double elapsed = 0d;
        double? best = null, delta = null;
        System.Numerics.Vector4? tireTemp = null, tirePressure = null, tireOptimal = null, brakeTemp = null;
        foreach (var pair in values)
        {
            // Keys prefixed "stage" and "tire" feed the screen with what the signals do not carry.
            switch (pair.Key.AsString())
            {
                case "stageRunning": running = pair.Value.AsSingle() > 0.5f; break;
                case "stageFinished": finished = pair.Value.AsSingle() > 0.5f; break;
                case "stageElapsed": elapsed = pair.Value.AsDouble(); break;
                case "stageBest": best = pair.Value.AsDouble(); break;
                case "stageDelta": delta = pair.Value.AsDouble(); break;
                case "tireTempC": tireTemp = ToNumerics(pair.Value.AsVector4()); break;
                case "tirePressureBar": tirePressure = ToNumerics(pair.Value.AsVector4()); break;
                case "tireOptimalC": tireOptimal = ToNumerics(pair.Value.AsVector4()); break;
                case "brakeTempC": brakeTemp = ToNumerics(pair.Value.AsVector4()); break;
                default:
                    if (DashboardSignalIds.TryGetIndex(pair.Key.AsString(), out int index))
                    {
                        signals.Values[index] = pair.Value.AsSingle();
                        signals.AvailableMask |= 1UL << index;
                    }
                    break;
            }
        }
        _dashboardLights?.Present(in signals, timeSeconds);
        StageView stage = new()
        {
            State = finished ? 2 : running ? 1 : 0, ElapsedSeconds = elapsed, BestSeconds = best ?? 0d, DeltaSeconds = delta ?? 0d,
            Flags = (byte)((delta.HasValue ? 1 : 0) | (best.HasValue ? 2 : 0))
        };
        DashboardScreenData forced = new(signals, stage, tireTemp, tirePressure, null, brakeTemp, tireOptimal);
        _display?.Present(in forced, timeSeconds, true);
        _timer?.Present(in forced, timeSeconds, true);
    }

    private static System.Numerics.Vector4 ToNumerics(Vector4 v) => new(v.X, v.Y, v.Z, v.W);

    /// <summary>Emission of the LED at a model node path: material count, color and energy.</summary>
    public Godot.Collections.Dictionary DescribeDashboardLed(string nodePath)
    {
        Godot.Collections.Dictionary result = [];
        if (_dashboardLights is null) return result;
        int index = _dashboardLights.Nodes.ToList().IndexOf(nodePath);
        if (index < 0) return result;
        var materials = _dashboardLights.MaterialsOf(index);
        result["materials"] = materials.Count;
        if (materials.Count > 0)
        {
            result["emission"] = materials[0].Emission;
            result["energy"] = materials[0].EmissionEnergyMultiplier;
            result["emission_enabled"] = materials[0].EmissionEnabled;
        }
        return result;
    }

    /// <summary>True when no material is shared between two LEDs (each LED owns duplicated materials).</summary>
    public bool DashboardMaterialsAreDistinct()
    {
        if (_dashboardLights is null) return false;
        HashSet<ulong> seen = [];
        for (int i = 0; i < _dashboardLights.LedCount; i++)
            foreach (var material in _dashboardLights.MaterialsOf(i))
                if (!seen.Add(material.GetInstanceId())) return false;
        return true;
    }
}
