namespace EngineSound;

/// <summary>Choix des conditions de chaque enregistrement, puis calage ; le résultat n'est appliqué que sur demande.</summary>
public sealed class CalibrationDialog : Form
{
    private readonly EnginePreset _preset;
    private readonly List<Recording> _recordings;
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = SystemColors.Window
    };
    private readonly ProgressBar _bar = new() { Dock = DockStyle.Fill };
    private readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(900, 0) };
    private readonly Button _run = new() { Text = "Caler", AutoSize = true };
    private readonly Button _apply = new() { Text = "Appliquer le résultat", AutoSize = true, Enabled = false };
    private CancellationTokenSource? _cancel;

    public FitResult? Result { get; private set; }

    public CalibrationDialog(EnginePreset preset, List<Recording> recordings)
    {
        _preset = preset;
        _recordings = recordings;
        Text = "Calage sur enregistrements";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(760, 380);
        StartPosition = FormStartPosition.CenterParent;

        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fichier", ReadOnly = true, FillWeight = 260 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Régime (tr/min)", FillWeight = 90 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "En charge", FillWeight = 60 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Habitacle", FillWeight = 60 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Remarque", ReadOnly = true, FillWeight = 200 });
        foreach (Recording r in recordings) _grid.Rows.Add(r.Name, r.Rpm, r.OnLoad, r.Interior, r.Note);

        TableLayoutPanel root = new() { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(new Label { AutoSize = true, Text = "Vérifiez le régime estimé, la charge et la vue : une valeur fausse fausse tout le calage." });
        root.Controls.Add(_grid);
        root.Controls.Add(_bar);
        root.Controls.Add(_status);
        FlowLayoutPanel buttons = new() { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        Button close = new() { Text = "Fermer", AutoSize = true, DialogResult = DialogResult.Cancel };
        buttons.Controls.AddRange([close, _apply, _run]);
        root.Controls.Add(buttons);
        Controls.Add(root);
        CancelButton = close;

        _run.Click += async (_, _) => await Run();
        _apply.Click += (_, _) => { DialogResult = DialogResult.OK; };
        FormClosing += (_, _) => _cancel?.Cancel();
    }

    private async Task Run()
    {
        if (_cancel is not null) { _cancel.Cancel(); return; }
        _grid.EndEdit();
        for (int i = 0; i < _recordings.Count; i++)
        {
            DataGridViewCellCollection cells = _grid.Rows[i].Cells;
            if (!double.TryParse(Convert.ToString(cells[1].Value), out double rpm) || rpm < 300 || rpm > 25000)
            {
                _status.Text = $"Régime invalide : {_recordings[i].Name}.";
                return;
            }
            (_recordings[i].Rpm, _recordings[i].OnLoad, _recordings[i].Interior) = (rpm, (bool)cells[2].Value!, (bool)cells[3].Value!);
        }
        _cancel = new CancellationTokenSource();
        _run.Text = "Arrêter";
        _apply.Enabled = false;
        _grid.ReadOnly = true;
        CancellationToken token = _cancel.Token;
        Progress<FitProgress> progress = new(p =>
        {
            if (IsDisposed || _cancel is null) return;
            _bar.Maximum = p.Steps;
            _bar.Value = p.Step;
            _status.Text = $"Étape {p.Step}/{p.Steps}, écart {p.Best:0.00}";
        });
        try
        {
            FitResult result = await Task.Run(() => Calibration.Fit(_preset, _recordings, progress: progress, cancel: token), token);
            Result = result;
            _apply.Enabled = true;
            _status.Text = $"Terminé : écart {result.Before:0.00} → {result.After:0.00} (plus bas = plus proche). L'oreille reste juge.";
        }
        catch (OperationCanceledException) { if (!IsDisposed) _status.Text = "Calage arrêté."; }
        catch (Exception e) { if (!IsDisposed) _status.Text = e.Message; }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
            if (!IsDisposed)
            {
                _run.Text = "Caler";
                _grid.ReadOnly = false;
                _bar.Value = 0;
            }
        }
    }
}
