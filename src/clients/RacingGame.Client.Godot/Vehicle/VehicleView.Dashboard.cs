using RacingGame.Client.Godot.Assembly;
using Godot;
using RacingGame.Host;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>Dashboard of the view: LEDs and screens, with their verification API.</summary>
public partial class VehicleView
{
    internal VehicleDashboardLights? DashboardLights => _dashboardLights;

    /// <summary>Dashboard screen from the vehicle package. Null leaves the model's screen texture. Resolved when the view enters the tree.</summary>
    internal void ConfigureDisplay(DashboardDisplayInfo? configuration, DashboardScreenLimits limits,
        DashboardDisplayInfo? timerConfiguration = null)
    {
        _timerConfiguration = timerConfiguration;
        _displayConfiguration = configuration;
        _displayLimits = limits;
    }

    /// <summary>Draws the dashboard screen; it is only rendered while <paramref name="visible"/> (interior view).</summary>
    internal void PresentDisplay(in DashboardView signals, in DashboardScreenView screen, double timeSeconds, bool visible)
    {
        if (_dashboardForced) return;
        _display?.Present(in signals, in screen, timeSeconds, visible);
        _timer?.Present(in signals, in screen, timeSeconds, visible);
    }

    internal void NotifyDisplay(string text, double timeSeconds) => _display?.Notify(text, timeSeconds);

    // Verification API for tools/godot/verify_dashboard_display.gd.
    public bool DashboardDisplayResolved() => _display is { SurfaceCount: > 0 };
    public int DashboardDisplaySurfaceCount() => _display?.SurfaceCount ?? 0;
    public global::Godot.Collections.Array<string> DashboardDisplayPages() => [.. _display?.Pages ?? []];
    public string DashboardDisplayPage() => _display?.CurrentPage ?? "";
    public bool ShowDashboardDisplayPage(string page)
    {
        int index = _display?.Pages.ToList().IndexOf(page) ?? -1;
        if (index < 0) return false;
        _forcedPage = index;
        _display?.SetPage(index);
        return true;
    }
    /// <summary>Verification only: the live page comes from the host (<c>view.DashScreen.Page</c>), this one holds until the next frame.</summary>
    public void StepDashboardDisplayPage(int delta)
    {
        int count = _display?.Pages.Count ?? 0;
        if (count == 0) return;
        _forcedPage = ((_forcedPage + delta) % count + count) % count;
        _display?.SetPage(_forcedPage);
    }
    public Texture2D? DashboardDisplayTexture() => _display?.Texture;
    public int LapTimerDisplaySurfaceCount() => _timer?.SurfaceCount ?? 0;

    /// <summary>Drives the dashboard LEDs from the published states. Does nothing for a vehicle without LEDs.</summary>
    internal void PresentDashboard(in DashboardScreenView screen)
    {
        if (!_dashboardForced) _dashboardLights?.Present(in screen);
    }

    private bool _dashboardForced;
    private int _forcedPage;

    // Verification API for tools/godot/verify_dashboard_leds.gd: GDScript cannot call internal members or pass structs.
    public int DashboardLedCount() => _dashboardLights?.LedCount ?? 0;

    public global::Godot.Collections.Array<string> DashboardMissingNodes() => [.. _dashboardLights?.MissingNodes ?? []];

    /// <summary>Freezes the live LEDs and screens and rehearses them in the host from named signals (an empty dictionary releases them).</summary>
    public void ForceDashboardSignals(global::Godot.Collections.Dictionary values, double timeSeconds)
    {
        if (_session is not { } session) return;
        _dashboardForced = values.Count > 0;
        if (!_dashboardForced)
        {
            DashboardRehearsalCommand release = default;
            session.RehearseDashboard(in release);
            return;
        }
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
                    // Indice = position du nom dans la description du véhicule.
                    int index = _info.Visual.DashboardSignals.TakeWhile(name => name != pair.Key.AsString()).Count();
                    if (index < _info.Visual.DashboardSignals.Count)
                    {
                        signals.Values[index] = pair.Value.AsSingle();
                        signals.AvailableMask |= 1UL << index;
                    }
                    break;
            }
        }
        StageView stage = new()
        {
            State = finished ? 2 : running ? 1 : 0, ElapsedSeconds = elapsed, BestSeconds = best ?? 0d, DeltaSeconds = delta ?? 0d,
            Flags = (byte)((delta.HasValue ? 1 : 0) | (best.HasValue ? 2 : 0)),
            HasDelta = delta.HasValue ? (byte)1 : (byte)0, HasBest = best.HasValue ? (byte)1 : (byte)0
        };
        DashboardRehearsalCommand command = new()
        {
            Active = 1, Signals = signals, Stage = stage, Page = _forcedPage, TimeSeconds = timeSeconds,
            TyrePresence = (byte)((tireTemp.HasValue ? 1 : 0) | (tirePressure.HasValue ? 2 : 0) | (brakeTemp.HasValue ? 4 : 0) | (tireOptimal.HasValue ? 8 : 0)),
            TyreTemperatureC = tireTemp ?? default, TyrePressureBar = tirePressure ?? default, DiscTemperatureC = brakeTemp ?? default,
            OptimalTemperatureC = tireOptimal ?? default
        };
        DashboardScreenView forced = session.RehearseDashboard(in command);
        _dashboardLights?.Present(in forced);
        _display?.Present(in signals, in forced, timeSeconds, true);
        _timer?.Present(in signals, in forced, timeSeconds, true);
    }

    private static System.Numerics.Vector4 ToNumerics(Vector4 v) => new(v.X, v.Y, v.Z, v.W);

    /// <summary>Emission of the LED at a model node path: material count, color and energy.</summary>
    public global::Godot.Collections.Dictionary DescribeDashboardLed(string nodePath)
    {
        global::Godot.Collections.Dictionary result = [];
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
