using System.Globalization;
using Godot;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Client.Gameplay;

/// <summary>
/// Bandeau et touches du mode rejeu : pause et reprise, vitesse de lecture, redémarrage, fin de lecture. La logique (boucle
/// temps réel ralentie ou accélérée, détection de la fin, pause voulue) est celle de <c>ReplayDirector</c> dans <see cref="GameHost"/> ;
/// ce nœud ne fait que lire <see cref="GameHost.Replay"/>, envoyer les <see cref="HostAction"/> et afficher.
/// Touches : Espace pause/reprise, Page haut / Page bas vitesse, Retour arrière (ou la touche « Recommencer » du profil) début.
/// </summary>
internal partial class ReplayController : CanvasLayer
{
    /// <summary>Vitesses de lecture proposées, dans l'ordre des touches Page bas (plus lent) et Page haut (plus rapide).</summary>
    public static readonly double[] Speeds = [.25, .5, 1, 2, 4];

    private readonly GameHost _host;
    private readonly ReplayPlayback _playback;
    private ReplayStatus _status = new(false, false, 1d, 0d, 0d, 0, 0L, 0f, false);
    private Label _statusLabel = null!;
    private Label _warning = null!;
    private Label _endLabel = null!;

    public ReplayController(GameHost host, ReplayPlayback playback)
    {
        _host = host;
        _playback = playback;
        Layer = 5;
        Name = "ReplayController";
    }

    /// <summary>Vitesse de lecture courante (1 = temps réel).</summary>
    public double TimeScale => _status.TimeScale;
    /// <summary>Vrai si l'utilisateur a mis en pause ou si le replay est terminé.</summary>
    public bool IsPaused => _status.UserPaused || _status.Ended;
    public bool UserPaused => _status.UserPaused;
    public bool HasEnded => _status.Ended;
    public int StepCount => _playback.File.StepCount;
    public string Verdict => _playback.Verdict.Kind.ToString();
    public string VerdictMessage => _playback.Verdict.Message;
    public string VehicleId => _playback.File.Header.VehicleId;
    public string StageId => _playback.File.Header.StageId;
    /// <summary>Dernier pas simulé de l'essai courant (0 avant le premier).</summary>
    public long LatestTick => _status.LatestTick;
    public double SimulationSeconds => _status.SimulationSeconds;
    /// <summary>Progression sur l'axe du circuit, de 0 à 1, d'après le chrono de la spéciale.</summary>
    public float StageProgress => _status.StageProgress;

    public override void _Ready()
    {
        Control root = new() { Name = "Overlay", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        PanelContainer panel = new()
        {
            Name = "Banner",
            AnchorLeft = .5f, AnchorRight = .5f, AnchorTop = 0f, AnchorBottom = 0f,
            OffsetLeft = -300f, OffsetRight = 300f, OffsetTop = 12f,
            GrowHorizontal = Control.GrowDirection.Both,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleBoxFlat style = new()
        {
            BgColor = new Color(.035f, .045f, .05f, .84f),
            CornerRadiusTopLeft = 7, CornerRadiusTopRight = 7, CornerRadiusBottomLeft = 7, CornerRadiusBottomRight = 7,
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 8, ContentMarginBottom = 8
        };
        panel.AddThemeStyleboxOverride("panel", style);
        root.AddChild(panel);
        VBoxContainer rows = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(rows);
        _statusLabel = AddLabel(rows, "Status", 18, new Color(.78f, .93f, .72f));
        _warning = AddLabel(rows, "Warning", 13, new Color(1f, .76f, .61f));
        _warning.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _warning.CustomMinimumSize = new Vector2(560f, 0f);
        _warning.Visible = _playback.Verdict.Kind == ReplayVerdictKind.Avertissement;
        AddLabel(rows, "Help", 12, new Color(.80f, .83f, .82f)).Text =
            "Espace pause · Page haut / bas vitesse · Retour arrière ou R : début · Échap : options";

        _endLabel = new Label
        {
            Name = "Ended",
            AnchorLeft = .5f, AnchorRight = .5f, AnchorTop = .5f, AnchorBottom = .5f,
            OffsetLeft = -300f, OffsetRight = 300f, OffsetTop = -50f, OffsetBottom = 50f,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _endLabel.AddThemeFontSizeOverride("font_size", 34);
        _endLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _endLabel.AddThemeConstantOverride("outline_size", 8);
        root.AddChild(_endLabel);
        Refresh();
    }

    private static Label AddLabel(Container parent, string name, int size, Color color)
    {
        Label label = new() { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
        return label;
    }

    /// <summary>
    /// Appelé à chaque image après <see cref="GameHost.Tick"/> : relit l'état du rejeu, affiche les commandes enregistrées du pas
    /// présenté sur le HUD des entrées et rafraîchit le bandeau.
    /// </summary>
    public void Present(bool inputHudVisible, MinimalHud hud)
    {
        if (_host.Replay is { } status) _status = status;
        long tick = _status.LatestTick;
        if (tick >= 1 && tick <= StepCount)
        {
            DriverInputs command = _playback.File.Commands[(int)(tick - 1)];
            hud.PresentInputs(0f, command.Throttle, command.Brake, command.Clutch, command.Handbrake, inputHudVisible);
        }
        Refresh();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_host.Controls.IsEditing || @event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.PhysicalKeycode)
        {
            case Key.Space: TogglePause(); break;
            case Key.Pageup: _host.SendAction(HostAction.ReplaySpeedUp); break;
            case Key.Pagedown: _host.SendAction(HostAction.ReplaySpeedDown); break;
            case Key.Backspace: Restart(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    public void TogglePause() => _host.SendAction(HostAction.ReplayTogglePause);

    /// <summary>Règle la vitesse sur <see cref="Speeds"/>[<paramref name="index"/>] par autant de pas de vitesse que nécessaire.</summary>
    public void SetSpeed(int index)
    {
        index = Math.Clamp(index, 0, Speeds.Length - 1);
        int current = Array.FindIndex(Speeds, speed => Math.Abs(speed - (_host.Replay?.TimeScale ?? 1d)) < 1e-9);
        for (; current >= 0 && current < index; current++) _host.SendAction(HostAction.ReplaySpeedUp);
        for (; current > index; current--) _host.SendAction(HostAction.ReplaySpeedDown);
    }

    /// <summary>Remet le replay au pas 1 (même essai que la touche « Recommencer » : le spawn enregistré, source remise à zéro).</summary>
    public void Restart() => _host.SendAction(HostAction.ResetAttempt);

    private void Refresh()
    {
        if (_statusLabel is null) return;
        string state = _status.Ended ? "TERMINÉ" : _status.UserPaused ? "PAUSE" : "LECTURE";
        _statusLabel.Text = string.Create(CultureInfo.InvariantCulture,
            $"REJEU · {state} · ×{_status.TimeScale:0.##} · {Clock(SimulationSeconds)} / {Clock(_playback.File.DurationSeconds)}");
        string warning = _playback.Verdict.Message;
        if (_status.AwaitingStart)
            warning += " Appuyez sur Espace pour lancer la lecture.";
        _warning.Text = warning;
        _endLabel.Visible = _status.Ended;
        if (_status.Ended) _endLabel.Text = "Replay terminé\nRetour arrière ou R pour revoir";
    }

    private static string Clock(double seconds) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)(seconds / 60)}:{seconds % 60:00.0}");
}
