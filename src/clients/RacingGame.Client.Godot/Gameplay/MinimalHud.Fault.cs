using Godot;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>Fixed banner shown when the simulation has stopped on a fault (host event or <c>Health.Faulted</c>).</summary>
public partial class MinimalHud
{
    private const string FaultBannerText = "Simulation arrêtée — Maj+Échap : quitter";
    private Label? _faultBanner;

    /// <summary>
    /// Shows the banner. The text is composed once, on the first call; later calls (one per frame while the view reports the
    /// fault) return without allocating. <paramref name="detail"/> is the host event text, or empty; <paramref name="faultTick"/>
    /// is the step that failed (<c>Health.FaultTick</c>), or -1 when unknown.
    /// </summary>
    internal void ShowFault(string detail, long faultTick)
    {
        if (_faultBanner is null || _faultBanner.Visible) return;
        string step = faultTick >= 0 ? $" (pas {faultTick})" : "";
        _faultBanner.Text = detail.Length == 0 ? $"{FaultBannerText}{step}" : $"{FaultBannerText}{step}\n{detail}";
        _faultBanner.Show();
    }

    private Label? _pauseBanner;
    private int _pauseShown = -1;

    /// <summary>Bandeau de pause (<c>FrameView.PauseState</c> : 1 pause, 2 reprise, 3 pause dans le launcher) ; un seul texte par valeur affichée.</summary>
    internal void PresentPause(byte state, float countdown)
    {
        if (_pauseBanner is null) return;
        int key = state switch { 1 => 1, 2 => 100 + (int)Mathf.Ceil(countdown), 3 => 3, _ => 0 };
        if (key == _pauseShown) return;
        _pauseShown = key;
        if (key == 0) { _pauseBanner.Hide(); return; }
        _pauseBanner.Text = state switch
        {
            1 => "Pause — Échap : reprendre · Maj+Échap : quitter",
            3 => "Pause — réglages dans le launcher",
            _ => _composed.Of(_compose.Clear().Append("Reprise dans ").Append(key - 100))
        };
        _pauseBanner.Show();
    }

    private void BuildFaultBanner()
    {
        _pauseBanner = new Label
        {
            Name = "PauseBanner",
            AnchorLeft = 0.5f, AnchorRight = 0.5f,
            OffsetLeft = -360f, OffsetRight = 360f, OffsetTop = 160f, OffsetBottom = 220f,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false
        };
        _pauseBanner.AddThemeFontSizeOverride("font_size", 28);
        _pauseBanner.AddThemeColorOverride("font_outline_color", Colors.Black);
        _pauseBanner.AddThemeConstantOverride("outline_size", 8);
        AddChild(_pauseBanner);
        _faultBanner = new Label
        {
            Name = "FaultBanner",
            AnchorLeft = 0.5f, AnchorRight = 0.5f,
            OffsetLeft = -360f, OffsetRight = 360f, OffsetTop = 90f, OffsetBottom = 150f,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false
        };
        _faultBanner.AddThemeFontSizeOverride("font_size", 20);
        _faultBanner.AddThemeColorOverride("font_color", new Color(1f, 0.55f, 0.15f));
        _faultBanner.AddThemeColorOverride("font_outline_color", Colors.Black);
        _faultBanner.AddThemeConstantOverride("outline_size", 6);
        AddChild(_faultBanner);
    }
}
