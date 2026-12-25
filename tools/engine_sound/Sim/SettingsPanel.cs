namespace EngineSound.Sim;

/// <summary>Panneau de réglages : le repérage à l'oreille, les pages par source de bruit, puis une fiche par réglage.</summary>
public sealed class SettingsPanel : TableLayoutPanel
{
    private readonly Header _header;
    private readonly FlowLayoutPanel _cards = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Back, Margin = Padding.Empty };
    private GameVehicle? _car;
    private SettingPage[] _pages = [];
    private int _page;

    public SettingsPanel()
    {
        _header = new Header(this) { Dock = DockStyle.Top };
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        BackColor = Theme.Back;
        ColumnCount = 1;
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(_header);
        Controls.Add(_cards);
        _cards.ClientSizeChanged += (_, _) => Arrange();
    }

    /// <summary>Un réglage a changé.</summary>
    public event Action<Setting>? Changed;
    /// <summary>Le réglage repéré ou la façon de l'entendre a changé.</summary>
    public event Action? Listened;

    /// <summary>Réglage que l'on repère à l'oreille ; nul : aucun.</summary>
    public Setting? Traced { get; private set; }
    /// <summary>Vrai : la différence seule. Faux : avec et sans, en alternance.</summary>
    public bool Alone { get; private set; }
    /// <summary>Ce que le repérage mesure en ce moment.</summary>
    public string Finding { get; private set; } = "";
    public IReadOnlyList<SettingPage> Pages => _pages;

    public void Load(GameVehicle car, SettingPage[] pages)
    {
        (_car, _pages, Traced) = (car, pages, null);
        Open(Math.Min(_page, pages.Length - 1));
    }

    public void Open(int page)
    {
        _page = page;
        _cards.SuspendLayout();
        foreach (Control c in _cards.Controls.Cast<Control>().ToList()) c.Dispose();
        foreach (Setting s in _pages[page].Settings) _cards.Controls.Add(new Card(this, _car!, s));
        _cards.ResumeLayout();
        _cards.AutoScrollPosition = Point.Empty;
        Arrange();
    }

    /// <summary>Repère un réglage, ou arrête si c'est déjà lui.</summary>
    public void Trace(Setting? setting)
    {
        Traced = setting == Traced ? null : setting;
        Finding = "";
        Listened?.Invoke();
        Redraw();
    }

    public void Report(string finding)
    {
        if (Finding == finding) return;
        Finding = finding;
        Redraw();
    }

    /// <summary>Redessine les fiches, après un enregistrement par exemple.</summary>
    public void Redraw()
    {
        _header.Fit();
        foreach (Control c in _cards.Controls) c.Invalidate();
    }

    private void Hear(bool alone)
    {
        Alone = alone;
        if (Traced is not null) Listened?.Invoke();
        _header.Fit();
    }

    private void Turn(Setting s, double value)
    {
        s.Set(_car!.Tuned, value);
        Changed?.Invoke(s);
        _header.Invalidate();
    }

    private void Arrange()
    {
        _header.Fit();
        // La barre de défilement est toujours comptée : la largeur ne change pas d'une page à l'autre.
        int width = _cards.Width - SystemInformation.VerticalScrollBarWidth - 2;
        _cards.SuspendLayout();
        foreach (Painted c in _cards.Controls)
        {
            c.Width = width;
            c.Fit();
        }
        _cards.ResumeLayout();
    }

    private sealed class Header(SettingsPanel panel) : Painted
    {
        protected override float Compose(Graphics g)
        {
            if (panel._car is not { } car) return 10;
            float y = 8, width = Wide - 2 * Margin0;
            y += Write(g, "Repérer un son", Strong, Theme.Ink, Margin0, y, width) + 5;
            y += Chips(g, [("Avec / sans, en alternance", !panel.Alone, Theme.Live, () => panel.Hear(false)), ("Ce son seul", panel.Alone, Theme.Live, () => panel.Hear(true))], Margin0, y) + 2;
            string state = panel.Traced is { } traced ? $"{traced.Name} : {traced.Show(traced.Get(car.Tuned))} ⇄ {traced.Show(traced.Opposite(traced.Get(car.Tuned)))}. {panel.Finding}\nEn orange dans le spectre. Échap pour arrêter." : "Conduisez, puis appuyez sur « Repérer » sous un réglage : vous entendrez ce qu'il change.";
            y += Math.Max(34, Write(g, state, Plain, panel.Traced is null ? Theme.Dim : Theme.Warm, Margin0, y, width)) + 4;
            Fill(g, Theme.Line, new RectangleF(Margin0, y, width, 1));
            y += 9;
            y += Chips(g, panel._pages.Select((p, i) => (p.Name + (p.Settings.Any(car.Modified) ? " •" : ""), i == panel._page, Theme.Blue, (Action)(() => panel.Open(i)))), Margin0, y) + 3;
            y += Write(g, panel._pages[panel._page].Intro, Plain, Theme.Ink, Margin0, y, width) + 8;
            Fill(g, Theme.Line, new RectangleF(Margin0, y, width, 1));
            return y + 1;
        }
    }

    /// <summary>Un réglage : son nom et sa valeur, ce qu'il fait, le curseur et ce que l'on entend à chaque bout.</summary>
    private sealed class Card(SettingsPanel panel, GameVehicle car, Setting s) : Painted
    {
        private const float Knob = 7;
        private RectangleF _track;
        private bool _dragging;

        private double Value => s.Get(car.Tuned);
        private float At(double value) => _track.X + (float)Math.Clamp((value - s.Min) / (s.Max - s.Min), 0, 1) * _track.Width;

        protected override float Compose(Graphics g)
        {
            bool traced = panel.Traced == s, modified = car.Modified(s);
            float y = 10, width = Wide - 2 * Margin0;
            if (traced) Fill(g, Color.FromArgb(28, Theme.Warm), new RectangleF(0, 0, Wide, Height / Scaling));
            string value = s.Actions is null && s.Choices is null ? s.Show(Value) : "";
            float right = Theme.Width(g, value, Strong);
            Theme.Text(g, value, Strong, modified ? Theme.Warm : Theme.Live, Wide - Margin0 - right, y);
            y += Write(g, s.Name, Strong, Theme.Ink, Margin0, y, width - right - 8) + 2;
            y += Write(g, s.What, Plain, Theme.Dim, Margin0, y, width);
            if (s.When.Length > 0) y += Write(g, "S'entend " + s.When + ".", Plain, Theme.Blue, Margin0, y, width);
            y += 6;
            if (s.Actions is { } actions) return y + Chips(g, actions.Select(a => (a.Name, false, Theme.Live, a.Press)), Margin0, y) + 6;
            if (s.Choices is { } choices)
                y += Chips(g, choices.Select((c, i) => (c, i == (int)Value, Theme.Live, (Action)(() => Change(i)))), Margin0, y) + 2;
            else y = Slider(g, y, width, traced);
            if (s.Kind is SettingKind.Vehicle or SettingKind.Extra)
            {
                float x = Margin0 + Chip(g, traced ? "Arrêter" : "Repérer", Margin0, y, traced, Theme.Warm, () => panel.Trace(s)) + 6;
                if (modified) Chip(g, $"Revenir à {s.Show(car.Saved(s))}", x, y, false, Theme.Warm, () => Change(car.Saved(s)));
                y += 27;
            }
            y += 4;
            Fill(g, Theme.Grid, new RectangleF(Margin0, y, width, 1));
            return y + 1;
        }

        private float Slider(Graphics g, float y, float width, bool traced)
        {
            _track = new RectangleF(Margin0 + Knob, y + Knob, width - 2 * Knob, 3);
            Fill(g, Theme.Line, _track);
            Fill(g, Theme.Live, _track with { Width = At(Value) - _track.X });
            if (s.Kind == SettingKind.Vehicle) Fill(g, Theme.Dim, new RectangleF(At(car.Saved(s)) - 1, _track.Y - 5, 2, 13));
            if (traced) Fill(g, Theme.Warm, new RectangleF(At(s.Opposite(Value)) - 2, _track.Y - 5, 4, 13));
            g.FillEllipse(Theme.Brush(Theme.Ink), At(Value) - Knob, _track.Y + 1.5f - Knob, 2 * Knob, 2 * Knob);
            y += 2 * Knob + 5;
            if (s.Low.Length + s.High.Length == 0) return y + 2;
            Theme.Text(g, "← " + s.Low, Theme.Small, Theme.Dim, Margin0, y);
            Theme.Text(g, s.High + " →", Theme.Small, Theme.Dim, Wide - Margin0, y, 1);
            return y + 20;
        }

        private void Change(double value)
        {
            panel.Turn(s, value);
            // Le bouton de retour apparaît ou disparaît sans changer la hauteur.
            Invalidate();
        }

        private void Drag(Point p)
        {
            double share = Math.Clamp((Logical(p).X - _track.X) / _track.Width, 0, 1), value = Math.Round(s.Min + share * (s.Max - s.Min), s.Decimals);
            if (value != Value) Change(value);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            PointF p = Logical(e.Location);
            _dragging = e.Button == MouseButtons.Left && _track.Width > 0 && RectangleF.Inflate(_track, Knob, Knob + 2).Contains(p);
            if (_dragging) Drag(e.Location);
            else base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) Drag(e.Location);
            else if (_track.Width > 0 && RectangleF.Inflate(_track, Knob, Knob + 2).Contains(Logical(e.Location))) Cursor = Cursors.Hand;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }
    }
}
