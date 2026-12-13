using System.Globalization;
using System.Text;
using Godot;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Overlay « Performances graphiques » (réglage `render.set.perf_overlay`) : temps d'image, FPS, CPU de rendu, GPU, dessins,
/// primitives et VRAM, rafraîchis toutes les 0,5 s sur la fenêtre écoulée. Créé seulement si le réglage est affiché.
/// </summary>
internal sealed partial class PerfOverlay : CanvasLayer
{
    private const double RefreshPeriod = 0.5;
    private const float ReferenceHeight = 1080f;
    private const int LabelWidth = 11;

    private readonly StringBuilder _text = new(160);
    private readonly CultureInfo _culture = CultureInfo.InvariantCulture;
    private PanelContainer _panel = null!;
    private Label _label = null!;
    private Rid _viewport;
    private string _engine = "";
    private double _windowTime;
    private double _worstFrame;
    private int _frames;

    public override void _Ready()
    {
        Layer = 12;
        ProcessMode = ProcessModeEnum.Always;

        _panel = new PanelContainer { Name = "PerfPanel", MouseFilter = Control.MouseFilterEnum.Ignore };
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        // Ancré à droite, le panneau doit grandir vers la gauche : par défaut il sort de l'écran.
        _panel.GrowHorizontal = Control.GrowDirection.Begin;
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0.6f),
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6
        });
        AddChild(_panel);

        SystemFont font = new() { FontNames = ["Consolas", "monospace"] };
        _label = new Label { Name = "PerfText", MouseFilter = Control.MouseFilterEnum.Ignore };
        _label.AddThemeFontOverride("font", font);
        _label.AddThemeColorOverride("font_color", Colors.White);
        _panel.AddChild(_label);

        var version = Engine.GetVersionInfo();
        _engine = $"Godot {version["major"].AsInt64()}.{version["minor"].AsInt64()}";

        _viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
        Fit();
    }

    public override void _ExitTree() => RenderingServer.ViewportSetMeasureRenderTime(_viewport, false);

    public override void _Process(double delta)
    {
        _windowTime += delta;
        _frames++;
        if (delta > _worstFrame) _worstFrame = delta;
        if (_windowTime < RefreshPeriod) return;

        Refresh();
        _windowTime = 0;
        _worstFrame = 0;
        _frames = 0;
    }

    /// <summary>Recale la marge et la taille du texte sur la hauteur d'écran (1080 p = référence).</summary>
    private void Fit()
    {
        float scale = GetViewport().GetVisibleRect().Size.Y / ReferenceHeight;
        _panel.OffsetLeft = _panel.OffsetRight = -12f * scale;
        _panel.OffsetTop = 12f * scale;
        _label.AddThemeFontSizeOverride("font_size", Mathf.Max(1, Mathf.RoundToInt(15f * scale)));
    }

    private void Refresh()
    {
        Fit();
        double meanFrame = _windowTime / _frames;
        double fps = _frames / _windowTime;

        double cpuRender = RenderingServer.GetFrameSetupTimeCpu() + RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport);
        double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport);
        ulong drawCalls = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
        ulong primitives = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
        ulong vram = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed);

        _text.Clear();
        AppendLine("Image", (meanFrame * 1000).ToString("F1", _culture) + " ms");
        AppendLine("FPS", fps.ToString("F0", _culture));
        AppendLine("Pire", (_worstFrame * 1000).ToString("F1", _culture) + " ms");
        AppendLine("CPU rendu", cpuRender.ToString("F1", _culture) + " ms");
        AppendLine("GPU", gpu.ToString("F1", _culture) + " ms");
        AppendLine("Dessins", drawCalls.ToString(_culture));
        AppendLine("Primitives", (primitives / 1e6).ToString("F2", _culture) + " M");
        AppendLine("VRAM", (vram / 1048576.0).ToString("F0", _culture) + " Mio");
        _text.Append(_engine);
        _label.Text = _text.ToString();
    }

    private void AppendLine(string name, string value)
    {
        _text.Append(name.PadRight(LabelWidth)).Append(value).Append('\n');
    }
}
