using Godot;

namespace RacingGame.Client.Gameplay;

/// <summary>Fixed banner shown when the simulation has stopped on a fault (host event or <c>Health.Faulted</c>).</summary>
public partial class MinimalHud
{
    private const string FaultBannerText = "Simulation arrêtée — retour au menu (Échap)";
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

    private void BuildFaultBanner()
    {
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
