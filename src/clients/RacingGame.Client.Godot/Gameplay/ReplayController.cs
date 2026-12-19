using Godot;
using RacingGame.Host;
using HostReplayCommand = RacingGame.Host.ReplayCommand;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Bandeau et touches du mode rejeu : pause et reprise, vitesse de lecture, redémarrage, fin de lecture. La logique (boucle
/// temps réel ralentie ou accélérée, détection de la fin, pause voulue) est celle de <c>ReplayDirector</c> dans <see cref="IGameSession"/> ;
/// ce nœud ne fait que lire <see cref="FrameView.Replay"/>, envoyer les <see cref="HostAction"/> et afficher.
/// Touches : Espace pause/reprise, Page haut / Page bas vitesse, Retour arrière (ou la touche « Recommencer » du profil) début.
/// </summary>
internal partial class ReplayController : CanvasLayer
{
    /// <summary>Vitesses de lecture proposées, dans l'ordre des touches Page bas (plus lent) et Page haut (plus rapide).</summary>
    public static readonly double[] Speeds = [.25, .5, 1, 2, 4];

    private readonly IGameSession _host;
    private readonly SessionStart _playback;
    private ReplayView _status = new() { TimeScale = 1d };
    private HudView _hud;
    private bool _hasFrame;
    private Utf8TextCache _replayStatusText, _replayWarningText, _replayHelpText;
    private string? _warningShown;
    private bool _warningFromVerdict;
    private Label _statusLabel = null!;
    private Label _warning = null!;
    private Label _endLabel = null!;
    private Label _helpLabel = null!;

    public ReplayController(IGameSession host, SessionStart playback)
    {
        _host = host;
        _playback = playback;
        Layer = 5;
        Name = "ReplayController";
    }

    /// <summary>Vitesse de lecture courante (1 = temps réel).</summary>
    public double TimeScale => _status.TimeScale;
    /// <summary>Vrai si l'utilisateur a mis en pause ou si le replay est terminé.</summary>
    public bool IsPaused => _status.UserPaused != 0 || _status.Ended != 0;
    public bool UserPaused => _status.UserPaused != 0;
    public bool HasEnded => _status.Ended != 0;
    public string Verdict => _playback.ReplayStartsPaused ? "Avertissement" : "Exact";
    public string VerdictMessage => _playback.ReplayVerdictMessage;
    public string VehicleId => _playback.VehicleId;
    public string StageId => _playback.StageId;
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
        _warning.Visible = _playback.ReplayStartsPaused;
        _helpLabel = AddLabel(rows, "Help", 12, new Color(.80f, .83f, .82f));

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
    /// Appelé à chaque image après <see cref="IGameSession.Tick"/> : relit l'état du rejeu et rafraîchit le bandeau.
    /// </summary>
    public void Present(in FrameView view)
    {
        if (view.Version != 0 && view.Replay.Active != 0) { _status = view.Replay; _hud = view.Hud; _hasFrame = true; }
        Refresh();
    }

    public void TogglePause() => _host.Commands.Replay(new HostReplayCommand(ReplayCommandKind.TogglePause));

    /// <summary>Règle la vitesse sur <see cref="Speeds"/>[<paramref name="index"/>] par autant de pas de vitesse que nécessaire.</summary>
    public void SetSpeed(int index)
    {
        index = Math.Clamp(index, 0, Speeds.Length - 1);
        int current = Array.FindIndex(Speeds, speed => Math.Abs(speed - _status.TimeScale) < 1e-9);
        for (; current >= 0 && current < index; current++) _host.Commands.Replay(new HostReplayCommand(ReplayCommandKind.SpeedUp));
        for (; current > index; current--) _host.Commands.Replay(new HostReplayCommand(ReplayCommandKind.SpeedDown));
    }

    /// <summary>Remet le replay au pas 1 (même essai que la touche « Recommencer » : le spawn enregistré, source remise à zéro).</summary>
    public void Restart() => _host.Commands.Replay(new HostReplayCommand(ReplayCommandKind.Restart));

    private void Refresh()
    {
        if (_statusLabel is null) return;
        string status = _replayStatusText.Read(in _hud.ReplayStatus);
        if (_replayStatusText.Changed) _statusLabel.Text = status;
        // Avant la première trame publiée par l'hôte (la boucle physique n'a pas encore produit de pas), le verdict vient du fichier.
        string warning;
        bool warningChanged;
        if (_hasFrame)
        {
            warning = _replayWarningText.Read(in _hud.ReplayWarning);
            warningChanged = _replayWarningText.Changed || _warningFromVerdict;
            _warningFromVerdict = false;
        }
        else
        {
            warning = _playback.ReplayVerdictMessage;
            warningChanged = !_warningFromVerdict || !ReferenceEquals(warning, _warningShown);
            _warningFromVerdict = true;
            _warningShown = warning;
        }
        if (warningChanged) _warning.Text = warning;
        string help = _replayHelpText.Read(in _hud.ReplayHelp);
        if (_replayHelpText.Changed) _helpLabel.Text = help;
        bool ended = _hud.ReplayEnded != 0;
        _endLabel.Visible = ended;
        if (ended) _endLabel.Text = "Replay terminé\nRetour arrière ou R pour revoir";
    }
}
