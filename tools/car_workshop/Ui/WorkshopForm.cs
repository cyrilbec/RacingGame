using EngineSound.Sim;

namespace CarWorkshop.Ui;

/// <summary>Fenêtre de l'atelier ; à garder ouverte à côté du jeu.</summary>
public sealed class WorkshopForm : Form
{
    private const int KnobWidth = 380, GraphHeight = 260;
    private readonly Session _session;
    private readonly KnobPanel _knobs;
    private readonly CommandPanel _commands;
    private readonly GraphPanel _graphs;
    private readonly BenchPanel _bench;
    private readonly Panel _left = new() { AutoScroll = true, BackColor = Theme.Back }, _right = new() { AutoScroll = true, BackColor = Theme.Back };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 40 }, _measure = new() { Interval = 350 };
    private (VehicleFile Car, string A, string B)? _measured;
    private bool _measuring;

    public WorkshopForm(Session session)
    {
        _session = session;
        Shortcuts shortcuts = new(session);
        (_knobs, _commands, _graphs, _bench) = (new(session), new(session, shortcuts, Ask), new(session), new(session));
        Text = "Atelier voiture";
        BackColor = Theme.Back;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1280 * DeviceDpi / 96, 860 * DeviceDpi / 96);
        _left.Controls.Add(_knobs);
        _right.Controls.AddRange([_commands, _graphs, _bench]);
        Controls.AddRange([_left, _right]);
        session.Changed += Follow;
        session.Pressed += key =>
        {
            shortcuts.Press(key);
            _commands.Fit();
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode is < Keys.F1 or > Keys.F12) return;
            shortcuts.Press($"{Shortcuts.Keyboard}{e.KeyCode}");
            _commands.Fit();
            e.Handled = true;
        };
        _timer.Tick += (_, _) => { if (_session.Update()) _graphs.Invalidate(); };
        _measure.Tick += (_, _) => Measure();
        Resize += (_, _) => Arrange();
        Shown += (_, _) =>
        {
            Follow();
            _timer.Start();
        };
    }

    private void Follow()
    {
        _knobs.Follow();
        Arrange();
        _measure.Stop();
        _measure.Start();
    }

    private void Arrange()
    {
        float scale = DeviceDpi / 96f;
        int left = (int)(KnobWidth * scale), bar = SystemInformation.VerticalScrollBarWidth;
        _left.SetBounds(0, 0, left, ClientSize.Height);
        _right.SetBounds(left, 0, ClientSize.Width - left, ClientSize.Height);
        _knobs.Width = left - bar;
        _knobs.Fit();
        int width = _right.Width - bar, top = _right.AutoScrollPosition.Y;
        _commands.SetBounds(0, top, width, _commands.Height);
        _commands.Fit();
        _graphs.SetBounds(0, _commands.Bottom, width, (int)(GraphHeight * scale));
        _bench.SetBounds(0, _graphs.Bottom, width, _bench.Height);
        _bench.Fit();
    }

    /// <summary>Mesure A et B hors du thread de la fenêtre, une fois les curseurs au repos. Pas pendant la conduite : le banc prendrait le processeur au jeu.</summary>
    private async void Measure()
    {
        _measure.Stop();
        var wanted = (_session.Car, _session.Car.Preview(_session.A) + Knob.Mix(_session.A), _session.Car.Preview(_session.B) + Knob.Mix(_session.B));
        if (_measuring || _measured == wanted) return;
        (_measuring, _bench.Busy) = (true, true);
        _bench.Fit();
        try
        {
            Built a = _session.Car.Build(_session.A, _session.Player), b = _session.Car.Build(_session.B, _session.Player);
            int threads = _session.Hello is null ? Environment.ProcessorCount - 2 : 2;
            (_bench.A, _bench.B) = await Task.Run(() => (Bench.Run(a, _session.Player, null, threads), Bench.Run(b, _session.Player, null, threads)));
            (_graphs.A, _graphs.B, _measured) = (_bench.A, _bench.B, wanted);
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or AggregateException) { _measured = wanted; }
        (_measuring, _bench.Busy) = (false, false);
        Arrange();
        _graphs.Invalidate();
        // Un réglage a pu bouger entre-temps.
        _measure.Start();
    }

    private string Ask()
    {
        using Form box = new() { Text = "Note", ClientSize = new Size(460, 84), FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false };
        TextBox text = new() { Bounds = new Rectangle(10, 12, 440, 26), PlaceholderText = "Ce que tu as senti, et où" };
        Button keep = new() { Text = "Garder", DialogResult = DialogResult.OK, Bounds = new Rectangle(350, 46, 100, 28) };
        box.Controls.AddRange([text, keep]);
        box.AcceptButton = keep;
        return box.ShowDialog(this) == DialogResult.OK ? text.Text.Trim() : "";
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _measure.Stop();
        _session.Dispose();
        base.OnFormClosed(e);
    }

    /// <summary>Image de la fenêtre une fois les mesures affichées (contrôle visuel sans souris).</summary>
    public async void CaptureWhenReady(string path)
    {
        while (_measured is null) await Task.Delay(100);
        using Bitmap image = new(ClientSize.Width, ClientSize.Height);
        DrawToBitmap(image, new Rectangle(Point.Empty, ClientSize));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        image.Save(path);
        Close();
    }
}
