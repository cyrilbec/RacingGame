using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Curseurs des réglages du moteur, groupés ; des réglages d'écoute peuvent s'y ajouter.</summary>
public sealed class TunablePanel : FlowLayoutPanel
{
    private const int Steps = 500;
    private static readonly HashSet<string> Closed = ["Combustion", "Admission et mécanique", "Détonations", "Suralimentation", "Vie du moteur", "Habitacle", "Niveau", "Boîte", "Pneus", "Air", "Caisse", "Place des sources"];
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

    public void Build(EngineSynthSpec spec, CarSynthSpec car, Action changed)
    {
        SuspendLayout();
        string group = "";
        foreach (Tunable t in Tunable.All)
        {
            if (t.Group != group) Title(group = t.Group);
            if (t.Choices.Length > 0) Choice(t.Label, t.Choices, (int)t.Get(spec), v => { t.Set(spec, v); changed(); });
            else Slider(t.Label, t.Min, t.Max, () => t.Get(spec), v => { t.Set(spec, v); changed(); });
        }
        foreach (CarSynthField f in CarSynthSpec.Fields)
        {
            if (f.Group != group) Title(group = f.Group);
            Slider(f.Label, f.Min, f.Max, () => f.Get(car), v => f.Set(car, v));
        }
        ResumeLayout();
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
