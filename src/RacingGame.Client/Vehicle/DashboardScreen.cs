using Godot;
using RacingGame.Host;
using RacingGame.Physics.Dashboard;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Vehicle;

/// <summary>Per-frame data the dashboard screen draws. Wheel values are ordered front left, front right, rear left, rear right.</summary>
internal readonly record struct DashboardScreenData(
    DashboardView Signals, StageView Stage, NVector4? TireTempC, NVector4? TirePressureBar,
    NVector4? TireWear01, NVector4? BrakeTempC, NVector4? TireOptimalC, NVector4? TireFlatSpotMm = null);

/// <summary>Static facts of the vehicle the screen needs for its scales and alarms.</summary>
internal sealed record DashboardScreenLimits(
    float IdleRpm, float RedlineRpm, float WaterAlarmC, float OilAlarmC, float FuelCapacityKg,
    float FuelDensityKgPerLiter, float PitLimitKph, IReadOnlyList<string> EngineMapNames);

/// <summary>
/// Draws the pages of the dashboard screen with plain canvas items, for a <see cref="SubViewport"/>. It knows the
/// signals and the vehicle limits, never the model: the pages offered come from <c>dashboardDisplay.pages</c>.
/// </summary>
internal abstract partial class DashboardScreen : Control
{
    protected static readonly Color Background = new(0.015f, 0.02f, 0.03f);
    protected static readonly Color Panel = new(0.07f, 0.09f, 0.12f);
    protected static readonly Color Dim = new(0.45f, 0.52f, 0.6f);
    protected static readonly Color White = new(0.95f, 0.97f, 1f);
    protected static readonly Color Green = new(0.18f, 0.9f, 0.4f);
    protected static readonly Color Amber = new(1f, 0.69f, 0.05f);
    protected static readonly Color Red = new(1f, 0.2f, 0.12f);
    protected static readonly Color Blue = new(0.25f, 0.6f, 1f);
    protected static readonly Color Cyan = new(0.3f, 0.9f, 0.95f);

    protected const float NoticeSeconds = 1.6f;

    protected readonly IReadOnlyList<string> _pages;
    protected readonly DashboardScreenLimits _limits;
    protected Font _font = null!;
    protected DashboardScreenData _data;
    protected double _clock;
    protected double _noticeUntil;
    protected string _notice = "";
    protected int _page;
    // Fuel flow in kg/s, smoothed, for the range estimate.
    protected float _lastFuelKg = float.NaN;
    protected double _lastFuelClock;
    protected float _fuelFlowKgPerSecond;

    protected DashboardScreen(IReadOnlyList<string> pages, string? firstPage, DashboardScreenLimits limits)
    {
        _pages = pages;
        _limits = limits;
        _page = firstPage is null ? 0 : Math.Max(0, pages.ToList().IndexOf(firstPage));
    }

    /// <summary>Builds the screen of a layout (<see cref="DashboardLayout"/>); the generic one for an unknown name.</summary>
    public static DashboardScreen Create(string layout, IReadOnlyList<string> pages, string? firstPage, DashboardScreenLimits limits) => layout switch
    {
        DashboardLayout.Gt3 => new Gt3DashboardScreen(pages, firstPage, limits),
        DashboardLayout.Amg => new AmgDashboardScreen(pages, firstPage, limits),
        DashboardLayout.LapTimer => new LapTimerDashboardScreen(pages, firstPage, limits),
        _ => new GenericDashboardScreen(pages, firstPage, limits)
    };

    public string CurrentPage => _pages[_page];
    public int PageCount => _pages.Count;

    public override void _Ready()
    {
        _font = ThemeDB.FallbackFont;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void StepPage(int delta)
    {
        _page = ((_page + delta) % _pages.Count + _pages.Count) % _pages.Count;
        QueueRedraw();
    }

    public bool ShowPage(string page)
    {
        int index = _pages.ToList().IndexOf(page);
        if (index < 0) return false;
        _page = index;
        QueueRedraw();
        return true;
    }

    public void Notify(string text, double clock)
    {
        _notice = text;
        _noticeUntil = clock + NoticeSeconds;
    }

    public void Present(in DashboardScreenData data, double clock)
    {
        _data = data;
        _clock = clock;
        if (data.Signals.TryGet(DashboardSignalId.FuelKg, out float fuel))
        {
            if (!float.IsNaN(_lastFuelKg) && clock > _lastFuelClock + 0.5)
            {
                float flow = Math.Max(0f, (_lastFuelKg - fuel) / (float)(clock - _lastFuelClock));
                _fuelFlowKgPerSecond += (flow - _fuelFlowKgPerSecond) * 0.2f;
                _lastFuelKg = fuel;
                _lastFuelClock = clock;
            }
            else if (float.IsNaN(_lastFuelKg) || fuel > _lastFuelKg + 0.01f)
            {
                _lastFuelKg = fuel;
                _lastFuelClock = clock;
                _fuelFlowKgPerSecond = 0f;
            }
        }
        OnPresented();
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), Background);
        DrawLayout(new Rect2(Vector2.Zero, size));
        if (_clock < _noticeUntil) DrawNotice(size);
    }

    /// <summary>Draws the current page of the layout inside the given bounds.</summary>
    protected abstract void DrawLayout(Rect2 bounds);

    /// <summary>Called for each presented frame, after the data is stored, so a layout can track what changed.</summary>
    protected virtual void OnPresented() { }


    // ---------------------------------------------------------------- values

    protected float Signal(DashboardSignalId id) => _data.Signals.TryGet(id, out float value) ? value : 0f;
    protected float? Signals(DashboardSignalId id) => _data.Signals.TryGet(id, out float value) ? value : null;
    protected bool Active(DashboardSignalId id) => _data.Signals.TryGet(id, out float value) && value > 0.5f;
    protected bool Blink(float hertz) => (int)(_clock * hertz * 2d) % 2 == 0;

    protected static float Element(NVector4? vector, int index, float fallback) => vector is { } v
        ? index switch { 0 => v.X, 1 => v.Y, 2 => v.Z, _ => v.W } : fallback;

    /// <summary>Level of an adjustable aid, "ON" or "—" for a fixed one, and "OFF" when switched off.</summary>
    protected string AidValue(DashboardSignalId levelSignal, DashboardSignalId activeSignal)
    {
        if (_data.Signals.TryGet(levelSignal, out float level)) return level < 0.5f ? "OFF" : ((int)level).ToString();
        return _data.Signals.IsAvailable(activeSignal) ? "ON" : "—";
    }

    protected string AidSetupText(DashboardSignalId levelSignal) => _data.Signals.TryGet(levelSignal, out float level)
        ? (level < 0.5f ? "coupé" : $"niveau {(int)level}") : "fixe";

    protected float LevelFraction(DashboardSignalId levelSignal) => _data.Signals.TryGet(levelSignal, out float level)
        ? Mathf.Clamp(level / 12f, 0f, 1f) : -1f;

    protected string BrakeBiasText() => Signals(DashboardSignalId.BrakeBiasFrontPercent) is { } bias ? $"{bias:0.0}" : "—";

    protected string EngineMapText(bool short_)
    {
        if (!_data.Signals.TryGet(DashboardSignalId.EngineMap, out float map)) return short_ ? "—" : "fixe";
        int index = (int)map;
        string name = index >= 1 && index <= _limits.EngineMapNames.Count ? _limits.EngineMapNames[index - 1] : "";
        return short_ || name.Length == 0 ? index.ToString() : $"{index} · {name}";
    }

    protected float EngineMapFraction() => _data.Signals.TryGet(DashboardSignalId.EngineMap, out float map) && _limits.EngineMapNames.Count > 1
        ? (map - 1f) / (_limits.EngineMapNames.Count - 1) : -1f;

    protected static string FormatTime(double seconds)
    {
        int minutes = (int)(seconds / 60d);
        return $"{minutes}:{seconds - minutes * 60d:00.000}";
    }

    protected static string FormatMinutes(float seconds) => seconds >= 36000f ? "—" : $"{(int)(seconds / 60f)} min {(int)(seconds % 60f):00} s";

    protected void Text(string text, float x, float baseline, int size, Color color,
        HorizontalAlignment alignment = HorizontalAlignment.Left, float width = -1f)
    {
        // For centred and right-aligned text, x is the middle or right edge of a box of the given width.
        float left = alignment switch
        {
            HorizontalAlignment.Center when width > 0f => x - width / 2f,
            HorizontalAlignment.Right when width > 0f => x - width,
            _ => x
        };
        DrawString(_font, new Vector2(left, baseline), text, alignment, width, size, color);
    }

    protected void Bar(Rect2 rect, float fraction, Color color)
    {
        DrawRect(rect, new Color(1, 1, 1, 0.1f));
        DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X * Mathf.Clamp(fraction, 0f, 1f), rect.Size.Y)), color);
    }

    protected virtual void DrawNotice(Vector2 size)
    {
        float fade = Mathf.Clamp((float)(_noticeUntil - _clock) / 0.3f, 0f, 1f);
        Rect2 box = new(size.X * 0.12f, size.Y * 0.3f, size.X * 0.76f, size.Y * 0.32f);
        DrawRect(box, new Color(0f, 0f, 0f, 0.88f * fade));
        DrawRect(box, new Color(Cyan, fade), false, 3f);
        Text(_notice, box.GetCenter().X, box.GetCenter().Y + 22, 56, new Color(White, fade), HorizontalAlignment.Center, box.Size.X);
    }
}
