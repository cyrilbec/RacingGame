using System.Diagnostics;
using RacingGame.Audio;

namespace EngineSound;

public sealed class MainForm : Form
{
    private readonly Project _project;
    private readonly Player _player = new();
    private AudioOut? _audio;
    private EnginePreset _preset = new() { Name = "", Spec = new() };
    private string _id = "";
    private bool _loading, _stale = true, _busy;
    private double _demoTime = -1;
    private EngineSynthSpec? _beforeFit;

    private readonly ComboBox _vehicle = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly ComboBox _source = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly Button _play = new() { Text = "▶ Écouter", AutoSize = true };
    private readonly CheckBox _interior = new() { Text = "Vue habitacle", AutoSize = true, Margin = new Padding(12, 8, 0, 0) };
    private readonly TrackBar _rpm = new() { Maximum = 1000, TickFrequency = 100, Dock = DockStyle.Fill };
    private readonly TrackBar _load = new() { Maximum = 100, TickFrequency = 10, Dock = DockStyle.Fill };
    private readonly Label _rpmLabel = new() { AutoSize = true }, _loadLabel = new() { AutoSize = true };
    private readonly SpectrumView _spectrum = new() { Dock = DockStyle.Fill };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly Sim.TunablePanel _tunables = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };

    public MainForm(Project project)
    {
        _project = project;
        Text = "Atelier son moteur — RacingGame";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1280, 800);
        MinimumSize = new Size(1000, 640);
        BuildLayout();

        _source.Items.AddRange(["Synthèse directe", "Boucles de la bank (aperçu FMOD)", "Enregistrement de référence"]);
        _source.SelectedIndex = 0;
        _source.SelectedIndexChanged += async (_, _) =>
        {
            _player.Source = (Source)_source.SelectedIndex;
            if (_player.Source == Source.Loops && (_stale || !_player.HasLoops)) await Generate(export: false);
        };
        _vehicle.Items.AddRange(project.Vehicles().ToArray<object>());
        _vehicle.SelectedIndexChanged += (_, _) => LoadVehicle((string)_vehicle.SelectedItem!);
        _play.Click += (_, _) => Toggle();
        _interior.CheckedChanged += (_, _) => _player.Interior = _interior.Checked;
        _rpm.ValueChanged += (_, _) => ApplyControls();
        _load.ValueChanged += (_, _) => ApplyControls();
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        if (_vehicle.Items.Count > 0) _vehicle.SelectedIndex = 0;
        FormClosed += (_, _) => { _timer.Stop(); _audio?.Dispose(); };
    }

    private void BuildLayout()
    {
        TableLayoutPanel root = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(8) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LogicalToDeviceUnits(350)));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(_tunables, 0, 0);

        TableLayoutPanel right = new() { Dock = DockStyle.Fill, ColumnCount = 1 };
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 35));

        right.Controls.Add(Row(Caption("Véhicule"), _vehicle, Caption("Source"), _source));
        right.Controls.Add(Row(_play, _interior, Button("Démo accélération", () => { _demoTime = 0; if (!_player.Running) Toggle(); }),
            Button("Retour de flamme", () => { if (_player.Source != Source.Synth && !_player.HasLoops) Log("Générez d'abord les boucles."); _player.Pop(); }),
            Button("Charger une référence…", LoadReference)));
        right.Controls.Add(Slider(_rpmLabel, _rpm));
        right.Controls.Add(Slider(_loadLabel, _load));
        right.Controls.Add(_spectrum);
        right.Controls.Add(Row(
            Button("Caler sur des WAV…", Calibrate),
            Button("Annuler le calage", UndoCalibration),
            Button("Enregistrer dans le jeu", SavePreset),
            Button("1. Exporter WAV + script", async () => await Generate(export: true)),
            Button("2. Construire la .bank…", async () => await Build()),
            Button("Ouvrir la sortie", () => Open(_project.Output(_id))),
            Button("Dossier enregistrements", () => Open(_project.Recordings(_id)))));
        right.Controls.Add(_log);
        root.Controls.Add(right, 1, 0);
        Controls.Add(root);
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        FlowLayoutPanel row = new() { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        row.Controls.AddRange(controls);
        return row;
    }

    private static Control Slider(Label label, TrackBar bar)
    {
        TableLayoutPanel panel = new() { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1 };
        panel.Controls.Add(label);
        panel.Controls.Add(bar);
        return panel;
    }

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 8, 3, 0) };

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
            _loading = true;
            _id = id;
            _preset = _project.Preset(id);
            _player.SetSynth(_preset);
            _player.SetLoops(null);
            _stale = true;
            _beforeFit = null;
            BuildTunables();
            _rpm.Value = 100;
            _load.Value = 0;
            _loading = false;
            ApplyControls();
            _source.SelectedIndex = 0;
            Log($"{_preset} — {_preset.Spec.BankOfCylinder.Length} cylindres.");
        }
        catch (Exception e) { _loading = false; Log(e.Message); }
    }

    private void BuildTunables() => _tunables.Build(_preset.Spec, _preset.Car, () =>
    {
        _player.Reconfigure();
        _stale = true;
    });

    private double SliderRpm => _preset.IdleRpm + (_preset.RedlineRpm - _preset.IdleRpm) * _rpm.Value / _rpm.Maximum;

    private void ApplyControls()
    {
        if (_loading) return;
        _rpmLabel.Text = $"Régime : {SliderRpm:0} tr/min";
        _loadLabel.Text = $"Accélérateur : {_load.Value} %";
        _player.TargetRpm = SliderRpm;
        _player.TargetLoad = _load.Value / 100.0;
    }

    private void Toggle()
    {
        try
        {
            _audio ??= new AudioOut(_player.Render);
            _player.Running = !_player.Running;
            _play.Text = _player.Running ? "■ Arrêter" : "▶ Écouter";
        }
        catch (Exception e) { Log(e.Message); }
    }

    private void Tick()
    {
        if (_demoTime >= 0) Demo();
        if (_player.Running) _spectrum.Show(_player.History());
    }

    /// <summary>Quatre rapports à fond, puis lever de pied et trois rétrogradages.</summary>
    private void Demo()
    {
        const double gear = 2.2, downshift = 1.1;
        _demoTime += _timer.Interval / 1000.0;
        double idle = _preset.IdleRpm, top = _preset.RedlineRpm, share, load;
        if (_demoTime < gear * 4)
        {
            int n = (int)(_demoTime / gear);
            double t = _demoTime / gear - n;
            double from = n == 0 ? 0.15 : 0.66;
            share = from + (1 - from) * Math.Pow(t, 0.75);
            load = n > 0 && t < 0.07 ? 0 : 1;
        }
        else
        {
            double d = _demoTime - gear * 4;
            double t = d / downshift % 1;
            share = 0.92 - 0.32 * t - Math.Floor(d / downshift) * 0.04;
            load = t < 0.12 && d > downshift ? 0.6 : 0;
            if (load > 0) share += 0.05;
            if (d >= downshift * 3) { _demoTime = -1; share = idle / top; }
        }
        _rpm.Value = (int)Math.Clamp((share * top - idle) / (top - idle) * _rpm.Maximum, 0, _rpm.Maximum);
        _load.Value = (int)(load * 100);
    }

    /// <summary>Contrôle en sortie muette : synthèse puis boucles, et capture de la fenêtre.</summary>
    public async Task SelfCapture(string png)
    {
        _player.Mute = true;
        Toggle();
        _rpm.Value = 600;
        _load.Value = 100;
        await Task.Delay(800);
        long synth = _player.Rendered;
        _source.SelectedIndex = (int)Source.Loops;
        while (_busy || !_player.HasLoops) await Task.Delay(100);
        await Task.Delay(800);
        Stopwatch cost = Stopwatch.StartNew();
        LoopSet.RenderLoop(_preset, _preset.RedlineRpm * 0.8, 1, 3);
        Log($"Coût du synthétiseur : {cost.Elapsed.TotalSeconds / (LoopSet.LoopSeconds + 1) * 100:0.0} % d'un cœur en temps réel.");
        Log($"Contrôle : synthèse {synth} échantillons, puis boucles {_player.Rendered - synth}, pic joué {_player.History().Max(Math.Abs):0.000}.");
        using Bitmap image = new(Width, Height);
        DrawToBitmap(image, new Rectangle(Point.Empty, Size));
        image.Save(png);
        File.WriteAllText(png + ".log", _log.Text);
    }

    private void Calibrate()
    {
        using OpenFileDialog files = new()
        {
            Filter = "WAV (*.wav)|*.wav", Multiselect = true, Title = "Enregistrements à régime stable"
        };
        if (files.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            List<Recording> recordings = files.FileNames.Select(f => Recording.Load(f, _preset)).ToList();
            using CalibrationDialog dialog = new(_preset, recordings);
            if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is not { } result) return;
            _beforeFit = Calibration.Copy(_preset.Spec);
            ApplySpec(result.Spec);
            _player.SetReference(recordings[0].Samples);
            _spectrum.SetReference(recordings[0].Samples);
            _rpm.Value = (int)Math.Clamp((recordings[0].Rpm - _preset.IdleRpm) / (_preset.RedlineRpm - _preset.IdleRpm) * _rpm.Maximum, 0, _rpm.Maximum);
            _load.Value = recordings[0].OnLoad ? 100 : 0;
            _interior.Checked = recordings[0].Interior;
            Log($"Calage appliqué (écart {result.Before:0.00} → {result.After:0.00}). Comparez avec la source « Enregistrement de référence », puis « Enregistrer dans le jeu ».");
        }
        catch (Exception e) { Log(e.Message); }
    }

    private void UndoCalibration()
    {
        if (_beforeFit is null) { Log("Aucun calage à annuler."); return; }
        ApplySpec(_beforeFit);
        _beforeFit = null;
        Log("Réglage précédent rétabli.");
    }

    private void ApplySpec(EngineSynthSpec spec)
    {
        foreach (Tunable t in Tunable.All) t.Set(_preset.Spec, t.Get(spec));
        BuildTunables();
        _player.SetSynth(_preset);
        _stale = true;
    }

    private void SavePreset()
    {
        try
        {
            _project.SaveEngine(_id, _preset.Spec);
            _project.SaveCar(_id, _preset.Car);
            Log($"Réglage enregistré dans content/vehicles/{_id}/vehicle.json (pris au prochain lancement du jeu).");
        }
        catch (Exception e) { Log(e.Message); }
    }

    private async Task Generate(bool export)
    {
        if (_busy) return;
        _busy = true;
        UseWaitCursor = true;
        string id = _id;
        EnginePreset preset = _preset;
        Progress<string> progress = new(Log);
        try
        {
            Log("Génération des boucles…");
            Stopwatch watch = Stopwatch.StartNew();
            LoopSet set = await Task.Run(() =>
            {
                LoopSet s = LoopSet.Render(preset, _project.Recordings(id));
                if (export) FmodExport.Export(_project, id, s, progress);
                return s;
            });
            if (id == _id)
            {
                _player.SetLoops(set);
                _stale = false;
            }
            Log($"{set.Loops.Count} boucles en {watch.Elapsed.TotalSeconds:0.0} s ({set.Loops.Count(l => l.Recorded)} issues d'enregistrements).");
        }
        catch (Exception e) { Log(e.Message); }
        finally { _busy = false; UseWaitCursor = false; }
    }

    private async Task Build()
    {
        if (_busy) return;
        if (FmodExport.FindCommandLine() is null)
        {
            Log("FMOD Studio introuvable. Installez FMOD Studio 2.04 (fmod.com), créez un projet vide, puis recommencez.");
            return;
        }
        using OpenFileDialog dialog = new() { Filter = "Projet FMOD Studio (*.fspro)|*.fspro", Title = "Projet FMOD Studio (fermé dans Studio)" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _busy = true;
        UseWaitCursor = true;
        try { await FmodExport.BuildAsync(_project, _id, dialog.FileName, new Progress<string>(Log)); }
        catch (Exception e) { Log(e.Message); }
        finally { _busy = false; UseWaitCursor = false; }
    }

    private void LoadReference()
    {
        using OpenFileDialog dialog = new() { Filter = "WAV (*.wav)|*.wav" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            float[] samples = Wav.Read(dialog.FileName);
            _player.SetReference(samples);
            _spectrum.SetReference(samples);
            _source.SelectedIndex = (int)Source.Reference;
            Log($"Référence : {Path.GetFileName(dialog.FileName)} ({samples.Length / (double)LoopSet.Rate:0.0} s).");
        }
        catch (Exception e) { Log(e.Message); }
    }

    private void Open(string folder)
    {
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private void Log(string line) => _log.AppendText(line + Environment.NewLine);
}
