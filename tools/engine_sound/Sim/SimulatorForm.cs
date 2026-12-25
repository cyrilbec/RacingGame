using System.Diagnostics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;

namespace EngineSound.Sim;

/// <summary>
/// Simulateur : on conduit la voiture du jeu, on l'entend et on voit son moteur ; les réglages de ses conduits s'enregistrent
/// dans son <c>vehicle.json</c>, lu par le jeu.
/// </summary>
public sealed partial class SimulatorForm : Form, IMessageFilter
{
    private const int KeyDownMessage = 0x100, KeyUpMessage = 0x101, SideWidth = 430;
    /// <summary>Repos d'un curseur avant que les voix soient remontées, en secondes.</summary>
    private const double TuneDelay = .15;

    private readonly Project _project;
    private readonly SimulatorAudio _sim = new();
    private readonly EngineView _view = new();
    private TableLayoutPanel _root = null!, _side = null!;
    private readonly SettingsPanel _settings = new();
    private readonly ComboBox _vehicle = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly Label _message = new() { AutoSize = true, MaximumSize = new Size(410, 0) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 20 };
    private readonly Gamepad _pad = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private AudioOut? _audio;
    private GameVehicle? _car;
    /// <summary>Compléments au moteur et leur mise en service ; hors service, le son est celui du jeu.</summary>
    private readonly PipeRealism _extra = PipeRealism.Suggested();
    private readonly EngineIrregularitySpecs _defects = new() { Burn = 1, Drift = 1, Transients = 1 };
    private bool _extraOn;
    private double _last;
    private double? _tuneAt;
    private readonly float[] _effect = new float[8192];
    private int _measured;

    public SimulatorForm(Project project)
    {
        _project = project;
        _view.Data.Input = _sim.Input;
        Text = "Simulateur moteur — RacingGame";
        AutoScaleMode = AutoScaleMode.Dpi;
        // Assez large pour les instruments et le panneau, sans dépasser l'écran.
        Size screen = Screen.PrimaryScreen?.WorkingArea.Size ?? new Size(1400, 860);
        ClientSize = new Size(Math.Min(1780, screen.Width - 40), Math.Min(920, screen.Height - 60));
        MinimumSize = new Size(1180, 680);

        Controls.Add(BuildLayout());

        _vehicle.Items.AddRange([.. project.Vehicles()]);
        _vehicle.SelectedIndexChanged += (_, _) => { LoadVehicle((string)_vehicle.SelectedItem!); _view.Focus(); };
        if (_vehicle.Items.Count > 0) _vehicle.SelectedIndex = Math.Max(0, _vehicle.Items.IndexOf("porsche_992_gt3_cup"));
        _settings.Changed += s => { if (s.Kind is SettingKind.Extra or SettingKind.Defect) _extraOn = true; if (s.Kind != SettingKind.Bench) Changed(); };
        _settings.Listened += Listen;
        _timer.Tick += (_, _) => Tick();
        Deactivate += (_, _) => Release();
        FormClosed += (_, _) => { _timer.Stop(); Application.RemoveMessageFilter(this); _audio?.Dispose(); };
    }

    /// <summary>La vue à gauche, le panneau de réglages à droite.</summary>
    private TableLayoutPanel BuildLayout()
    {
        _root = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LogicalToDeviceUnits(SideWidth)));
        _view.Margin = Padding.Empty;
        _side = new() { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Back };
        _side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _side.Controls.Add(_vehicle);
        FlowLayoutPanel buttons = new() { AutoSize = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([
            Button("Enregistrer dans le jeu", Save), Button("Revenir au fichier", () => { if (_car is not null) LoadVehicle(_car.Id); }),
            Button("Ouvrir les enregistrements", OpenCaptures)
        ]);
        _side.Controls.Add(buttons);
        _side.Controls.Add(_message);
        _side.Controls.Add(_settings);
        _root.Controls.Add(_view, 0, 0);
        _root.Controls.Add(_side, 1, 0);
        return _root;
    }

    /// <summary>Masque ou montre le panneau de réglages ; la vue prend toute la place.</summary>
    private void TogglePanel()
    {
        _side.Visible = !_side.Visible;
        _root.ColumnStyles[1].Width = _side.Visible ? LogicalToDeviceUnits(SideWidth) : 0;
        _view.Focus();
    }

    /// <summary>Ouvre la sortie audio et prend le clavier.</summary>
    public void Start()
    {
        Application.AddMessageFilter(this);
        try { _audio = new AudioOut(_sim.Render); }
        catch (Exception e) { _message.Text = e.Message; }
        _timer.Start();
    }

    private static Button Button(string text, Action action)
    {
        Button b = new() { Text = text, AutoSize = true };
        b.Click += (_, _) => action();
        return b;
    }

    private void LoadVehicle(string id)
    {
        try
        {
            GameVehicle car = GameVehicle.Load(_project, id, _extra, _defects);
            (_car, _tuneAt) = (car, null);
            _sim.Load(car);
            if (_extraOn) Tune();
            _view.SetVehicle(car);
            _settings.Load(car, SettingPages.Build(car, _sim, () => { _extraOn = true; Changed(); _settings.Redraw(); }));
            _message.Text = "Trait gris du curseur : valeur du fichier. • : page modifiée.";
        }
        catch (Exception e) { _message.Text = e.Message; }
    }

    /// <summary>Les voix sont remontées quand le curseur se repose.</summary>
    private void Changed() => _tuneAt = _clock.Elapsed.TotalSeconds + TuneDelay;

    private void Tune()
    {
        _tuneAt = null;
        if (_car is null) return;
        try
        {
            Tuned heard = _car.Tuned with { Extra = _extraOn ? _extra : new PipeRealism(), Defects = _extraOn ? _defects : new EngineIrregularitySpecs() };
            Tuned? without = null;
            if (_settings.Traced is { } traced)
            {
                without = heard.Copy();
                traced.Set(without, traced.Opposite(traced.Get(heard)));
                // Un bruit de la voiture ne se compare pas moteur seul.
                if (GameVehicle.Changes(heard, without).Car.Count > 0) _sim.Road.Enabled = true;
            }
            _sim.Tune(_car, heard, without, _settings.Alone);
        }
        catch (Exception e) { _message.Text = e.Message; }
    }

    /// <summary>Un réglage est repéré, ou ne l'est plus : ce qu'il touche doit être en service.</summary>
    private void Listen()
    {
        _view.Data.Traced = _settings.Traced is not null;
        _view.Data.Effect.Clear();
        _measured = 0;
        if (_settings.Traced is { Kind: SettingKind.Extra }) _extraOn = true;
        Tune();
    }

    /// <summary>Niveau et hauteur de ce que le réglage repéré fait entendre, plusieurs fois par seconde.</summary>
    private void Measure()
    {
        if (_settings.Traced is null) return;
        _sim.Effect.Read(_effect);
        _view.Data.Effect.Read(_effect);
        if (++_measured % 12 != 0) return;
        double whole = 0;
        foreach (float x in _view.Data.Sound) whole += (double)x * x;
        whole = Math.Sqrt(whole / _view.Data.Sound.Length) / Math.Max(.01, _sim.Volume);
        double db = 20 * Math.Log10((_view.Data.Effect.Rms + 1e-9) / Math.Max(1e-3, whole)), hz = _view.Data.Effect.MainHz();
        _settings.Report(_view.Data.Effect.Rms < 3e-4 ? "Rien à entendre en ce moment."
            : $"Surtout vers {(hz < 1000 ? $"{Math.Round(hz / 10) * 10:0} Hz" : $"{hz / 1000:0.0} kHz")}" + (_settings.Alone ? "." : db > -6 ? ", effet fort." : db > -20 ? ", effet net." : ", effet léger."));
    }

    private void Save()
    {
        if (_car is null) return;
        try
        {
            int count = _car.Save();
            _settings.Redraw();
            _message.Text = count == 0 ? "Rien à enregistrer : aucun réglage n'a changé."
                : $"{count} réglage(s) enregistré(s) dans content/vehicles/{_car.Id}/vehicle.json : le jeu les utilisera au prochain lancement.";
        }
        catch (Exception e) { _message.Text = e.Message; }
        _view.Focus();
    }

    private void OpenCaptures()
    {
        if (_car is null) return;
        string folder = _project.Captures(_car.Id);
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private async void ToggleRecording()
    {
        if (!_sim.Recording) { _sim.StartRecording(); _message.Text = "Enregistrement… (R pour arrêter)"; return; }
        try
        {
            float[] samples = await _sim.StopRecording();
            if (_car is null) return;
            string path = Path.Combine(_project.Captures(_car.Id), $"sim_{DateTime.Now:yyyyMMdd_HHmmss}.wav");
            Wav.Write(path, samples);
            _message.Text = $"Enregistré : {path} ({samples.Length / 2.0 / AudioOut.Rate:0.0} s).";
        }
        catch (Exception e) { _message.Text = e.Message; }
    }

    private void Release()
    {
        DriverInput i = _sim.Input;
        i.Throttle = i.Brake = i.Clutch = false;
        _sim.EndTrial();
        _pad.Release(i);
    }

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg is not (KeyDownMessage or KeyUpMessage) || ActiveForm != this || FocusedCombo() is { DroppedDown: true }) return false;
        bool down = m.Msg == KeyDownMessage, repeat = down && (m.LParam.ToInt64() & (1L << 30)) != 0;
        return Key((Keys)(int)m.WParam.ToInt64(), down, repeat);
    }

    private ComboBox? FocusedCombo()
    {
        Control? c = ActiveControl;
        while (c is ContainerControl { ActiveControl: { } inner }) c = inner;
        return c as ComboBox;
    }

    private bool Key(Keys key, bool down, bool repeat)
    {
        DriverInput i = _sim.Input;
        bool press = down && !repeat;
        if (RoadKey(key, down, press)) return true;
        switch (key)
        {
            case Keys.Z or Keys.W or Keys.Up: i.Throttle = down; break;
            case Keys.S or Keys.Down: i.Brake = down; break;
            case Keys.Space: i.Clutch = down; break;
            case Keys.E or Keys.Right: if (press) _sim.Shift(1); break;
            case Keys.A or Keys.Q or Keys.Left: if (press) _sim.Shift(-1); break;
            case Keys.Tab: if (press) TogglePanel(); break;
            case Keys.F1: if (press) _view.ShowKeys = !_view.ShowKeys; break;
            case Keys.Enter: if (press) _sim.Restart(); break;
            case Keys.B: if (press) _sim.Pop(); break;
            case Keys.C: if (press) _sim.Listening.Cycle(); break;
            case Keys.K: if (press) _sim.Listening.Headphones = !_sim.Listening.Headphones; break;
            case Keys.J: if (press) { _extraOn = !_extraOn; Tune(); } break;
            case Keys.R: if (press) ToggleRecording(); break;
            case Keys.Escape: if (press && _settings.Traced is not null) _settings.Trace(null); break;
            case Keys.G: if (press) i.AutoGearbox = !i.AutoGearbox; break;
            default: return false;
        }
        return true;
    }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        if (ActiveForm == this) _pad.Poll(_sim.Input, _sim);
        if (_tuneAt <= now) Tune();
        Refresh(Math.Min(.1, now - _last));
        _last = now;
    }

    private void Refresh(double seconds)
    {
        SimulatorState state = _sim.State;
        _sim.Tap.Read(_view.Data.Sound);
        Measure();
        _view.Data.Lamps =
        [
            ("Entrée", "moteur", state.Running), ("", "coupure", state.Cut && state.Running), ("G", "boîte auto", _sim.Input.AutoGearbox),
            ("", "patinage retenu", state.Traction), ("N", "voiture et chocs", _sim.Road.Enabled), ("K", "casque", _sim.Listening.Headphones), ("J", "compléments", _extraOn),
            ("R", "enregistrement", _sim.Recording), ("", "manette", _pad.Connected)
        ];
        string view = _sim.Listening.Inside ? "habitacle" : _sim.Listening.Trackside ? $"bord de piste, à {state.Distance:0} m" : $"extérieur, à {state.Distance:0} m";
        string audio = _audio is null ? "sans sortie audio" : $"latence {_audio.LatencyMilliseconds} ms  ·  coupures audio {_audio.Underruns}";
        _view.Data.Status = $"vue d'écoute (C) : {view}  ·  {audio}";
        _view.Advance(state, seconds);
    }
}
