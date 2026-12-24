namespace EngineSound.Sim;

/// <summary>Curseurs, choix et boutons groupés sous des titres repliables.</summary>
public sealed class TunablePanel : FlowLayoutPanel
{
    private const int Steps = 500;
    /// <summary>Groupes repliés par l'utilisateur.</summary>
    private static readonly HashSet<string> Closed = [];
    private List<Control> _current = [];
    private bool _open = true;

    public TunablePanel()
    {
        Dock = DockStyle.Fill;
        AutoScroll = true;
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
    }

    public void Clear()
    {
        foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
        _current = [];
        _open = true;
    }

    /// <summary>Titre d'un groupe, qui se replie d'un clic ; l'état est gardé d'un véhicule à l'autre.</summary>
    public void Title(string text)
    {
        List<Control> members = _current = [];
        bool open = _open = !Closed.Contains(text);
        Label title = new() { Text = (open ? "▾ " : "▸ ") + text, AutoSize = true, Cursor = Cursors.Hand, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 10, 3, 2) };
        title.Click += (_, _) =>
        {
            open = !open;
            if (open) Closed.Remove(text); else Closed.Add(text);
            title.Text = (open ? "▾ " : "▸ ") + text;
            SuspendLayout();
            foreach (Control c in members) c.Visible = open;
            ResumeLayout();
        };
        Controls.Add(title);
    }

    private void Member(Control c)
    {
        c.Visible = _open;
        _current.Add(c);
        Controls.Add(c);
    }

    public void Choice(string name, string[] choices, int selected, Action<int> set)
    {
        Member(new Label { Text = name, AutoSize = true });
        ComboBox box = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = LogicalToDeviceUnits(280) };
        box.Items.AddRange(choices.ToArray<object>());
        box.SelectedIndex = Math.Clamp(selected, 0, choices.Length - 1);
        box.SelectedIndexChanged += (_, _) => set(box.SelectedIndex);
        Member(box);
    }

    public void Buttons((string Name, Action Press)[] buttons)
    {
        FlowLayoutPanel row = new() { AutoSize = true, MaximumSize = new Size(LogicalToDeviceUnits(300), 0) };
        foreach (var (name, press) in buttons)
        {
            Button b = new() { Text = name, AutoSize = true };
            b.Click += (_, _) => press();
            row.Controls.Add(b);
        }
        Member(row);
    }

    public void Slider(string name, double min, double max, Func<double> get, Action<double> set)
    {
        double value = get();
        Label label = new() { Text = $"{name} : {value:0.###}", AutoSize = true };
        TrackBar bar = new() { Maximum = Steps, TickStyle = TickStyle.None, AutoSize = false, Width = LogicalToDeviceUnits(290), Height = LogicalToDeviceUnits(28) };
        bar.Value = (int)Math.Round(Math.Clamp((value - min) / (max - min), 0, 1) * Steps);
        bar.ValueChanged += (_, _) =>
        {
            double v = Math.Round(min + (max - min) * bar.Value / Steps, 3);
            set(v);
            label.Text = $"{name} : {v:0.###}";
        };
        Member(label);
        Member(bar);
    }
}
