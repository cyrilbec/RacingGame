using System.Diagnostics;
using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>
/// Simulateur : on démarre le moteur et on conduit, on l'entend et on le voit ; les réglages du véhicule s'enregistrent
/// dans son <c>vehicle.json</c>, lu par le jeu qui utilise la même synthèse.
/// </summary>
public sealed partial class SimulatorForm : Form, IMessageFilter
{
    private const int KeyDownMessage = 0x100, KeyUpMessage = 0x101, SideWidth = 340;

    private readonly Project _project;
    private readonly SimulatorAudio _sim = new();
    private readonly EngineView _view = new();
    private TableLayoutPanel _root = null!, _side = null!;
    private readonly TunablePanel _tunables = new();
    private readonly ComboBox _vehicle = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly Label _message = new() { AutoSize = true, MaximumSize = new Size(300, 0) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 20 };
    private readonly Gamepad _pad = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private AudioOut? _audio;
    private EnginePreset _preset = new() { Name = "", Spec = new() };
    private string _id = "";
    private DrivetrainData _data = null!;
    private (int Cylinders, CylinderLayout Layout, double Angle, Crank Crank) _shape;
    private double _last;

    public SimulatorForm(Project project)
    {
        _project = project;
        _view.Data.Input = _sim.Input;
        Text = "Simulateur moteur — RacingGame";
        AutoScaleMode = AutoScaleMode.Dpi;
        // Assez large pour les instruments et le panneau, sans dépasser l'écran.
        Size screen = Screen.PrimaryScreen?.WorkingArea.Size ?? new Size(1400, 860);
        ClientSize = new Size(Math.Min(1780, screen.Width - 40), Math.Min(920, screen.Height - 60));
        MinimumSize = new Size(1100, 680);

        Controls.Add(BuildLayout());

        _vehicle.Items.AddRange([.. PipeReference.List(project), .. project.Vehicles()]);
        _vehicle.SelectedIndexChanged += (_, _) => { LoadVehicle((string)_vehicle.SelectedItem!); _view.Focus(); };
        if (_vehicle.Items.Count > 0) _vehicle.SelectedIndex = 0;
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
        _side = new() { Dock = DockStyle.Fill, ColumnCount = 1 };
        _side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _side.Controls.Add(_vehicle);
        FlowLayoutPanel buttons = new() { AutoSize = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([
            Button("Enregistrer dans le jeu", SavePreset), Button("Revenir au fichier", () => LoadVehicle(_id)),
            Button("Atelier (calage, export)…", OpenWorkshop), Button("Ouvrir les enregistrements", OpenCaptures)
        ]);
        _side.Controls.Add(buttons);
        _side.Controls.Add(_message);
        _side.Controls.Add(_tunables);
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
        try { _audio = new AudioOut(_sim.Render, 2); }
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
            if (PipeReference.Is(id)) { LoadPipe(id); return; }
            EnginePreset preset = _project.Preset(id);
            DrivetrainData data = DrivetrainData.Load(_project.Vehicle(id) ?? [], preset);
            (_id, _pipe, _preset, _data) = (id, null, preset, data);
            _shape = (0, CylinderLayout.Vee, 90, Crank.Even);
            _sim.Load(preset, data);
            _sim.Road.Bumps = .2;
            BuildPanel();
            _message.Text = $"{preset} : {preset.Spec.BankOfCylinder.Length} cylindres. Appuyez sur Entrée pour démarrer.";
        }
        catch (Exception e) { _message.Text = e.Message; }
    }

    /// <summary>Change l'architecture sans arrêter la voiture ; le premier choix reprend celle du fichier.</summary>
    private void Reshape()
    {
        try
        {
            EngineSynthSpec spec;
            if (_shape.Cylinders == 0)
            {
                EngineSynthSpec file = _project.Preset(_id).Spec;
                spec = Calibration.Copy(_preset.Spec);
                (spec.FiringOrder, spec.BankOfCylinder, spec.FiringIntervals) = (file.FiringOrder, file.BankOfCylinder, file.FiringIntervals);
                (spec.CylinderPattern, spec.HeaderPattern, spec.BankAngleDeg) = (file.CylinderPattern, file.HeaderPattern, file.BankAngleDeg);
            }
            else spec = Architecture.Apply(_preset.Spec, _shape.Cylinders, _shape.Layout, _shape.Angle, _shape.Crank);
            _preset = new EnginePreset { Name = _preset.Name, Spec = spec, Car = _preset.Car, IdleRpm = _preset.IdleRpm, RedlineRpm = _preset.RedlineRpm };
            _sim.Load(_preset, _data, keepCar: true);
            _view.SetEngine(spec, _data, _preset.Name);
            BeginInvoke(BuildPanel);
            _message.Text = _shape.Cylinders == 0 ? "Architecture du véhicule." : $"Essai : {spec.BankOfCylinder.Length} cylindres, allumage {string.Join("-", spec.FiringOrder)}. « Enregistrer » l'écrirait dans le véhicule.";
        }
        catch (Exception e) { _message.Text = e.Message; }
    }

    private void BuildPanel()
    {
        EnginePreset preset = _preset;
        DrivetrainData d = _data;
        _view.SetEngine(preset.Spec, d, preset.Name);
        _tunables.SuspendLayout();
        _tunables.Clear();
        _tunables.Title("Moteur et voiture");
        _tunables.Choice("Cylindres", ["ceux du véhicule", .. Architecture.Counts.Select(c => $"{c}")], Array.IndexOf(Architecture.Counts, _shape.Cylinders) + 1,
            v => { _shape.Cylinders = v == 0 ? 0 : Architecture.Counts[v - 1]; Reshape(); });
        if (_shape.Cylinders > 0)
        {
            _tunables.Choice("Disposition", ["en ligne", "en V", "à plat"], (int)_shape.Layout, v => { _shape.Layout = (CylinderLayout)v; Reshape(); });
            _tunables.Choice("Vilebrequin", ["allumages réguliers", "manetons partagés", "croisé"], (int)_shape.Crank, v => { _shape.Crank = (Crank)v; Reshape(); });
            double[] angles = [45, 60, 65, 72, 75, 90, 120];
            if (_shape.Layout == CylinderLayout.Vee)
                _tunables.Choice("Angle du V (effet avec manetons partagés)", angles.Select(a => $"{a:0}°").ToArray(), Array.IndexOf(angles, _shape.Angle), v => { _shape.Angle = angles[v]; Reshape(); });
        }
        _tunables.Slider("Régime maximal (tr/min)", 4000, 18000, () => d.RedlineRpm, v =>
        {
            _view.SetRedline(v);
            _sim.Change(x => x.SetRedline(v));
        });
        _tunables.Slider("Ralenti (tr/min)", 500, 5000, () => d.IdleRpm, v => _sim.Change(x => x.SetIdle(v)));
        double peak = d.PeakTorqueNm;
        _tunables.Slider("Couple maximal (Nm)", 50, 1500, () => peak * d.TorqueScale, v => _sim.Change(x => x.TorqueScale = v / peak));
        _tunables.Slider("Inertie du volant (kg·m²)", .03, .8, () => d.Inertia, v => _sim.Change(x => x.Inertia = v));
        _tunables.Choice("Limiteur", ["coupures sèches", "régime retenu"], _sim.Input.SoftLimiter ? 1 : 0, v => _sim.Input.SoftLimiter = v == 1);
        _tunables.Slider("Masse (kg)", 300, 3000, () => d.MassKg, v => _sim.Change(x => x.MassKg = v));
        _tunables.Slider("Rapport de pont", 1.5, 7, () => d.FinalDrive, v => _sim.Change(x => x.FinalDrive = v));
        _tunables.Title("Embrayage simulé (simulateur seulement)");
        _tunables.Slider("Couple transmissible (× le couple maximal)", .5, 4, () => d.ClutchFactor, v => _sim.Change(x => x.ClutchFactor = v));
        _tunables.Slider("Ouverture à la montée de rapport (s)", .01, .3, () => d.ShiftCutSeconds, v => _sim.Change(x => x.ShiftCutSeconds = v));
        _tunables.Slider("Reprise après le passage (s)", .02, .6, () => d.ShiftEngageSeconds, v => _sim.Change(x => x.ShiftEngageSeconds = v));
        _tunables.Slider("Retour de la pédale (s)", .02, 1, () => d.PedalSeconds, v => _sim.Change(x => x.PedalSeconds = v));
        _tunables.Build(preset.Spec, preset.Car, _sim.Reconfigure);
        _tunables.Title("Micro et décor (simulateur seulement)");
        Listening l = _sim.Listening;
        _tunables.Slider("Tour de la voiture : derrière (0°), devant (180°)", -180, 180, () => l.Angle, v => l.Angle = v);
        _tunables.Slider("Distance du micro (m)", 3, 80, () => l.Radius, v => l.Radius = v);
        _tunables.Slider("Mur à gauche (m, 0 : aucun)", 0, 25, () => l.LeftWall, v => l.LeftWall = v);
        _tunables.Slider("Mur à droite (m, 0 : aucun)", 0, 25, () => l.RightWall, v => l.RightWall = v);
        _tunables.Slider("Température du moteur (froid 0, chaud 1)", 0, 1, () => _sim.Warmth, v => _sim.Warmth = v);
        _tunables.Slider("Saturation du micro", 0, 1, () => l.Clip, v => l.Clip = v);
        _tunables.Slider("Volume", 0, 1, () => l.Volume, v => l.Volume = v);
        _tunables.Slider("Pièce", 0, 1, () => l.Room, v => l.Room = v);
        RoadPanel();
        _tunables.ResumeLayout();
    }

    private void SavePreset()
    {
        if (_pipe is not null)
        {
            _message.Text = "Voiture de référence : rien à écrire dans le jeu. « Revenir au fichier » rend les réglages du site.";
            _view.Focus();
            return;
        }
        try
        {
            _project.SaveEngine(_id, _preset.Spec);
            _project.SaveCar(_id, _preset.Car);
            _message.Text = $"Enregistré dans content/vehicles/{_id}/vehicle.json : le jeu l'utilisera au prochain lancement.";
        }
        catch (Exception e) { _message.Text = e.Message; }
        _view.Focus();
    }

    private void OpenWorkshop()
    {
        MainForm workshop = new(_project);
        workshop.Show();
    }

    private string Captures => Path.Combine(_project.Output(_id), "captures");

    private void OpenCaptures()
    {
        Directory.CreateDirectory(Captures);
        Process.Start(new ProcessStartInfo(Captures) { UseShellExecute = true });
    }

    private async void ToggleRecording()
    {
        if (!_sim.Recording) { _sim.StartRecording(); _message.Text = "Enregistrement… (R pour arrêter)"; return; }
        try
        {
            float[] samples = await _sim.StopRecording();
            string path = Path.Combine(Captures, $"sim_{DateTime.Now:yyyyMMdd_HHmmss}.wav");
            Wav.Write(path, samples, 2);
            _message.Text = $"Enregistré : {path} ({samples.Length / 2.0 / LoopSet.Rate:0.0} s).";
        }
        catch (Exception e) { _message.Text = e.Message; }
    }

    private void Release()
    {
        DriverInput i = _sim.Input;
        i.Throttle = i.Brake = i.Clutch = i.Launch = false;
        _sim.Road.KerbHeld = _sim.Road.SkidHeld = _sim.Road.LockHeld = _sim.Road.ScrapeHeld = false;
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
        if (PipeKey(key, press) || RoadKey(key, down, press)) return true;
        switch (key)
        {
            case Keys.Z or Keys.W or Keys.Up: i.Throttle = down; break;
            case Keys.S or Keys.Down: i.Brake = down; break;
            case Keys.Space: i.Clutch = down; break;
            case Keys.L: i.Launch = down; break;
            case Keys.E or Keys.Right: if (press) _sim.Shift(1); break;
            case Keys.A or Keys.Q or Keys.Left: if (press) _sim.Shift(-1); break;
            case Keys.Tab: if (press) TogglePanel(); break;
            case Keys.F1: if (press) _view.ShowKeys = !_view.ShowKeys; break;
            case Keys.Enter: if (press) _sim.ToggleEngine(); break;
            case Keys.B: if (press) _sim.Pop(); break;
            case Keys.C: if (press) _sim.Listening.View = (View)(((int)_sim.Listening.View + 1) % 4); break;
            case Keys.T: if (press) _sim.Listening.Tunnel = !_sim.Listening.Tunnel; break;
            case Keys.R: if (press) ToggleRecording(); break;
            case Keys.G: if (press) i.AutoGearbox = !i.AutoGearbox; break;
            case Keys.H: if (press) i.AutoClutch = !i.AutoClutch; break;
            case Keys.K: if (press) i.RealClutch = !i.RealClutch; break;
            case Keys.P: if (press) i.TractionControl = !i.TractionControl; break;
            case Keys.M: if (press) i.SoftLimiter = !i.SoftLimiter; break;
            default: return false;
        }
        return true;
    }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        if (ActiveForm == this) _pad.Poll(_sim.Input, _sim);
        Refresh(Math.Min(.1, now - _last));
        _last = now;
    }

    private void Refresh(double seconds)
    {
        SimulatorState state = _sim.State;
        DriverInput i = _sim.Input;
        _sim.Tap.Read(_view.Data.Sound);
        if (_pipe is not null)
        {
            PipeLamps(_pipe, in state);
            _view.Advance(state, seconds);
            return;
        }
        string view = _sim.Listening.View switch { View.Cockpit => "habitacle", View.Around => $"autour de la voiture, à {state.Distance:0} m", View.Oval => $"anneau, à {state.Distance:0} m", _ => $"passage devant le micro, à {state.Distance:0} m" };
        _view.Data.Lamps =
        [
            ("Entrée", "moteur", state.Running), ("", "coupure", state.Cut && state.Running), ("L", "départ", i.Launch || i.PadLaunch),
            ("H", "emb. auto", i.AutoClutch), ("K", "emb. simulé", i.RealClutch), ("G", "boîte auto", i.AutoGearbox), ("P", "antipatinage", i.TractionControl),
            ("", "patinage retenu", state.Traction), ("M", "limiteur doux", i.SoftLimiter), ("", "clapet ouvert", state.Valve > .5),
            ("T", "tunnel", _sim.Listening.Tunnel), ("R", "enregistrement", _sim.Recording), ("", "manette", _pad.Connected)
        ];
        _view.Data.Status = $"vue d'écoute (C) : {view}" + AudioStatus();
        _view.Advance(state, seconds);
    }

    private string AudioStatus() => _audio is null ? "  ·  sans sortie audio" : $"  ·  latence {_audio.LatencyMilliseconds} ms  ·  coupures audio {_audio.Underruns}";
}
