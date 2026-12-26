using EngineSound.Sim;

namespace CarWorkshop.Ui;

/// <summary>Curseurs du réglage B, par page. Le trait orange est la valeur de A.</summary>
public sealed class KnobPanel(Session session) : Painted
{
    private const float Row = 44, Track = 5;
    private readonly List<(RectangleF Area, Knob Knob, double Min, double Max)> _rows = [];
    private string _page = Knob.PageSteering;
    private Knob? _held;

    protected override float Compose(Graphics g)
    {
        _rows.Clear();
        float y = 10;
        y += Chips(g, Knob.All.Select(k => k.Page).Distinct().Select(p => (p, p == _page, Theme.Live, (Action)(() => Show(p)))), Margin0, y) + 4;
        if (session.Blind)
            return y + Write(g, "À l'aveugle : réglages cachés jusqu'à ton choix.", Plain, Theme.Dim, Margin0, y, Wide - 2 * Margin0) + 10;
        foreach (Knob knob in Knob.All.Where(k => k.Page == _page))
        {
            if (knob.Origin(session.Car, session.Player) is not { } origin) continue;
            (double min, double max) = knob.Range(origin);
            double a = session.Value(knob, 0), b = session.Value(knob, 1);
            RectangleF area = new(Margin0, y, Wide - 2 * Margin0, Row - 6);
            if (knob == session.Selected) Fill(g, Color.FromArgb(22, 30, 44), area);
            Label(g, knob.Name, Plain, Theme.Ink, area.X + 6, y + 3, 0);
            Label(g, $"{Report.Show(b, knob.Decimals)} {knob.Unit}", Plain, a == b ? Theme.Dim : Theme.Live, area.Right - 6, y + 3, 1);
            float left = area.X + 6, width = area.Width - 12, line = y + 27;
            float At(double value) => left + width * (float)Math.Clamp((value - min) / (max - min), 0, 1);
            Fill(g, Theme.Grid, new(left, line, width, Track));
            Fill(g, Theme.Live, new(Math.Min(At(a), At(b)), line, Math.Abs(At(b) - At(a)), Track));
            Fill(g, Theme.Warm, new(At(a) - 1, line - 4, 2, Track + 8));
            Fill(g, Theme.Ink, new(At(b) - 3, line - 5, 6, Track + 10));
            _rows.Add((area, knob, min, max));
            y += Row;
        }
        if (session.Selected.Page != _page) return y + 8;
        Knob chosen = session.Selected;
        y += 4;
        y += Write(g, chosen.What, Plain, Theme.Dim, Margin0 + 6, y, Wide - 2 * Margin0 - 12) + 4;
        if (chosen.Low.Length > 0) y += Write(g, $"− {chosen.Low}\n+ {chosen.High}", Plain, Theme.Faint, Margin0 + 6, y, Wide - 2 * Margin0 - 12) + 4;
        return y + 8;
    }

    private void Label(Graphics g, string text, Font font, Color color, float x, float y, float align)
    {
        if (Drawing) Theme.Text(g, text, font, color, x, y, align);
    }

    private bool Drawing { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        Drawing = true;
        try { base.OnPaint(e); }
        finally { Drawing = false; }
    }

    private void Show(string page)
    {
        _page = page;
        Fit();
    }

    /// <summary>Le réglage a pu être choisi depuis le jeu : montre sa page.</summary>
    public void Follow()
    {
        if (_held is null && session.Selected.Page != _page && !Focused) _page = session.Selected.Page;
        Fit();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        PointF p = Logical(e.Location);
        var row = _rows.Find(r => r.Area.Contains(p));
        if (row.Knob is null) return;
        session.Selected = row.Knob;
        if (e.Button == MouseButtons.Right || e.Clicks == 2) session.Set(row.Knob, session.Value(row.Knob, 0));
        else if (e.Button == MouseButtons.Left && p.Y > row.Area.Y + 18)
        {
            _held = row.Knob;
            Drag(p.X);
        }
        else Fit();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_held is not null) Drag(Logical(e.Location).X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _held = null;
    }

    private void Drag(float x)
    {
        var row = _rows.Find(r => r.Knob == _held);
        if (row.Knob is null) return;
        double at = Math.Clamp((x - row.Area.X - 6) / (row.Area.Width - 12), 0, 1);
        double value = Math.Round(row.Min + at * (row.Max - row.Min), row.Knob.Decimals);
        if (value != session.Value(row.Knob, 1)) session.Set(row.Knob, value);
    }
}
