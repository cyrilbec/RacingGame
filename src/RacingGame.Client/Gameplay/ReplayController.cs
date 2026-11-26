using System.Globalization;
using Godot;
using RacingGame.Client.Controls;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Client.Gameplay;

/// <summary>
/// Pilote du mode rejeu : pause et reprise, vitesse de lecture, redémarrage, détection de la fin et bandeau d'état. La
/// simulation reste celle du jeu : seule la boucle temps réel est ralentie ou accélérée (<see cref="RealtimePhysicsLoop.TimeScale"/>),
/// jamais le pas du solveur, donc le résultat ne dépend ni de la vitesse ni de la cadence d'affichage.
/// Touches : Espace pause/reprise, Page haut / Page bas vitesse, Retour arrière (ou la touche « Recommencer » du profil) début.
/// </summary>
internal partial class ReplayController : CanvasLayer
{
    /// <summary>Vitesses de lecture proposées, dans l'ordre des touches Page bas (plus lent) et Page haut (plus rapide).</summary>
    public static readonly double[] Speeds = [.25, .5, 1, 2, 4];
    private const int NormalSpeed = 2;

    private readonly RealtimePhysicsLoop _loop;
    private readonly ReplayPlayback _playback;
    private readonly Action _queueReset;
    private readonly Func<bool> _isEditing;
    private readonly Action<string> _notice;
    private int _speedIndex = NormalSpeed;
    private bool _userPaused;
    private bool _ended;
    private bool _firstStepHandled;
    private bool _awaitingStart;
    private long _attempt;
    private PublishedStep _latest;
    private bool _hasLatest;
    private Label _status = null!;
    private Label _warning = null!;
    private Label _endLabel = null!;

    public ReplayController(RealtimePhysicsLoop loop, ReplayPlayback playback, Action queueReset, Func<bool> isEditing,
        Action<string> notice)
    {
        _loop = loop;
        _playback = playback;
        _queueReset = queueReset;
        _isEditing = isEditing;
        _notice = notice;
        _attempt = loop.RequestedAttempt;
        Layer = 5;
        Name = "ReplayController";
    }

    /// <summary>Vitesse de lecture courante (1 = temps réel).</summary>
    public double TimeScale => _loop.TimeScale;
    /// <summary>Vrai si l'utilisateur a mis en pause ou si le replay est terminé.</summary>
    public bool IsPaused => _userPaused || _ended;
    public bool UserPaused => _userPaused;
    public bool HasEnded => _ended;
    public int StepCount => _playback.File.StepCount;
    public string Verdict => _playback.Verdict.Kind.ToString();
    public string VerdictMessage => _playback.Verdict.Message;
    public string VehicleId => _playback.File.Header.VehicleId;
    public string StageId => _playback.File.Header.StageId;
    /// <summary>Dernier pas simulé de l'essai courant (0 avant le premier).</summary>
    public long LatestTick => _hasLatest ? _latest.Tick : 0;
    public double SimulationSeconds => _hasLatest ? _latest.SimulationTimeSeconds : 0d;
    /// <summary>Progression sur l'axe du circuit, de 0 à 1, d'après le chrono de la spéciale.</summary>
    public float StageProgress => _hasLatest ? _latest.Stage.Progress : 0f;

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
        _status = AddLabel(rows, "Status", 18, new Color(.78f, .93f, .72f));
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
    /// Appelé à chaque image avec la dernière publication de la simulation (ou rien) : suit l'essai, détecte la fin du
    /// replay, applique la pause voulue et rafraîchit le bandeau.
    /// </summary>
    public void Present(PublishedStep? newest, long requestedAttempt, bool inputHudVisible, MinimalHud hud)
    {
        if (requestedAttempt != _attempt)
        {
            // Un redémarrage (touche du profil ou Retour arrière) : on repart du pas 1, en lecture.
            _attempt = requestedAttempt;
            _ended = false;
            _userPaused = false;
            _hasLatest = false;
            _awaitingStart = false;
            _firstStepHandled = true;
        }
        if (newest is { } step)
        {
            _latest = step;
            _hasLatest = true;
            if (!_firstStepHandled)
            {
                // Premier pas publié : un replay à avertissement attend l'accord de l'utilisateur avant de rouler.
                _firstStepHandled = true;
                if (_playback.Verdict.Kind == ReplayVerdictKind.Avertissement) _userPaused = _awaitingStart = true;
            }
            if (!_ended && step.Tick >= StepCount)
            {
                _ended = true;
                _notice("Replay terminé");
            }
        }

        bool wanted = IsPaused;
        // Pendant l'écran des commandes, c'est lui qui suspend et reprend la boucle ; la pause voulue est réappliquée ensuite.
        if (!_isEditing() && _loop.IsPaused != wanted) _loop.SetPaused(wanted);

        if (_hasLatest && _latest.Tick >= 1 && _latest.Tick <= StepCount)
        {
            DriverInputs command = _playback.File.Commands[(int)(_latest.Tick - 1)];
            hud.PresentInputs(0f, command.Throttle, command.Brake, command.Clutch, command.Handbrake, inputHudVisible);
        }
        Refresh();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_isEditing() || @event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.PhysicalKeycode)
        {
            case Key.Space: TogglePause(); break;
            case Key.Pageup: SetSpeed(_speedIndex + 1); break;
            case Key.Pagedown: SetSpeed(_speedIndex - 1); break;
            case Key.Backspace: Restart(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    public void TogglePause()
    {
        if (_ended) { Restart(); return; }
        _userPaused = !_userPaused;
        _awaitingStart = false;
        _notice(_userPaused ? "Pause" : "Lecture");
    }

    public void SetSpeed(int index)
    {
        index = Math.Clamp(index, 0, Speeds.Length - 1);
        _speedIndex = index;
        _loop.TimeScale = Speeds[index];
        _notice(string.Create(CultureInfo.InvariantCulture, $"Vitesse ×{Speeds[index]:0.##}"));
    }

    /// <summary>Remet le replay au pas 1 (même essai que la touche « Recommencer » : le spawn enregistré, source remise à zéro).</summary>
    public void Restart() => _queueReset();

    private void Refresh()
    {
        if (_status is null) return;
        string state = _ended ? "TERMINÉ" : _userPaused ? "PAUSE" : "LECTURE";
        _status.Text = string.Create(CultureInfo.InvariantCulture,
            $"REJEU · {state} · ×{_loop.TimeScale:0.##} · {Clock(SimulationSeconds)} / {Clock(_playback.File.DurationSeconds)}");
        string warning = _playback.Verdict.Message;
        if (_awaitingStart)
            warning += " Appuyez sur Espace pour lancer la lecture.";
        _warning.Text = warning;
        _endLabel.Visible = _ended;
        if (_ended) _endLabel.Text = "Replay terminé\nRetour arrière ou R pour revoir";
    }

    private static string Clock(double seconds) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)(seconds / 60)}:{seconds % 60:00.0}");
}
