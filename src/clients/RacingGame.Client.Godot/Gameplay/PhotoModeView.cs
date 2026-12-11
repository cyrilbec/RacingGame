using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Mode photo (plan 102) : masque le HUD, affiche une seule ligne d'aide en bas et enregistre l'image du viewport en PNG
/// dans le dossier Images quand <see cref="PhotoView.CaptureSerial"/> change.
/// </summary>
internal sealed partial class PhotoModeView : CanvasLayer
{
    private Label? _line;
    private uint _serial;
    private bool _seen, _capturing;
    private double _savedRemaining;
    private string _saved = string.Empty;

    public override void _Ready()
    {
        Layer = 100;
        _line = new Label
        {
            Name = "PhotoLine",
            AnchorLeft = 0f, AnchorRight = 1f, AnchorTop = 1f, AnchorBottom = 1f,
            OffsetTop = -44f, OffsetBottom = -12f,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false
        };
        _line.AddThemeFontSizeOverride("font_size", 18);
        _line.AddThemeColorOverride("font_outline_color", Colors.Black);
        _line.AddThemeConstantOverride("outline_size", 6);
        AddChild(_line);
    }

    internal void Present(in PhotoView photo, MinimalHud? hud)
    {
        bool active = photo.Active != 0;
        if (hud is not null) hud.Visible = !active;
        if (_line is null) return;
        if (!active)
        {
            _line.Visible = false;
            _seen = false; _capturing = false; _savedRemaining = 0;
            return;
        }
        if (!_seen) { _seen = true; _serial = photo.CaptureSerial; }
        else if (photo.CaptureSerial != _serial && !_capturing)
        {
            _serial = photo.CaptureSerial;
            _ = CaptureAsync();
        }
        if (_savedRemaining > 0) _savedRemaining -= GetProcessDeltaTime();
        string saved = _savedRemaining > 0 ? $" · {_saved}" : string.Empty;
        _line.Text = string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"Photo · {photo.FocalMm:0} mm · f/{photo.FNumber:0.0} · {photo.ExposureEv:+0.0;-0.0;+0.0} IL — Entrée : capturer · F11 : quitter{saved}");
        if (!_capturing) _line.Visible = true;
    }

    private async System.Threading.Tasks.Task CaptureAsync()
    {
        _capturing = true;
        if (_line is not null) _line.Visible = false;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        try
        {
            using Image image = GetViewport().GetTexture().GetImage();
            string folder = System.IO.Path.Combine(OS.GetSystemDir(OS.SystemDir.Pictures), "RacingGame");
            DirAccess.MakeDirRecursiveAbsolute(folder);
            string path = System.IO.Path.Combine(folder, $"racinggame-{DateTime.Now:yyyyMMdd-HHmmss}.png");
            _saved = image.SavePng(path) == Error.Ok ? "Enregistré" : "Échec de l'enregistrement";
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            _saved = "Échec de l'enregistrement";
        }
        _savedRemaining = 2.0;
        _capturing = false;
    }
}
