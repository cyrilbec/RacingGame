using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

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


    protected readonly IReadOnlyList<string> _pages;
    protected readonly DashboardScreenLimits _limits;
    protected Font _font = null!;
    protected DashboardView _signals;
    protected DashboardScreenView _screen;
    protected double _clock;
    protected double _noticeUntil;
    protected string _notice = "";
    protected int _page;

    protected DashboardScreen(IReadOnlyList<string> pages, string? firstPage, DashboardScreenLimits limits)
    {
        _pages = pages;
        _limits = limits;
        _page = firstPage is null ? 0 : Math.Max(0, pages.ToList().IndexOf(firstPage));
    }

    /// <summary>Builds the screen of a layout (<see cref="DashboardLayoutId"/>); the generic one for an unknown name.</summary>
    public static DashboardScreen Create(string layout, IReadOnlyList<string> pages, string? firstPage, DashboardScreenLimits limits) => layout switch
    {
        DashboardLayoutId.Gt3 => new Gt3DashboardScreen(pages, firstPage, limits),
        DashboardLayoutId.Amg => new AmgDashboardScreen(pages, firstPage, limits),
        DashboardLayoutId.LapTimer => new LapTimerDashboardScreen(pages, firstPage, limits),
        _ => new GenericDashboardScreen(pages, firstPage, limits)
    };

    public string CurrentPage => _pages[_page];
    public int PageCount => _pages.Count;

    public override void _Ready()
    {
        _font = ThemeDB.FallbackFont;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Verification tools only: the page shown until the next presented frame, whose page comes from the host.</summary>
    public void SetPage(int index)
    {
        _page = Math.Clamp(index, 0, _pages.Count - 1);
        QueueRedraw();
    }

    public bool ShowPage(string page)
    {
        int index = _pages.ToList().IndexOf(page);
        if (index < 0) return false;
        SetPage(index);
        return true;
    }

    public void Notify(string text, double clock)
    {
        _notice = text;
        _noticeUntil = clock + PresentationConstants.DashboardNoticeSeconds;
    }

    /// <summary>Stores the frame the host published: the page, the slots to draw and the raw signals for the lights.</summary>
    public void Present(in DashboardView signals, in DashboardScreenView screen, double clock)
    {
        _signals = signals;
        _screen = screen;
        _clock = clock;
        if (screen.PageCount > 0 && _pages.Count > 0) _page = Math.Min(screen.Page, _pages.Count - 1);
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

    protected bool Active(DashboardSignalId id) => (_signals.AvailableMask & (1UL << (int)id)) != 0 && _signals.Values[(int)id] > 0.5f;
    protected bool Blink(float hertz) => (int)(_clock * hertz * 2d) % 2 == 0;

    protected ref readonly DashSlotView SlotOf(DashSlot slot) => ref _screen.Slots[(int)slot];
    protected string SlotText(DashSlot slot) => _screen.Slots[(int)slot].Text.Text();
    protected bool SlotPresent(DashSlot slot) => _screen.Slots[(int)slot].Present != 0;
    protected float SlotValue(DashSlot slot) => _screen.Slots[(int)slot].Value;
    protected Color SlotColor(DashSlot slot) => ToColor(_screen.Slots[(int)slot].Color);

    protected static Color ToColor(HudColor color) => new(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f);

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
        float fade = Mathf.Clamp((float)(_noticeUntil - _clock) / (float)PresentationConstants.DashboardNoticeFadeSeconds, 0f, 1f);
        Rect2 box = new(size.X * 0.12f, size.Y * 0.3f, size.X * 0.76f, size.Y * 0.32f);
        DrawRect(box, new Color(0f, 0f, 0f, 0.88f * fade));
        DrawRect(box, new Color(Cyan, fade), false, 3f);
        Text(_notice, box.GetCenter().X, box.GetCenter().Y + 22, 56, new Color(White, fade), HorizontalAlignment.Center, box.Size.X);
    }
}
